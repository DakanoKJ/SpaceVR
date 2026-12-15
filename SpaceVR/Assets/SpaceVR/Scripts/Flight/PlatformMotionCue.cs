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
        public float surgeGain = 0.75f;
        public float swayGain = 0.95f;
        [Header("Прямой наклон от штурвала/руля, град")]
        [Tooltip("Прямой наклон кресла по тангажу при отклонении штурвала, град")] public float controlPitchGain = 10f;
        [Tooltip("Прямой крен кресла при крене/повороте штурвалом и рулём, град")] public float controlRollGain = 12f;
        [Header("Толчок от вращения, град на град/с")]
        public float pitchRateGain = 0.18f;
        public float rollRateGain = 0.20f;
        [Tooltip("За сколько секунд толчок от вращения уходит в ноль")] public float washout = 1.2f;
        [Tooltip("Сглаживание ускорений, с")] public float accelSmoothing = 0.25f;
        [Tooltip("Предельная скорость наклона кресла, град/с")] public float maxTiltSpeed = 55f;
        [Tooltip("Вибрация кресла от тряски корпуса, ударов, торможения и форсажа, град")] public float vibration = 1.2f;
        [Tooltip("Амплитуда тряски платформы в форсаже, град")] public float boostShake = 8.0f;
        [Tooltip("Покачивание от турбулентности на высокой скорости и в полёте, град")] public float turbulence = 0.85f;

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
        public float VibrationLevel { get; private set; }
        public float TurbulenceLevel { get; private set; }
        public string Status { get; private set; } = "";

        private Vector3 _accLp, _rateLp;
        private float _kickPitch, _kickRoll;
        private float _basePitch, _baseRoll;
        private float _impactShake;
        private bool _boostActive;
        private bool _prevBoost;
        private bool _prevHardBrake;
        private float _nextBrakeCueTime;
        private ShipDamage _damage;
        private MotionTelemetrySender _sender;
        private float _nextSenderRetry;

        private void Awake()
        {
            Instance = this;
            BindShip();
        }

        private void BindShip()
        {
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship != null && _damage == null)
                _damage = ship.GetComponent<ShipDamage>();
        }

        private void OnEnable()
        {
            BindShip();
            if (ship != null) ship.Collided += OnCollided;
            if (_damage != null) _damage.OnRespawned += ResetMotionState;
            if (send4DOF)
            {
                StartSender();
            }
        }

        private void OnDisable()
        {
            if (ship != null) ship.Collided -= OnCollided;
            if (_damage != null) _damage.OnRespawned -= ResetMotionState;
            Send(0f, 0f);
            _sender?.Dispose(); _sender = null;
            if (Instance == this) Instance = null;
        }

        public void ToggleEmergencyStop() => emergencyStop = !emergencyStop;

        /// <summary>Полный сброс фильтров, импульсов и углов платформы при респауне или перезапуске миссии.</summary>
        public void ResetMotionState()
        {
            _accLp = Vector3.zero;
            _rateLp = Vector3.zero;
            _kickPitch = 0f;
            _kickRoll = 0f;
            _impactShake = 0f;
            _basePitch = 0f;
            _baseRoll = 0f;
            Pitch = 0f;
            Roll = 0f;
            VibrationLevel = 0f;
            TurbulenceLevel = 0f;
            _boostActive = false;
            _prevBoost = false;
            _prevHardBrake = false;
            Send(0f, 0f);
        }

        public void AddImpulse(float pitchDeg, float rollDeg)
        {
            _kickPitch = Mathf.Clamp(_kickPitch + pitchDeg, -10f, 10f);
            _kickRoll = Mathf.Clamp(_kickRoll + rollDeg, -10f, 10f);
        }

        private void OnCollided(float deltaV, Vector3 localDir)
        {
            // удар — короткий рывок кресла против направления удара + затухающая вибрация корпуса
            _kickPitch += Mathf.Clamp(-localDir.z * deltaV * 0.8f, -8f, 8f);
            _kickRoll += Mathf.Clamp(-localDir.x * deltaV * 0.8f, -8f, 8f);
            _impactShake = Mathf.Clamp01(_impactShake + Mathf.Clamp01(deltaV / 12f));
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[emergencyKey].wasPressedThisFrame) ToggleEmergencyStop();
            if (ship == null)
            {
                BindShip();
                if (ship != null) ship.Collided += OnCollided;
                if (_damage != null) _damage.OnRespawned += ResetMotionState;
            }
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

            // В меню, чёрном интро, на экране итогов и после гибели корабля плавно возвращаем капсулу в горизонт
            bool shipDead = _damage != null && _damage.Destroyed;
            if (GameMenuManager.IsMenuBlockingFlight || shipDead)
            {
                float menuStep = maxTiltSpeed * Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
                _basePitch = Mathf.MoveTowards(_basePitch, 0f, menuStep);
                _baseRoll = Mathf.MoveTowards(_baseRoll, 0f, menuStep);
                Pitch = _basePitch;
                Roll = _baseRoll;
                _accLp = Vector3.zero;
                _rateLp = Vector3.zero;
                _kickPitch = 0f;
                _kickRoll = 0f;
                VibrationLevel = 0f;
                TurbulenceLevel = 0f;
                _impactShake = 0f;
                _boostActive = false;
                _prevBoost = false;
                _prevHardBrake = false;
                Send(Pitch, Roll);
                UpdateStatusText();
                return;
            }

            bool boostActive = ship.Boost && ship.EffectiveThrottle > 0.1f;
            _boostActive = boostActive;
            if (boostActive && !_prevBoost)
            {
                AddImpulse(3.2f, 0f); // толчок кресла назад при старте форсажа
            }
            _prevBoost = boostActive;

            bool hardBrake = ship.Brake > 0.55f && ship.Speed > 18f;
            if (hardBrake && !_prevHardBrake && Time.time >= _nextBrakeCueTime)
            {
                _nextBrakeCueTime = Time.time + 0.65f;
                float brakeStrength = Mathf.Clamp01(ship.Speed / 90f);
                AddImpulse(-3.2f * Mathf.Max(0.45f, brakeStrength), 0f); // клевок кресла вперёд при резком торможении
                HapticFeedbackManager.PlayHardBrake(Mathf.Max(0.5f, brakeStrength));
                if (EngineAudio.Instance != null) EngineAudio.Instance.PlayBrakeBurst(brakeStrength);
            }
            _prevHardBrake = hardBrake;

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

            float controlPitch = -ship.Pitch * controlPitchGain; // штурвал на себя (Pitch < 0) -> нос вверх -> кресло назад (+Pitch)
            float controlRoll = Mathf.Clamp(ship.Roll * 0.85f + ship.Yaw * 0.55f, -1f, 1f) * controlRollGain;

            float pitch = surgeGain * _accLp.z          // разгон — кресло назад
                        + controlPitch                  // устойчивый наклон при манёвре штурвалом
                        + pitchRateGain * -rateHp.x     // нос пошёл вверх — толчок назад
                        + _kickPitch;
            float roll = -swayGain * _accLp.x           // центростремительное ускорение вправо — крен влево (наружу)
                        + controlRoll                   // устойчивый крен при манёвре штурвалом/рулём
                        + rollRateGain * rateHp.z       // начал крениться вправо — толчок вправо
                        + _kickRoll;

            // Динамическая вибрация платформы (удары, форсаж, резкое торможение, перегрев, луч захвата)
            _impactShake = Mathf.MoveTowards(_impactShake, 0f, 1.8f * dt);
            float vibAmp = _impactShake;
            if (boostActive) vibAmp += 0.85f;
            if (hardBrake) vibAmp += 0.55f;
            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && rdm.isActiveAndEnabled)
            {
                if (rdm.CoreTemperature > 600f) vibAmp += 0.35f;
                if (rdm.State == ReactorDeliveryMission.MissionState.DockingSequence) vibAmp += 0.30f;
            }
            VibrationLevel = Mathf.Clamp(vibAmp, 0f, 1.4f);

            // Тяжёлая 2DOF-капсула физически отрабатывает раскачку 1.1..1.8 Гц (0.35..0.45 с на полупериод) с крупной амплитудой
            float t = Time.time;
            float waveP = Mathf.Sin(t * 7.2f) * 0.72f + Mathf.Sin(t * 10.5f) * 0.28f;
            float waveR = Mathf.Cos(t * 8.4f + 0.8f) * 0.72f + Mathf.Sin(t * 11.8f) * 0.28f;
            float boostScale = (boostActive && intensity > 0.05f) ? Mathf.Max(intensity, 0.85f) : 0f;
            float vibPitch = waveP * (VibrationLevel * vibration * intensity + boostShake * boostScale);
            float vibRoll = waveR * (VibrationLevel * vibration * 0.85f * intensity + boostShake * 0.9f * boostScale);

            // Покачивания от турбулентности на высокой скорости и форсаже
            float speedFactor = Mathf.Clamp01((ship.Speed - 35f) / 110f);
            TurbulenceLevel = Mathf.Clamp01(speedFactor * 0.75f + (boostActive ? 0.35f : 0f));
            float turbPitch = (Mathf.PerlinNoise(t * 1.35f, 0.37f) - 0.5f) * 2f * TurbulenceLevel * turbulence;
            float turbRoll = (Mathf.PerlinNoise(0.71f, t * 1.15f) - 0.5f) * 2f * TurbulenceLevel * turbulence * 1.2f;

            pitch += turbPitch;
            roll += turbRoll;

            _kickPitch = Mathf.MoveTowards(_kickPitch, 0f, 30f * dt);
            _kickRoll = Mathf.MoveTowards(_kickRoll, 0f, 30f * dt);

            pitch *= intensity; roll *= intensity;
            if (emergencyStop) { pitch = 0f; roll = 0f; vibPitch = 0f; vibRoll = 0f; }

            // Запас хода до пределов кресла во время форсажа (7.5°), чтобы раскачка ±7..8° шла полностью без обрезки по потолку
            float shakeReserve = boostActive ? 7.5f : (VibrationLevel > 0.2f ? 2.5f : 0f);
            pitch = Mathf.Clamp(pitch, pitchMin + shakeReserve, pitchMax - shakeReserve);
            roll = Mathf.Clamp(roll, -(rollLimit - shakeReserve), rollLimit - shakeReserve);

            float step = maxTiltSpeed * dt;
            _basePitch = Mathf.MoveTowards(_basePitch, pitch, step);
            _baseRoll = Mathf.MoveTowards(_baseRoll, roll, step);

            // Накладываем раскачку поверх базового угла
            Pitch = Mathf.Clamp(_basePitch + vibPitch, pitchMin, pitchMax);
            Roll = Mathf.Clamp(_baseRoll + vibRoll, -rollLimit, rollLimit);

            Send(Pitch, Roll);
            UpdateStatusText();
        }

        private void UpdateStatusText()
        {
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
            float t = Time.time;
            float boostRumble = (_boostActive && !emergencyStop && intensity > 0.05f) ? 14.0f * Mathf.Max(intensity, 0.85f) : 0f;
            float vibHeave = Mathf.Sin(t * 9.2f) * (VibrationLevel * 3.0f + boostRumble);
            float vibSurge = Mathf.Cos(t * 7.5f) * boostRumble * 0.85f;
            float vibSway = Mathf.Sin(t * 8.6f + 0.7f) * boostRumble * 0.85f;
            _sender.Data.Set(outPitch, outRoll, rate.y,
                Mathf.Clamp(_accLp.z + _kickPitch * 1.2f + vibSurge, -20f, 20f),
                Mathf.Clamp(_accLp.x + _kickRoll * 1.2f + vibSway, -20f, 20f),
                Mathf.Clamp(_accLp.y + vibHeave, -20f, 20f));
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
