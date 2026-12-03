using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Визуальные эффекты внутри кабины:
    /// - Сноп искр при столкновении или критическом состоянии корпуса (< 35%)
    /// - Лёгкий криогенный пар по краям фонаря при сбросе охладителя
    /// </summary>
    public class CockpitEffects : MonoBehaviour
    {
        public static CockpitEffects Instance { get; private set; }

        public ShipFlightController ship;
        public Material particleMaterial;
        private ShipDamage _dmg;
        private ParticleSystem _sparks;
        private ParticleSystem _mist;
        private Material _matAdd;
        private Texture2D _glowTex;
        private float _nextLowHullSpark;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship == null) { enabled = false; return; }

            _dmg = ship.GetComponent<ShipDamage>();
            ship.Collided += OnCollided;

            BuildEffects();
        }

        private void OnDestroy()
        {
            if (ship != null) ship.Collided -= OnCollided;
            if (_glowTex != null) Destroy(_glowTex);
            if (_matAdd != null) Destroy(_matAdd);
            if (Instance == this) Instance = null;
        }

        public void EnsureBuilt(ShipFlightController targetShip)
        {
            if (targetShip != null) ship = targetShip;
            if (ship == null) return;
            BuildEffects();
        }

        private void BuildEffects()
        {
            var existingSparks = CockpitControlsAnimator.FindDeep(ship.transform, "Cockpit_Sparks");
            var existingMist = CockpitControlsAnimator.FindDeep(ship.transform, "Cockpit_CoolantMist");
            if (existingSparks != null && existingMist != null)
            {
                _sparks = existingSparks.GetComponent<ParticleSystem>();
                _mist = existingMist.GetComponent<ParticleSystem>();
                if (_sparks != null && _mist != null) return;
            }

            Material useMat = particleMaterial;
            if (useMat == null)
            {
                useMat = Resources.Load<Material>("SpaceVR/Materials/MAT_CockpitGlow");
            }
            if (useMat == null)
            {
                _glowTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var pix = new Color[32 * 32];
                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float dx = (x - 15.5f) / 15.5f;
                        float dy = (y - 15.5f) / 15.5f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        pix[y * 32 + x] = new Color(1f, 1f, 1f, a * a * a);
                    }
                }
                _glowTex.SetPixels(pix); _glowTex.Apply();

                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (sh != null)
                {
                    _matAdd = new Material(sh);
                    _matAdd.mainTexture = _glowTex; _matAdd.SetTexture("_BaseMap", _glowTex);
                    _matAdd.SetFloat("_Surface", 1f); _matAdd.SetFloat("_Blend", 2f);
                    _matAdd.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    _matAdd.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    _matAdd.SetInt("_ZWrite", 0);
                    _matAdd.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _matAdd.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    _matAdd.renderQueue = 3100;
                    useMat = _matAdd;
                }
            }

            var eye = CockpitControlsAnimator.FindDeep(ship.transform, "PILOT_EyePoint");
            Vector3 eyePos = eye != null ? eye.position : ship.transform.position + Vector3.up * 1.2f;
            Vector3 fwd = ship.ForwardWorld;
            Vector3 up = ship.UpWorld;

            // 1. Искры под приборной панелью
            var sparkGo = new GameObject("Cockpit_Sparks");
            sparkGo.transform.SetParent(ship.transform, false);
            sparkGo.transform.position = eyePos + fwd * 0.55f - up * 0.28f;
            sparkGo.transform.rotation = Quaternion.LookRotation(-fwd + up * 0.4f, up);

            _sparks = sparkGo.AddComponent<ParticleSystem>();
            var sm = _sparks.main;
            sm.playOnAwake = false;
            sm.loop = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.Local;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
            sm.startColor = new Color(1f, 0.72f, 0.22f, 0.95f);
            sm.gravityModifier = 0.25f;
            var sem = _sparks.emission; sem.enabled = false;
            var ssh = _sparks.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 45f; ssh.radius = 0.25f;
            var spsr = sparkGo.GetComponent<ParticleSystemRenderer>();
            spsr.renderMode = ParticleSystemRenderMode.Stretch;
            spsr.velocityScale = 0.05f;
            spsr.lengthScale = 2.0f;
            if (useMat != null) spsr.sharedMaterial = useMat;

            // 2. Крио-пар по краям фонаря при сбросе охладителя
            var mistGo = new GameObject("Cockpit_CoolantMist");
            mistGo.transform.SetParent(ship.transform, false);
            mistGo.transform.position = eyePos + fwd * 0.75f + up * 0.1f;
            mistGo.transform.rotation = Quaternion.LookRotation(-fwd, up);

            _mist = mistGo.AddComponent<ParticleSystem>();
            var mm = _mist.main;
            mm.playOnAwake = false;
            mm.loop = false;
            mm.simulationSpace = ParticleSystemSimulationSpace.Local;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            mm.startColor = new Color(0.65f, 0.92f, 1.0f, 0.22f);
            var mem = _mist.emission; mem.enabled = false;
            var msh = _mist.shape; msh.shapeType = ParticleSystemShapeType.Box; msh.scale = new Vector3(1.1f, 0.5f, 0.1f);
            var mpsr = mistGo.GetComponent<ParticleSystemRenderer>();
            if (useMat != null) mpsr.sharedMaterial = useMat;
        }

        private void OnCollided(float deltaV, Vector3 localDir)
        {
            if (_sparks != null && deltaV > 1.5f)
            {
                _sparks.Emit(Mathf.Clamp(Mathf.RoundToInt(deltaV * 4f), 8, 35));
            }
        }

        public void PlayCoolantMist()
        {
            if (_mist != null) _mist.Emit(24);
        }

        private void Update()
        {
            if (_dmg != null && !_dmg.Destroyed && _dmg.Hull01 < 0.35f && Time.time >= _nextLowHullSpark)
            {
                _nextLowHullSpark = Time.time + Random.Range(0.8f, 2.6f);
                if (_sparks != null) _sparks.Emit(Random.Range(4, 12));
            }
        }
    }
}
