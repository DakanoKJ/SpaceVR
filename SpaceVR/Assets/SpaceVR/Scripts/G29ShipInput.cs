using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace SpaceVR
{
    /// <summary>
    /// Руль Logitech G29 → корабль.
    /// Руль — крен (и немного рыскания), газ/тормоз — педали, тангаж — лепестки, крестовина и сцепление.
    /// Кнопки: ✕ — форсаж, Share — выровнять корабль, Options — сбросить вид шлема,
    /// PS (Home) — аварийная остановка платформы, +/− — помощь в полёте.
    /// Без руля ничего не делает — работает клавиатура. Поле simulate — проверка без руля.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class G29ShipInput : MonoBehaviour
    {
        public ShipFlightController ship;

        [Header("Руль")]
        [Tooltip("Поворот руля (в градусах), дающий полный крен. Ход G29 — ±450°")]
        public float wheelDegreesForFull = 180f;
        [Range(0f, 1f)] public float yawFromWheel = 0.35f;
        [Range(0f, 0.2f)] public float deadzone = 0.02f;
        [Range(1f, 3f)] public float expo = 1.5f;
        public const float WheelLock = 450f;

        [Header("Тангаж")]
        [Tooltip("Скорость нарастания тангажа от лепестков/крестовины, 1/с")] public float pitchRamp = 3f;
        public bool clutchPitchesUp = true;

        [Header("Обратная связь руля")]
        public bool forceFeedback = true;
        [Range(0, 100)] public int centeringSpring = 35;
        [Range(0, 100)] public int damperAtMaxSpeed = 40;

        [Header("Проверка без руля")]
        public bool simulate;
        [Range(-1f, 1f)] public float simSteering;
        [Range(0f, 1f)] public float simThrottle, simBrake, simClutch;
        [Range(0, 7)] public int simGear;
        public List<string> simButtons = new List<string>();

        /// <summary>Руль (или симуляция) сейчас управляет кораблём.</summary>
        public bool Active { get; private set; }
        /// <summary>Положение руля −1…1 (полный ход ±450°).</summary>
        public float Steering { get; private set; }
        public float ThrottlePedal { get; private set; }
        public float BrakePedal { get; private set; }
        public float ClutchPedal { get; private set; }
        /// <summary>Передача шифтера: 0 — нейтраль, 1–6, 7 — задняя.</summary>
        public int Gear { get; private set; }
        public int DialSteps { get; private set; }

        private readonly HashSet<string> _pressed = new HashSet<string>();
        private readonly HashSet<string> _prevPressed = new HashSet<string>();
        public bool IsPressed(string name) => _pressed.Contains(name);
        private bool Down(string name) => _pressed.Contains(name) && !_prevPressed.Contains(name);

        private class Pedal
        {
            private float _rest = float.NaN, _min = float.MaxValue, _max = float.MinValue, _t0;
            public float Read(float raw, float time)
            {
                if (float.IsNaN(_rest)) { _rest = raw; _t0 = time; }
                if (time - _t0 < 0.3f) _rest = raw;           // первые 0.3 с — педаль отпущена
                _min = Mathf.Min(_min, raw); _max = Mathf.Max(_max, raw);
                float range = Mathf.Max(0.6f, Mathf.Max(Mathf.Abs(_max - _rest), Mathf.Abs(_min - _rest)));
                return Mathf.Clamp01(Mathf.Abs(raw - _rest) / range);
            }
        }
        private readonly Pedal _thr = new Pedal(), _brk = new Pedal(), _clt = new Pedal();
        private float _pitch;
        private float _ffbNext;
        private bool _ffbPull, _ffbBumpy;

        private void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void OnEnable()
        {
            if (ship != null) ship.Collided += OnCollided;
        }

        private void OnDisable()
        {
            if (ship != null) ship.Collided -= OnCollided;
            var g = global::LogitechG29.Runtime.LogitechG29.Current;
            if (g != null && forceFeedback) g.StopAllForceFeedback();
        }

        private void Update()
        {
            _prevPressed.Clear();
            foreach (var b in _pressed) _prevPressed.Add(b);
            _pressed.Clear();

            var g = global::LogitechG29.Runtime.LogitechG29.Current;
            bool device = g != null && g.added;
            Active = simulate || device;
            if (!Active || ship == null) return;

            if (device && !simulate)
            {
                Steering = g.Steering.ReadValue();
                ThrottlePedal = _thr.Read(g.Throttle.ReadValue(), Time.unscaledTime);
                BrakePedal = _brk.Read(g.Brake.ReadValue(), Time.unscaledTime);
                ClutchPedal = g.Clutch != null ? _clt.Read(g.Clutch.ReadValue(), Time.unscaledTime) : 0f;
                Gear = g.Shifter1.isPressed ? 1 : g.Shifter2.isPressed ? 2 : g.Shifter3.isPressed ? 3 :
                       g.Shifter4.isPressed ? 4 : g.Shifter5.isPressed ? 5 : g.Shifter6.isPressed ? 6 :
                       g.Shifter7.isPressed ? 7 : 0;
                Add("BTN_South", g.SouthButton.isPressed); Add("BTN_North", g.NorthButton.isPressed);
                Add("BTN_East", g.EastButton.isPressed); Add("BTN_West", g.WestButton.isPressed);
                Add("BTN_LeftShift", g.LeftShift.isPressed); Add("BTN_RightShift", g.RightShift.isPressed);
                Add("BTN_LeftBumper", g.LeftBumper.isPressed); Add("BTN_RightBumper", g.RightBumper.isPressed);
                Add("BTN_Plus", g.Plus.isPressed); Add("BTN_Minus", g.Minus.isPressed);
                Add("BTN_Share", g.Share.isPressed); Add("BTN_Options", g.Options.isPressed);
                Add("BTN_Home", g.Home.isPressed); Add("BTN_Return", g.EnterSpin.isPressed);
                Add("DIAL_Left", g.LeftSpin.isPressed); Add("DIAL_Right", g.RightSpin.isPressed);
                Add("HAT_Up", g.HatSwitch.up.isPressed); Add("HAT_Down", g.HatSwitch.down.isPressed);
                Add("HAT_Left", g.HatSwitch.left.isPressed); Add("HAT_Right", g.HatSwitch.right.isPressed);
            }
            else
            {
                Steering = simSteering; ThrottlePedal = simThrottle; BrakePedal = simBrake; ClutchPedal = simClutch; Gear = simGear;
                foreach (var b in simButtons) _pressed.Add(b);
            }
            if (_pressed.Contains("HAT_Up") || _pressed.Contains("HAT_Down") || _pressed.Contains("HAT_Left") || _pressed.Contains("HAT_Right"))
                _pressed.Add("HAT_DPad");

            // Руль → крен и немного рыскания
            float deg = Steering * WheelLock;
            float s = Mathf.Clamp(deg / Mathf.Max(1f, wheelDegreesForFull), -1f, 1f);
            s = Mathf.Abs(s) < deadzone ? 0f : Mathf.Sign(s) * Mathf.Pow((Mathf.Abs(s) - deadzone) / (1f - deadzone), expo);

            // Тангаж: правый лепесток / крестовина вниз / сцепление — нос вверх (Pitch < 0)
            float pitchTarget = 0f;
            if (IsPressed("BTN_RightShift") || IsPressed("HAT_Down")) pitchTarget -= 1f;
            if (IsPressed("BTN_LeftShift") || IsPressed("HAT_Up")) pitchTarget += 1f;
            _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(pitchTarget, -1f, 1f), pitchRamp * Time.deltaTime);
            float pitch = _pitch - (clutchPitchesUp ? ClutchPedal : 0f);

            ship.Boost = IsPressed("BTN_South");
            ship.SetExternalInput(Mathf.Clamp(pitch, -1f, 1f), s * yawFromWheel, s, ThrottlePedal, BrakePedal);

            if (Down("BTN_Share")) ship.ResetOrientation();
            if (Down("BTN_Options")) RecenterHeadset();
            if (Down("BTN_Home") && PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.ToggleEmergencyStop();
            if (Down("BTN_Plus")) ship.flightAssist = Mathf.Min(3f, ship.flightAssist + 0.2f);
            if (Down("BTN_Minus")) ship.flightAssist = Mathf.Max(0f, ship.flightAssist - 0.2f);
            if (Down("BTN_Return") && ShipMalfunctions.Instance != null) ShipMalfunctions.Instance.StartReboot();
            if (Down("DIAL_Right")) DialSteps++;
            if (Down("DIAL_Left")) DialSteps--;

            if (device && forceFeedback && Time.unscaledTime >= _ffbNext)
            {
                _ffbNext = Time.unscaledTime + 0.2f;
                g.PlaySpringForce(0, centeringSpring, centeringSpring);
                g.PlayDamperForce(Mathf.RoundToInt(damperAtMaxSpeed * Mathf.Clamp01(ship.Speed / Mathf.Max(1f, ship.maxSpeed))));
                // поломки ощущаются в руле: тянет при заклинившем маневровом, трясёт при перебоях двигателя
                var m = ShipMalfunctions.Instance;
                var f = m != null ? m.Active : ShipMalfunctions.Fault.None;
                if (f == ShipMalfunctions.Fault.StuckThruster || f == ShipMalfunctions.Fault.YawPull)
                    { g.PlayConstantForce(Mathf.RoundToInt(m.Side * (f == ShipMalfunctions.Fault.StuckThruster ? 45 : 25))); _ffbPull = true; }
                else if (_ffbPull) { g.StopConstantForce(); _ffbPull = false; }
                float shake = m != null ? m.Shake : 0f;
                if (shake > 0.45f) { g.PlayBumpyRoadEffect(Mathf.RoundToInt(Mathf.Clamp01(shake) * 45f)); _ffbBumpy = true; }
                else if (_ffbBumpy) { g.StopBumpyRoadEffect(); _ffbBumpy = false; }
            }
        }

        private void Add(string name, bool on) { if (on) _pressed.Add(name); }

        private void OnCollided(float deltaV, Vector3 localDir)
        {
            var g = global::LogitechG29.Runtime.LogitechG29.Current;
            if (g == null || !forceFeedback) return;
            int mag = Mathf.Clamp(Mathf.RoundToInt(deltaV * 8f), 10, 100);
            if (Mathf.Abs(localDir.x) > Mathf.Abs(localDir.z)) g.PlaySideCollisionForce(localDir.x > 0 ? mag : -mag);
            else g.PlayFontalCollisionForce(mag);
        }

        public static void RecenterHeadset()
        {
            var list = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(list);
            foreach (var s in list) s.TryRecenter();
        }
    }
}
