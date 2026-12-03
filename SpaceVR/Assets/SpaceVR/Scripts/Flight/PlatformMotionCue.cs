using _4DOF;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceVR
{
    /// <summary>
    /// Переводит движение корабля в наклоны кресла (motion cueing):
    /// разгон — кресло назад, торможение — вперёд, вираж — крен наружу, начало вращения — короткий толчок в его сторону.
    /// Всё сглажено, ограничено ходом платформы и умножено на общую интенсивность.
    /// Выход: платформа 4DOF через приложение X-DOF (общая память Windows, 6 каналов).
    /// Без стенда — только экранный индикатор (проверка без платформы).
    /// Аварийная остановка: Backspace или кнопка Home на руле — кресло плавно возвращается в ноль.
    /// </summary>
    public class PlatformMotionCue : MonoBehaviour
    {
        public static PlatformMotionCue Instance { get; private set; }

        public ShipFlightController ship;
        [Range(0f, 1f)] public float intensity = 0.7f;

        [Header("Пределы кресла, град (настроить под стенд X-DOF)")]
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

        [Header("Выход на платформу 4DOF (X-DOF)")]
        [Tooltip("Отправлять телеметрию в X-DOF: общая память \"2DOFMemoryDataGrabber\", каналы Pitch, Roll, Yaw, Surge, Sway, Heave")]
        public bool send4DOF = true;

        [Header("Безопасность и отладка")]
        public bool emergencyStop;
        public Key emergencyKey = Key.Backspace;
        [Tooltip("Экранный отладочный индикатор; в обычной игре выключен")]
        public bool showIndicator;

        /// <summary>Команда кресла, град: тангаж &gt; 0 — кресло назад (нос вверх), крен &gt; 0 — вправо.</summary>
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public string Status { get; private set; } = "";

        private Vector3 _accLp, _rateLp;
        private float _kickPitch, _kickRoll;
        private bool _prevBoost;
        private MotionTelemetrySender _sender;
        private float _nextSenderRetry;

        private void Awake()
        {
            Instance = this;
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void OnEnable()
        {
            if (ship != null) ship.Collided += OnCollided;
            if (send4DOF)
            {
                StartSender();
            }
        }

        private void OnDisable()
        {
            if (ship != null) ship.Collided -= OnCollided;
            Send(0f, 0f);
            _sender?.Dispose(); _sender = null;
            if (Instance == this) Instance = null;
        }

        public void ToggleEmergencyStop() => emergencyStop = !emergencyStop;

        public void AddImpulse(float pitchDeg, float rollDeg)
        {
            _kickPitch = Mathf.Clamp(_kickPitch + pitchDeg, -10f, 10f);
            _kickRoll = Mathf.Clamp(_kickRoll + rollDeg, -10f, 10f);
        }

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

            // X-DOF может быть запущен позже Unity или временно закрыть общую
            // память. Периодически восстанавливаем отправитель, чтобы платформа
            // не оставалась навсегда в состоянии «не двигается».
            if (send4DOF && (_sender == null || !_sender.IsSending) &&
                Time.unscaledTime >= _nextSenderRetry)
            {
                StartSender();
                _nextSenderRetry = Time.unscaledTime + 1f;
            }

            if (ship.Boost && !_prevBoost && ship.EffectiveThrottle > 0.1f)
            {
                AddImpulse(3.2f, 0f); // толчок кресла назад при старте форсажа
            }
            _prevBoost = ship.Boost;

            // Сглаженные ускорения (x — вправо, z — вперёд) и угловые скорости (x — тангаж, z — крен)
            // Корабль может поворачивать носом без мгновенного изменения world velocity.
            // Для платформы это всё равно ощущается как боковое ускорение в вираже:
            // a = v * yawRate. Без этой составляющей новый ввод руля по рысканию
            // практически не давал крена кресла.
            var cueAcceleration = ship.LocalAcceleration;
            cueAcceleration.x += Mathf.Clamp(
                ship.Speed * ship.LocalAngularVelocity.y * Mathf.Deg2Rad,
                -20f, 20f);
            _accLp = Vector3.Lerp(_accLp, cueAcceleration, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, accelSmoothing)));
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
            _kickPitch = Mathf.MoveTowards(_kickPitch, 0f, 30f * dt);
            _kickRoll = Mathf.MoveTowards(_kickRoll, 0f, 30f * dt);

            pitch *= intensity; roll *= intensity;
            if (emergencyStop) { pitch = 0f; roll = 0f; }
            pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);
            roll = Mathf.Clamp(roll, -rollLimit, rollLimit);

            float step = maxTiltSpeed * dt;
            Pitch = Mathf.MoveTowards(Pitch, pitch, step);
            Roll = Mathf.MoveTowards(Roll, roll, step);

            Send(Pitch, Roll);
            Status = (emergencyStop ? "СТОП  " : "") +
                     (_sender == null ? "4DOF ВЫКЛ" :
                      _sender.IsSending ? "4DOF OK" :
                      "4DOF НЕТ ОТПРАВКИ");
            if (_sender != null && !string.IsNullOrEmpty(_sender.LastError))
                Status += ": " + _sender.LastError;
        }

        private void Send(float pitchCue, float rollCue)
        {
            if (_sender == null) return;
            // Углы как у Transform в Unity: Pitch > 0 — нос вниз, Roll > 0 — крен влево
            float outPitch = (invertPitch ? 1f : -1f) * pitchCue;
            float outRoll = (invertRoll ? 1f : -1f) * rollCue;
            // Рыскание — скорость поворота, град/с; ускорения — в осях корабля, м/с²
            var rate = ship != null ? ship.LocalAngularVelocity : Vector3.zero;
            _sender.Data.Set(outPitch, outRoll, rate.y,
                Mathf.Clamp(_accLp.z, -20f, 20f),
                Mathf.Clamp(_accLp.x, -20f, 20f),
                Mathf.Clamp(_accLp.y, -20f, 20f));
        }

        private void StartSender()
        {
            _sender?.Dispose();
            _sender = new MotionTelemetrySender();
            _sender.Data.Reset();
            _sender.Start();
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
