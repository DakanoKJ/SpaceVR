using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Космическая пыль и скоростные звёздные шлейфы вокруг пилота.
    /// Частицы неподвижны в мире и «переезжают» в кубе вокруг игрока,
    /// вытягиваясь в шлейфы пропорционально скорости и форсажу корабля.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class SpaceDust : MonoBehaviour
    {
        public Transform follow;
        public int count = 900;
        [Tooltip("Ребро куба с пылью, м")] public float boxSize = 70f;
        public Vector2 particleSize = new Vector2(0.03f, 0.09f);

        [Header("Шлейфы скорости")]
        [Tooltip("Мин. скорость для появления шлейфов, м/с")] public float streakMinSpeed = 6f;
        [Tooltip("Скорость полного вытягивания шлейфов, м/с")] public float streakMaxSpeed = 120f;
        [Tooltip("Множитель вытягивания по скорости камеры")] public float maxCameraVelocityScale = 0.085f;
        [Tooltip("Доп. длина шлейфов при форсаже")] public float boostLengthMul = 1.65f;

        private ParticleSystem _ps;
        private ParticleSystemRenderer _psr;
        private ParticleSystem.Particle[] _parts;
        private ShipFlightController _ship;
        private Texture2D _glowTex;

        private void Start()
        {
            _ps = GetComponent<ParticleSystem>();
            _psr = GetComponent<ParticleSystemRenderer>();
            _ship = follow != null ? follow.GetComponentInParent<ShipFlightController>() : null;
            if (_ship == null) _ship = FindAnyObjectByType<ShipFlightController>();

            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.loop = true;
            var em = _ps.emission; em.enabled = false;

            SetupStreakRenderer();

            var c = follow != null ? follow.position : transform.position;
            _parts = new ParticleSystem.Particle[count];
            for (int i = 0; i < count; i++)
            {
                _parts[i].position = c + new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * (boxSize * 0.5f);
                _parts[i].startSize = Random.Range(particleSize.x, particleSize.y);
                bool bright = Random.value > 0.72f;
                _parts[i].startColor = bright
                    ? new Color(0.55f, 0.88f, 1f, Random.Range(0.55f, 0.95f))
                    : new Color(0.75f, 0.85f, 1f, Random.Range(0.20f, 0.65f));
                _parts[i].startLifetime = 1e6f;
                _parts[i].remainingLifetime = 1e6f;
            }
            _ps.Play();
            _ps.SetParticles(_parts, count);
        }

        private void SetupStreakRenderer()
        {
            if (_psr == null) return;

            _psr.renderMode = ParticleSystemRenderMode.Stretch;
            _psr.velocityScale = 0f;
            _psr.cameraVelocityScale = 0.02f;
            _psr.lengthScale = 1.2f;

            // Создаём мягкую радиальную текстуру, чтобы частицы не были квадратами
            _glowTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            _glowTex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x - 31.5f) / 31.5f;
                    float dy = (y - 31.5f) / 31.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * a;
                    pixels[y * 64 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _glowTex.SetPixels(pixels);
            _glowTex.Apply();

            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (sh != null)
            {
                var mat = new Material(sh);
                mat.SetTexture("_BaseMap", _glowTex);
                mat.mainTexture = _glowTex;
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 2f);   // Additive
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
                _psr.sharedMaterial = mat;
            }
        }

        private void LateUpdate()
        {
            if (follow == null || _parts == null) return;

            // Динамическое вытягивание шлейфов от скорости и форсажа
            if (_psr != null && _ship != null)
            {
                float spd = _ship.Speed;
                float t = Mathf.InverseLerp(streakMinSpeed, streakMaxSpeed, spd);
                bool boost = _ship.Boost;
                float mul = boost ? boostLengthMul : 1f;
                _psr.cameraVelocityScale = Mathf.Lerp(0.005f, maxCameraVelocityScale * mul, t);
                _psr.lengthScale = Mathf.Lerp(1.1f, 3.2f * mul, t);
            }

            var c = follow.position;
            float half = boxSize * 0.5f;
            int n = _ps.GetParticles(_parts);
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                var p = _parts[i].position - c;
                if (p.x > half || p.x < -half || p.y > half || p.y < -half || p.z > half || p.z < -half)
                {
                    p.x = Mathf.Repeat(p.x + half, boxSize) - half;
                    p.y = Mathf.Repeat(p.y + half, boxSize) - half;
                    p.z = Mathf.Repeat(p.z + half, boxSize) - half;
                    _parts[i].position = c + p;
                    changed = true;
                }
                _parts[i].remainingLifetime = 1e6f;
            }
            if (changed) _ps.SetParticles(_parts, n);
        }

        private void OnDestroy()
        {
            if (_glowTex != null) Destroy(_glowTex);
        }
    }
}
