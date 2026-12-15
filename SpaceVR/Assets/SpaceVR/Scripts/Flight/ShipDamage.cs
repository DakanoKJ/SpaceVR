using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Прочность корпуса. Удар отнимает (Δv − порог) × damagePerMs.
    /// При нуле — корабль «разрушен»: в свободных режимах возвращается на старт, в миссии ждёт явного рестарта.
    /// </summary>
    [RequireComponent(typeof(ShipFlightController))]
    public class ShipDamage : MonoBehaviour
    {
        public float maxHull = 100f;
        [Tooltip("Удары мягче этого (м/с) не повреждают")] public float safeDeltaV = 1.5f;
        [Tooltip("Урон за каждый м/с удара сверх порога")] public float damagePerMs = 4f;
        [Tooltip("Пауза после разрушения, с")] public float respawnDelay = 3f;
        [Tooltip("Автоматически восстанавливать корабль после разрушения. В сюжетной миссии отключается.")]
        public bool autoRespawn = true;

        public float Hull { get; private set; }
        public float Hull01 => maxHull > 0 ? Hull / maxHull : 0f;
        public bool Destroyed { get; private set; }
        public float LastHitTime { get; private set; } = -100f;
        public float LastHit { get; private set; }

        public event System.Action OnDestroyed;
        public event System.Action OnRespawned;

        private ShipFlightController _ship;
        private Rigidbody _rb;
        private Vector3 _startPos;
        private Quaternion _startRot;
        private float _respawnAt;
        private Vector3 _originShift;

        private void Awake()
        {
            _ship = GetComponent<ShipFlightController>();
            _rb = GetComponent<Rigidbody>();
            Hull = maxHull;
            _startPos = transform.position;
            _startRot = transform.rotation;
        }

        private void OnEnable()
        {
            _ship.Collided += OnHit;
            FloatingOrigin.Shifted += OnShift;
        }

        private void OnDisable()
        {
            _ship.Collided -= OnHit;
            FloatingOrigin.Shifted -= OnShift;
        }

        private void OnShift(Vector3 d) => _originShift += d;

        private void OnHit(float dv, Vector3 dir)
        {
            if (Destroyed) return;
            float dmg = Mathf.Max(0f, dv - safeDeltaV) * damagePerMs;
            if (dmg <= 0f) return;
            LastHit = dmg;
            LastHitTime = Time.time;
            Hull = Mathf.Max(0f, Hull - dmg);
            if (Hull <= 0f) Kill();
        }

        public void Kill()
        {
            if (Destroyed) return;
            Destroyed = true;
            Hull = 0f;
            _respawnAt = Time.time + respawnDelay;
            _ship.enabled = false;            // управление отключено, корабль кувыркается по инерции
            _rb.angularVelocity += Random.onUnitSphere * 1.5f;
            OnDestroyed?.Invoke();
        }

        private void Update()
        {
            if (autoRespawn && Destroyed && Time.time >= _respawnAt) Respawn();
        }

        public void Respawn()
        {
            Destroyed = false;
            Hull = maxHull;
            // Старт сдвигается вместе с миром (плавающий ноль)
            _rb.position = _startPos + _originShift;
            _rb.rotation = _startRot;
            transform.SetPositionAndRotation(_rb.position, _rb.rotation);
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _ship.ResetMotionState();
            _ship.enabled = true;
            OnRespawned?.Invoke();
        }

        /// <summary>Отремонтировать (например, при прохождении трассы).</summary>
        public void Repair(float amount) { if (!Destroyed) Hull = Mathf.Min(maxHull, Hull + amount); }
    }
}
