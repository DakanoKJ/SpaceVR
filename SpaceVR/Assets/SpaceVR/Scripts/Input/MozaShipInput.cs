using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using MOZA;

namespace SpaceVR
{
    /// <summary>
    /// Руль MOZA → корабль.
    /// Руль — поворот корабля вправо/влево (рыскание), крен рулём не управляется.
    /// Газ/тормоз — педали, тангаж — подрулевые лепестки и левая крестовина.
    /// Кнопки обода ES: A — форсаж, Start — выровнять корабль, Menu — сбросить вид шлема,
    /// Home — аварийная остановка платформы, P — продувка, R — рестарт с экрана результатов.
    /// В меню: крестовина — навигация, A — подтвердить, B — назад.
    /// Правый энкодер (47–48) — крутилка кабины, левый энкодер (45–46) — помощь в полёте.
    /// Без руля ничего не делает — работает клавиатура. Поле simulate — проверка без руля.
    /// Отдача руля не нужна: база MOZA держит центрирование сама.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MozaShipInput : MonoBehaviour
    {
        public ShipFlightController ship;

        [Header("Руль")]
        [Tooltip("Поворот руля (в градусах), дающий полный ход по рысканию. Для симуляции и HUD; у руля берётся ход из Pit House")]
        public float wheelDegreesForFull = 180f;
        [Range(0f, 0.2f)] public float deadzone = 0.02f;
        [Range(1f, 3f)] public float expo = 1.5f;
        [Tooltip("Полный ход симулируемого руля, град (у руля — из Pit House)")]
        public const float WheelLock = 450f;

        [Header("Тангаж")]
        [Tooltip("Скорость нарастания тангажа от лепестков/крестовины, 1/с")] public float pitchRamp = 3f;
        public bool clutchPitchesUp = true;

        [Header("Проверка без руля")]
        public bool simulate;
        [Range(-1f, 1f)] public float simSteering;
        [Range(0f, 1f)] public float simThrottle, simBrake, simClutch;
        [Range(0, 7)] public int simGear;
        public List<string> simButtons = new List<string>();

        /// <summary>Руль (или симуляция) сейчас управляет кораблём.</summary>
        public bool Active { get; private set; }
        /// <summary>Положение руля −1…1 (полный ход — из Pit House).</summary>
        public float Steering { get; private set; }
        /// <summary>Угол руля от центра, град: у руля — реальный, при симуляции — simSteering × WheelLock.</summary>
        public float WheelAngleDegrees { get; private set; }
        public float ThrottlePedal { get; private set; }
        public float BrakePedal { get; private set; }
        public float ClutchPedal { get; private set; }
        /// <summary>Передача шифтера: 0 — нейтраль, 1–6, 7 — задняя.</summary>
        public int Gear { get; private set; }
        public int DialSteps { get; private set; }

        private readonly HashSet<string> _pressed = new HashSet<string>();
        private readonly HashSet<string> _prevPressed = new HashSet<string>();
        public bool IsPressed(string name) => _pressed.Contains(name);
        // Совместимость с InputManager
        public float pitch { get; private set; }
        public float yaw { get; private set; }
        public float roll { get; private set; }
        public bool Boost { get; private set; }
        public bool HasInput { get; private set; }
        private bool Down(string name) => _pressed.Contains(name) && !_prevPressed.Contains(name);
        public bool WasPressed(string name) => Down(name);
        private float _pitch;

        private void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void Update()
        {
            _prevPressed.Clear();
            foreach (var b in _pressed) _prevPressed.Add(b);
            _pressed.Clear();

            bool device = MozaWheelInput.IsConnected;
            Active = simulate || device;
            if (!Active || ship == null) return;

            if (device && !simulate)
            {
                Steering = MozaWheelInput.Steering;
                WheelAngleDegrees = MozaWheelInput.SteeringAngleDegrees;
                ThrottlePedal = MozaWheelInput.Throttle;
                BrakePedal = MozaWheelInput.Brake;
                ClutchPedal = MozaWheelInput.Clutch;
                int gear = MozaWheelInput.Gear;                       // MOZA: −1 = R, 1..7
                Gear = gear == -1 ? 7 : Mathf.Clamp(gear, 0, 6);      // H-схема кабины: 7 — задняя
                Add("BTN_South", MozaWheelInput.GetButton(MozaButton.A));
                Add("BTN_North", MozaWheelInput.GetButton(MozaButton.Y));
                Add("BTN_East", MozaWheelInput.GetButton(MozaButton.B));
                Add("BTN_West", MozaWheelInput.GetButton(MozaButton.X));
                Add("BTN_LeftShift", MozaWheelInput.GetButton(MozaButton.LeftPaddle));
                Add("BTN_RightShift", MozaWheelInput.GetButton(MozaButton.RightPaddle));
                Add("BTN_Return", MozaWheelInput.GetButton(MozaButton.N));
                Add("BTN_Purge", MozaWheelInput.GetButton(MozaButton.P));
                Add("BTN_Restart", MozaWheelInput.GetButton(MozaButton.R));
                Add("BTN_Share", MozaWheelInput.GetButton(MozaButton.Start));
                Add("BTN_Options", MozaWheelInput.GetButton(MozaButton.Menu));
                Add("BTN_Home", MozaWheelInput.GetButton(MozaButton.Home));
                Add("HAT_Up", MozaWheelInput.GetButton(MozaButton.DpadUp));
                Add("HAT_Down", MozaWheelInput.GetButton(MozaButton.DpadDown));
                Add("HAT_Left", MozaWheelInput.GetButton(MozaButton.DpadLeft));
                Add("HAT_Right", MozaWheelInput.GetButton(MozaButton.DpadRight));
                DialSteps += MozaWheelInput.RightKnobDelta;
                if (MozaWheelInput.LeftKnobDelta > 0) _pressed.Add("BTN_Plus");
                if (MozaWheelInput.LeftKnobDelta < 0) _pressed.Add("BTN_Minus");
            }
            else
            {
                Steering = simSteering; ThrottlePedal = simThrottle; BrakePedal = simBrake; ClutchPedal = simClutch; Gear = simGear;
                WheelAngleDegrees = simSteering * WheelLock;
                foreach (var b in simButtons) _pressed.Add(b);
            }
            if (_pressed.Contains("HAT_Up") || _pressed.Contains("HAT_Down") || _pressed.Contains("HAT_Left") || _pressed.Contains("HAT_Right"))
                _pressed.Add("HAT_DPad");

            // Руль → рыскание (поворот корабля вправо/влево), крен не используется
            float deg = device && !simulate ? MozaWheelInput.SteeringAngleDegrees : Steering * WheelLock;
            float s = Mathf.Clamp(deg / Mathf.Max(1f, wheelDegreesForFull), -1f, 1f);
            s = Mathf.Abs(s) < deadzone ? 0f : Mathf.Sign(s) * Mathf.Pow((Mathf.Abs(s) - deadzone) / (1f - deadzone), expo);

            // Тангаж: правый лепесток / крестовина вниз / сцепление — нос вверх (Pitch < 0)
            float pitchTarget = 0f;
            if (IsPressed("BTN_RightShift") || IsPressed("HAT_Down")) pitchTarget -= 1f;
            if (IsPressed("BTN_LeftShift") || IsPressed("HAT_Up")) pitchTarget += 1f;
            _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(pitchTarget, -1f, 1f), pitchRamp * Time.deltaTime);
            float p = Mathf.Clamp(_pitch - (clutchPitchesUp ? ClutchPedal : 0f), -1f, 1f);

            pitch = p;
            yaw = s;
            roll = 0f;
            Boost = IsPressed("BTN_South");
            HasInput = Mathf.Abs(s) > 0.02f || Mathf.Abs(p) > 0.02f || ThrottlePedal > 0.02f || BrakePedal > 0.02f || ClutchPedal > 0.02f || Boost;

            if (!GameMenuManager.IsMenuBlockingFlight)
            {
                if (InputManager.Instance == null)
                {
                    ship.Boost = Boost;
                    ship.SetExternalInput(pitch, yaw, roll, ThrottlePedal, BrakePedal);
                }

                if (Down("BTN_Share")) ship.ResetOrientation();
                if (Down("BTN_Plus")) ship.flightAssist = Mathf.Min(3f, ship.flightAssist + 0.2f);
                if (Down("BTN_Minus")) ship.flightAssist = Mathf.Max(0f, ship.flightAssist - 0.2f);
            }

            if (Down("BTN_Options")) RecenterHeadset();
            if (Down("BTN_Home") && PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.ToggleEmergencyStop();

        }

        private void Add(string name, bool on) { if (on) _pressed.Add(name); }

        public static void RecenterHeadset()
        {
            var list = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(list);
            foreach (var s in list) s.TryRecenter();

            var follower = CockpitXROriginFollower.Instance ?? FindAnyObjectByType<CockpitXROriginFollower>();
            if (follower != null) follower.Recenter(deferFrames: true);
        }
    }
}