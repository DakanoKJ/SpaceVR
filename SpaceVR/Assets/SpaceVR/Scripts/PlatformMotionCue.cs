using System.IO.MemoryMappedFiles;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceVR
{
    /// <summary>
    /// Переводит движение корабля в наклоны кресла (motion cueing):
    /// разгон — кресло назад, торможение — вперёд, вираж — крен наружу, начало вращения — короткий толчок в его сторону.
    /// Всё сглажено, ограничено ходом платформы и умножено на общую интенсивность.
    /// Выходы: FutuRift (UDP) и/или 2DOF (общая память). Без них — только экранный индикатор (проверка без стенда).
    /// Аварийная остановка: Backspace или кнопка PS на руле — кресло плавно возвращается в ноль.
    /// </summary>
    public class PlatformMotionCue : MonoBehaviour
    {
        public static PlatformMotionCue Instance { get; private set; }

        public ShipFlightController ship;
        [Range(0f, 1f)] public float intensity = 0.7f;

        [Header("Пределы кресла, град (FutuRift: тангаж −15…+21, крен ±18)")]
        public float pitchMin = -15f;
        public float pitchMax = 21f;
        public float rollLimit = 18f;

        [Header("Наклон от ускорений, град на м/с²")]
        public float surgeGain = 0.6f;
        public float swayGain = 0.8f;
        [Header("Толчок от вращения, град на град/с")]
        public float pitchRateGain = 0.12f;
        public float rollRateGain = 0.15f;
        [Tooltip("За сколько секунд толчок от вращения уходит в ноль")] public float washout = 1.2f;
        [Tooltip("Сглаживание ускорений, с")] public float accelSmoothing = 0.25f;
        [Tooltip("Предельная скорость наклона кресла, град/с")] public float maxTiltSpeed = 35f;
        [Tooltip("Вибрация кресла от тряски корпуса, град")] public float vibration = 1.2f;

        [Header("Направления (проверить на стенде)")]
        [Tooltip("Инвертировать тангаж на выходе")] public bool invertPitch;
        [Tooltip("Инвертировать крен на выходе")] public bool invertRoll;

        [Header("Выходы")]
        public bool sendFutuRift;
        public string futuRiftIp = "127.0.0.1";
        public int futuRiftPort = 6065;
        [Tooltip("Период отправки, мс (в плагине по умолчанию 100 — рывками)")] public int futuRiftIntervalMs = 20;
        public bool send2DOF;

        [Header("Безопасность и отладка")]
        public bool emergencyStop;
        public Key emergencyKey = Key.Backspace;
        public bool showIndicator = true;

        /// <summary>Команда кресла, град: тангаж &gt; 0 — кресло назад (нос вверх), крен &gt; 0 — вправо.</summary>
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public string Status { get; private set; } = "";

        private Vector3 _accLp, _rateLp;
        private float _kickPitch, _kickRoll;
        private FutuRiftController _futurift;
        private MemoryMappedFile _mmf;
        private MemoryMappedViewAccessor _view;
        private readonly double[] _dof = new double[6];
        private float _next2dof;

        private void Awake()
        {
            Instance = this;
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void OnEnable()
        {
            if (ship != null) ship.Collided += OnCollided;
            if (sendFutuRift)
            {
                try
                {
                    _futurift = new FutuRiftController(new UdpPortSender(new UdpOptions { ip = futuRiftIp, port = futuRiftPort }),
                                                       new FutuRiftOptions { interval = futuRiftIntervalMs });
                    _futurift.Start();
                }
                catch (System.Exception e) { Debug.LogWarning("[Platform] FutuRift не запущен: " + e.Message); _futurift = null; }
            }
            if (send2DOF)
            {
                try
                {
                    _mmf = MemoryMappedFile.CreateOrOpen("2DOFMemoryDataGrabber", 4096);
                    _view = _mmf.CreateViewAccessor(0, 6 * sizeof(double));
                }
                catch (System.Exception e) { Debug.LogWarning("[Platform] 2DOF не запущен: " + e.Message); _view = null; }
            }
        }

        private void OnDisable()
        {
            if (ship != null) ship.Collided -= OnCollided;
            Send(0f, 0f, Vector3.zero);
            if (_futurift != null) { _futurift.Pitch = 0; _futurift.Roll = 0; System.Threading.Thread.Sleep(Mathf.Max(50, futuRiftIntervalMs * 3)); _futurift.Stop(); _futurift = null; }
            _view?.Dispose(); _view = null;
            _mmf?.Dispose(); _mmf = null;
            if (Instance == this) Instance = null;
        }

        public void ToggleEmergencyStop() => emergencyStop = !emergencyStop;

        private void OnCollided(float deltaV, Vector3 localDir)
        {
            // удар — короткий рывок кресла против направления удара
            _kickPitch += Mathf.Clamp(-localDir.z * deltaV * 0.8f, -8f, 8f);
            _kickRoll += Mathf.Clamp(-localDir.x * deltaV * 0.8f, -8f, 8f);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[emergencyKey].wasPressedThisFrame) ToggleEmergencyStop();
            if (ship == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);

            // Сглаженные ускорения (x — вправо, z — вперёд) и угловые скорости (x — тангаж, z — крен)
            _accLp = Vector3.Lerp(_accLp, ship.LocalAcceleration, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, accelSmoothing)));
            var rate = ship.LocalAngularVelocity;
            _rateLp = Vector3.Lerp(_rateLp, rate, 1f - Mathf.Exp(-dt / Mathf.Max(0.05f, washout)));
            var rateHp = rate - _rateLp;   // только начало вращения, затем уходит в ноль

            float pitch = surgeGain * _accLp.z          // разгон — кресло назад
                        + pitchRateGain * -rateHp.x     // нос пошёл вверх — толчок назад
                        + _kickPitch;
            float roll = -swayGain * _accLp.x           // центростремительное ускорение вправо — крен влево (наружу)
                        + rollRateGain * rateHp.z       // начал крениться вправо — толчок вправо
                        + _kickRoll;
            // вибрация битого корпуса и рывки при поломках
            var m = ShipMalfunctions.Instance;
            if (m != null)
            {
                float vib = vibration * m.Shake;
                float tt = Time.time;
                pitch += vib * (Mathf.Sin(tt * 2f * Mathf.PI * 6.3f) * 0.6f + (Mathf.PerlinNoise(tt * 9f, 1.3f) - 0.5f));
                roll += vib * (Mathf.Sin(tt * 2f * Mathf.PI * 7.1f + 1f) * 0.6f + (Mathf.PerlinNoise(tt * 8f, 7.7f) - 0.5f));
            }
            _kickPitch = Mathf.MoveTowards(_kickPitch, 0f, 30f * dt);
            _kickRoll = Mathf.MoveTowards(_kickRoll, 0f, 30f * dt);

            pitch *= intensity; roll *= intensity;
            if (emergencyStop) { pitch = 0f; roll = 0f; }
            pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);
            roll = Mathf.Clamp(roll, -rollLimit, rollLimit);

            float step = maxTiltSpeed * dt;
            Pitch = Mathf.MoveTowards(Pitch, pitch, step);
            Roll = Mathf.MoveTowards(Roll, roll, step);

            Send(Pitch, Roll, ship.GetComponent<Rigidbody>() != null ? ship.GetComponent<Rigidbody>().linearVelocity : Vector3.zero);
            Status = (emergencyStop ? "СТОП  " : "") + (_futurift != null ? "FutuRift " : "") + (_view != null ? "2DOF " : "") +
                     (_futurift == null && _view == null ? "индикатор" : "");
        }

        private void Send(float pitchCue, float rollCue, Vector3 velocity)
        {
            // В плагинах углы как у Transform в Unity: X > 0 — нос вниз, Z > 0 — крен влево
            float outPitch = (invertPitch ? 1f : -1f) * pitchCue;
            float outRoll = (invertRoll ? 1f : -1f) * rollCue;
            if (_futurift != null) { _futurift.Pitch = outPitch; _futurift.Roll = outRoll; }
            if (_view != null && Time.unscaledTime >= _next2dof)
            {
                _next2dof = Time.unscaledTime + 0.02f;
                _dof[0] = outPitch; _dof[1] = 0; _dof[2] = outRoll;
                _dof[3] = velocity.x; _dof[4] = velocity.y; _dof[5] = velocity.z;
                _view.WriteArray(0, _dof, 0, 6);
            }
        }

        private void OnGUI()
        {
            if (!showIndicator) return;
            const float w = 220, h = 150;
            var r = new Rect(12, Screen.height - h - 12, w, h);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 8, r.y + 4, w, 20), $"ПЛАТФОРМА  {Status}");
            GUI.Label(new Rect(r.x + 8, r.y + 22, w, 20), $"тангаж {Pitch,6:+0.0;-0.0}°   крен {Roll,6:+0.0;-0.0}°");
            // «кресло» сбоку: наклон по тангажу, спереди: по крену
            var c1 = new Vector2(r.x + 60, r.y + 100);
            var c2 = new Vector2(r.x + 160, r.y + 100);
            DrawBar(c1, -Pitch, new Color(0.3f, 0.85f, 1f));
            DrawBar(c2, Roll, new Color(1f, 0.6f, 0.2f));
            GUI.Label(new Rect(c1.x - 30, r.y + h - 22, 70, 20), "сбоку");
            GUI.Label(new Rect(c2.x - 30, r.y + h - 22, 70, 20), "спереди");
        }

        private static void DrawBar(Vector2 c, float angle, Color col)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, c);
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - 40, c.y - 3, 80, 6), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(c.x - 3, c.y - 30, 6, 30), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix = m;
        }
    }
}
