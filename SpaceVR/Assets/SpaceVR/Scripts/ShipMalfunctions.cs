using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceVR
{
    /// <summary>
    /// Старый битый корабль: управление «шалит».
    /// Всегда: лёгкий увод по курсу и крену, вибрация корпуса (сильнее на газу и при повреждениях).
    /// Время от времени — неисправность: двигатель глохнет, заклинивает маневровый, мигает питание,
    /// отказывает рулевая ось, двигатель дёргает вперёд, корабль тянет в сторону.
    /// Чем сильнее повреждён корпус, тем чаще. Удар может сразу вызвать поломку.
    /// Перезапуск систем: R на клавиатуре или кнопка ↵ (Enter) на руле — 2,5 с без управления, шанс починить 70%.
    /// </summary>
    [RequireComponent(typeof(ShipFlightController))]
    public class ShipMalfunctions : MonoBehaviour
    {
        public enum Fault { None, EngineSputter, StuckThruster, PowerFlicker, ControlJam, Surge, YawPull }

        public static ShipMalfunctions Instance { get; private set; }

        [Header("Постоянные «болячки»")]
        [Tooltip("Увод по курсу/крену, град/с")] public float drift = 1.2f;
        [Tooltip("Дрожь корпуса, град/с")] public float rattle = 1.5f;

        [Header("Неисправности")]
    [Tooltip("Включать случайные поломки (отключено по умолчанию — комфорт для тестов)")]
    public bool randomFaults = false;
        [Tooltip("Первая поломка не раньше, с")] public float firstFaultDelay = 25f;
        [Tooltip("Пауза между поломками при целом корпусе, с")] public Vector2 interval = new Vector2(25f, 45f);
        [Tooltip("При корпусе 0% поломки чаще во столько раз")] public float damageFrequency = 2.5f;
        [Tooltip("Шанс поломки от удара (на каждые 10 м/с)")] public float hitFaultChance = 0.35f;

        [Header("Перезапуск систем")]
        public Key rebootKey = Key.R;
        public float rebootTime = 2.5f;
        [Range(0f, 1f)] public float rebootSuccess = 0.7f;

        public Fault Active { get; private set; }
        public float TimeLeft { get; private set; }
        /// <summary>Знак/направление текущей поломки (−1 или +1).</summary>
        public float Side { get; private set; }
        /// <summary>Питание кабины 0…1 (экраны и лампы мигают при сбое).</summary>
        public float Power { get; private set; } = 1f;
        /// <summary>Двигатель работает 0…1 (для звука).</summary>
        public float Engine { get; private set; } = 1f;
        /// <summary>Сила тряски 0…1 (кресло, звук).</summary>
        public float Shake { get; private set; }
        public bool Rebooting { get; private set; }
        public float RebootProgress { get; private set; }
        public string Message { get; private set; } = "";
        public float MessageTime { get; private set; } = -100f;

        public event System.Action<Fault> FaultStarted;
        public event System.Action<Fault> FaultEnded;
        /// <summary>Хлопок при повторном запуске двигателя.</summary>
        public event System.Action Backfire;

        private ShipFlightController _ship;
        private ShipDamage _damage;
        private float _next, _sputterNext, _seed, _flickNext;
        private float _rebootEnd;
        private bool _engineOn = true;
        private int _jamAxis;

        public static string Name(Fault f)
        {
            switch (f)
            {
                case Fault.EngineSputter: return "ДВИГАТЕЛЬ ГЛОХНЕТ";
                case Fault.StuckThruster: return "ЗАКЛИНИЛО МАНЕВРОВЫЙ";
                case Fault.PowerFlicker: return "СБОЙ ПИТАНИЯ";
                case Fault.ControlJam: return "ОТКАЗ РУЛЕВОЙ ТЯГИ";
                case Fault.Surge: return "ПОМПАЖ ДВИГАТЕЛЯ";
                case Fault.YawPull: return "ТЯНЕТ В СТОРОНУ";
                default: return "";
            }
        }

        private void Awake()
        {
            Instance = this;
            _ship = GetComponent<ShipFlightController>();
            _damage = GetComponent<ShipDamage>();
            _seed = Random.value * 100f;
            _next = Time.time + firstFaultDelay;
        }

        private void OnEnable()
        {
            _ship.Collided += OnHit;
            if (_damage != null) _damage.OnRespawned += OnRespawn;
        }

        private void OnDisable()
        {
            _ship.Collided -= OnHit;
            if (_damage != null) _damage.OnRespawned -= OnRespawn;
            if (Instance == this) Instance = null;
        }

        private void OnRespawn()
        {
            End();
            _next = Time.time + firstFaultDelay;
        }

        private void OnHit(float dv, Vector3 dir)
        {
            if (Active != Fault.None || Rebooting) return;
            if (Random.value < hitFaultChance * dv / 10f)
                Trigger((Fault)Random.Range(1, 7));
        }

        /// <summary>Вызвать поломку (для отладки и сценария).</summary>
        public void Trigger(Fault f)
        {
            if (f == Fault.None) { End(); return; }
            if (Active != Fault.None) End();
            Active = f;
            Side = Random.value < 0.5f ? -1f : 1f;
            _jamAxis = Random.Range(0, 3);
            switch (f)
            {
                case Fault.EngineSputter: TimeLeft = Random.Range(5f, 8f); break;
                case Fault.StuckThruster: TimeLeft = Random.Range(4f, 7f); break;
                case Fault.PowerFlicker: TimeLeft = Random.Range(3f, 6f); break;
                case Fault.ControlJam: TimeLeft = Random.Range(4f, 6f); break;
                case Fault.Surge:
                    TimeLeft = Random.Range(1.5f, 2.5f);
                    HapticFeedbackManager.PlayEngineSurge();
                    break;
                case Fault.YawPull: TimeLeft = Random.Range(6f, 10f); break;
            }
            Say(Name(f));
            FaultStarted?.Invoke(f);
        }

        private void End()
        {
            var was = Active;
            Active = Fault.None;
            TimeLeft = 0f;
            if (!_engineOn) { _engineOn = true; Backfire?.Invoke(); }
            if (was != Fault.None) FaultEnded?.Invoke(was);
            ScheduleNext();
        }

        private void ScheduleNext()
        {
            float dmg = _damage != null ? 1f - _damage.Hull01 : 0f;
            _next = Time.time + Random.Range(interval.x, interval.y) / Mathf.Lerp(1f, damageFrequency, dmg);
        }

        public void StartReboot()
        {
            if (Rebooting) return;
            Rebooting = true;
            _rebootEnd = Time.time + rebootTime;
            Say("ПЕРЕЗАПУСК СИСТЕМ…");
        }

        private void Say(string m) { Message = m; MessageTime = Time.time; }

        private void Update()
        {
            bool dead = _damage != null && _damage.Destroyed;
            bool menuOpen = GameMenuManager.Instance != null && GameMenuManager.Instance.CurrentState != GameMenuManager.MenuState.Hidden;
            var kb = Keyboard.current;
            bool rebootInput = kb != null && kb[rebootKey].wasPressedThisFrame;
            rebootInput |= ThrustMasterInput.Instance != null && ThrustMasterInput.Instance.RebootPressed;
            if (!dead && !menuOpen && rebootInput) StartReboot();

            float t = Time.time;
            float dmg = _damage != null ? 1f - _damage.Hull01 : 0f;
            float thr = _ship.Throttle;

            // --- постоянные болячки ---
            float n1 = Mathf.PerlinNoise(_seed, t * 0.07f) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(_seed + 10f, t * 0.09f) * 2f - 1f;
            float driftK = drift * (1f + 2f * dmg);
            var dist = new Vector3(0f, n1 * driftK, n2 * driftK * 0.8f);
            float shake = 0.15f + 0.35f * thr + 0.4f * dmg;
            float j1 = Mathf.PerlinNoise(_seed + 20f, t * 9f) * 2f - 1f;
            float j2 = Mathf.PerlinNoise(_seed + 30f, t * 11f) * 2f - 1f;
            dist += new Vector3(j1, 0f, j2) * rattle * shake;

            float thrust = 1f, extra = 0f;
            var auth = Vector3.one;
            float power = 1f;

            // --- текущая поломка ---
            if (Active != Fault.None)
            {
                TimeLeft -= Time.deltaTime;
                float k = Mathf.Clamp01(TimeLeft * 2f);   // плавное затухание в конце
                switch (Active)
                {
                    case Fault.EngineSputter:
                        if (t >= _sputterNext)
                        {
                            bool on = Random.value < 0.45f;
                            if (on && !_engineOn) Backfire?.Invoke();
                            _engineOn = on;
                            _sputterNext = t + Random.Range(0.08f, 0.45f);
                        }
                        thrust = _engineOn ? Random.Range(0.6f, 1f) : 0f;
                        shake += 0.5f;
                        break;
                    case Fault.StuckThruster:
                        dist.z += Side * 32f * k;
                        dist.y += Side * 6f * k;
                        shake += 0.3f;
                        break;
                    case Fault.PowerFlicker:
                        if (t >= _flickNext) { _flickNext = t + Random.Range(0.04f, 0.3f); Power = Random.value < 0.5f ? Random.Range(0f, 0.3f) : 1f; }
                        power = Power;
                        auth *= 0.6f;
                        break;
                    case Fault.ControlJam:
                        auth[_jamAxis] = 0.05f;
                        break;
                    case Fault.Surge:
                        extra = 35f * k;
                        shake += 0.8f;
                        dist.x += Mathf.Sin(t * 23f) * 4f;
                        break;
                    case Fault.YawPull:
                        dist.y += Side * 11f * k;
                        dist.z += Side * 4f * k;
                        break;
                }
                if (TimeLeft <= 0f) End();
            }
            else if (randomFaults && !dead && !Rebooting && t >= _next)
            {
                Trigger((Fault)Random.Range(1, 7));
            }
            if (Active != Fault.PowerFlicker) Power = Mathf.MoveTowards(Power, 1f, Time.deltaTime * 3f);

            // --- перезапуск ---
            if (Rebooting)
            {
                RebootProgress = 1f - Mathf.Clamp01((_rebootEnd - t) / rebootTime);
                auth *= 0.1f;
                thrust = 0f;
                power = Mathf.Min(power, 0.15f + 0.1f * Mathf.Sin(t * 30f));
                if (t >= _rebootEnd)
                {
                    Rebooting = false;
                    RebootProgress = 0f;
                    if (Active == Fault.None) Say("СИСТЕМЫ В НОРМЕ");
                    else if (Random.value < rebootSuccess) { Say("ИСПРАВЛЕНО: " + Name(Active)); End(); }
                    else Say("ПЕРЕЗАПУСК НЕ ПОМОГ");
                }
            }

            if (dead) { thrust = 0f; power = Mathf.Min(power, 0.2f); }
            Power = Mathf.Min(Power, power);
            Engine = Mathf.MoveTowards(Engine, dead || Rebooting ? 0f : thrust > 0.05f || thr < 0.05f ? 1f : 0f, Time.deltaTime * 12f);
            Shake = Mathf.Clamp01(shake);

            _ship.ThrustMultiplier = thrust;
            _ship.ExtraThrust = extra;
            _ship.AngularDisturbance = dead ? Vector3.zero : dist;
            _ship.AxisAuthority = auth;
        }
    }
}
