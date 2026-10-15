using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Процедурные звуки без аудиофайлов: гул двигателя (тон и громкость от газа и скорости),
    /// свист форсажа, гудение маневровых, удары о корпус и сигнал тревоги при низкой прочности.
    /// </summary>
    [RequireComponent(typeof(ShipFlightController))]
    public class EngineAudio : MonoBehaviour
    {
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Tooltip("Плавность изменения звука, 1/с")] public float response = 3f;

        private ShipFlightController _ship;
        private ShipDamage _damage;
        private AudioSource _engine, _boost, _rcs, _sfx;
        private AudioClip _hit, _alarm, _ring;
        private float _thr, _alarmNext;
        private const int Rate = 44100;

        public static EngineAudio Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _ship = GetComponent<ShipFlightController>();
            _damage = GetComponent<ShipDamage>();
            _engine = MakeSource("Engine", MakeEngineLoop(), true);
            _boost = MakeSource("Boost", MakeNoiseLoop(0.35f), true);
            _rcs = MakeSource("RCS", MakeNoiseLoop(0.9f), true);
            _sfx = MakeSource("SFX", null, false);
            _hit = MakeHit();
            _alarm = MakeBeep(880f, 0.18f);
            _ring = MakeChime();
        }

        private void OnEnable() => _ship.Collided += OnHit;
        private void OnDisable() { _ship.Collided -= OnHit; if (Instance == this) Instance = null; }

        private AudioSource MakeSource(string name, AudioClip clip, bool loop)
        {
            var go = new GameObject("Audio " + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = loop; s.playOnAwake = false;
            s.spatialBlend = 0f;               // звук «в кабине», не зависит от поворота головы
            s.volume = 0f;
            if (loop && clip != null) s.Play();
            return s;
        }

        private void Update()
        {
            float k = 1f - Mathf.Exp(-response * Time.deltaTime);
            bool alive = _damage == null || !_damage.Destroyed;
            float thrTarget = alive ? _ship.Throttle : 0f;
            _thr = Mathf.Lerp(_thr, thrTarget, k);
            float sp = Mathf.Clamp01(_ship.Speed / Mathf.Max(1f, _ship.maxSpeed));

            _engine.volume = masterVolume * (alive ? 0.25f + 0.55f * _thr + 0.1f * sp : 0.05f);
            _engine.pitch = 0.7f + 0.6f * _thr + 0.3f * sp;
            _boost.volume = Mathf.Lerp(_boost.volume, masterVolume * (alive && _ship.Boost && _ship.Throttle > 0.1f ? 0.45f : 0f), k);
            _boost.pitch = 0.9f + 0.4f * sp;
            float man = alive ? Mathf.Clamp01(Mathf.Abs(_ship.Pitch) + Mathf.Abs(_ship.Yaw) + Mathf.Abs(_ship.Roll) + Mathf.Abs(_ship.Strafe)) : 0f;
            _rcs.volume = Mathf.Lerp(_rcs.volume, masterVolume * 0.12f * man, k * 2f);
            _rcs.pitch = 1.6f;

            if (_damage != null && alive && _damage.Hull01 < 0.3f && Time.time >= _alarmNext)
            {
                _alarmNext = Time.time + 1.2f;
                _sfx.PlayOneShot(_alarm, masterVolume * 0.35f);
            }
        }

        private void OnHit(float dv, Vector3 dir)
        {
            float v = Mathf.Clamp01(dv / 15f);
            _sfx.pitch = Random.Range(0.85f, 1.1f);
            _sfx.PlayOneShot(_hit, masterVolume * (0.25f + 0.75f * v));
        }

        public void PlayRing() => _sfx.PlayOneShot(_ring, masterVolume * 0.6f);

        // ---------- синтез ----------

        private static AudioClip MakeEngineLoop()
        {
            // 2 с: низкие гармоники с целым числом периодов (бесшовная петля) + коричневый шум
            int n = Rate * 2;
            var d = new float[n];
            var rnd = new System.Random(7);
            float brown = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float tone = 0.5f * Mathf.Sin(2 * Mathf.PI * 55f * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 110f * t)
                           + 0.12f * Mathf.Sin(2 * Mathf.PI * 165f * t) + 0.06f * Mathf.Sin(2 * Mathf.PI * 330f * t);
                tone *= 0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 3f * t);     // лёгкая пульсация
                brown = Mathf.Clamp(brown + ((float)rnd.NextDouble() * 2f - 1f) * 0.04f, -1f, 1f) * 0.995f;
                d[i] = 0.6f * tone + 0.5f * brown;
            }
            d = Loopify(d, Rate / 20);
            var c = AudioClip.Create("EngineLoop", d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeNoiseLoop(float brightness)
        {
            int n = Rate * 2;
            var d = new float[n];
            var rnd = new System.Random(11);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)rnd.NextDouble() * 2f - 1f;
                lp += (w - lp) * brightness;
                d[i] = lp * 0.6f;
            }
            d = Loopify(d, Rate / 10);
            var c = AudioClip.Create("Noise", d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeHit()
        {
            int n = (int)(Rate * 0.9f);
            var d = new float[n];
            var rnd = new System.Random(3);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * 6f);
                lp += (((float)rnd.NextDouble() * 2f - 1f) - lp) * 0.15f;
                float thud = Mathf.Sin(2 * Mathf.PI * (70f - 30f * t) * t) * Mathf.Exp(-t * 4f);
                float ring = 0.25f * Mathf.Sin(2 * Mathf.PI * 410f * t) * Mathf.Exp(-t * 3f);   // металл корпуса
                d[i] = (0.9f * lp * env + thud + ring) * 0.8f;
            }
            var c = AudioClip.Create("Hit", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeBeep(float f, float len)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Clamp01(t * 200f) * Mathf.Clamp01((len - t) * 200f);
                d[i] = 0.5f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * env * 0.5f;
            }
            var c = AudioClip.Create("Beep", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeChime()
        {
            int n = (int)(Rate * 0.6f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float f = t < 0.12f ? 660f : 990f;
                d[i] = 0.4f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 300f);
            }
            var c = AudioClip.Create("Chime", n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>Бесшовная петля: хвост вплавляется в начало и отрезается.</summary>
        private static float[] Loopify(float[] d, int m)
        {
            int n = d.Length;
            var o = new float[n - m];
            for (int i = 0; i < n - m; i++) o[i] = d[i];
            for (int i = 0; i < m; i++)
            {
                float a = (float)i / m;
                o[i] = d[i] * a + d[n - m + i] * (1f - a);
            }
            return o;
        }
    }
}
