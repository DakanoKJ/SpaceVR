using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceVR
{
    /// <summary>
    /// Управляет стартовым переходом при запуске игры:
    /// чёрное пространство вокруг игрока (меню) → экран инициализации → разлёт пространства на белые частицы и открытие кабины.
    /// </summary>
    public sealed class IntroTransitionController : MonoBehaviour
    {
        public enum IntroState
        {
            Inactive,
            BlackVoid,
            Initializing,
            Shattering,
            Completed
        }

        public static IntroTransitionController Instance { get; private set; }
        public const int IntroUiLayer = 5;

        [Header("Тайминги перехода")]
        public float initDuration = 2.2f;
        public float shatterFadeDuration = 0.65f;
        public float shatterSettleDuration = 1.6f;

        public IntroState State { get; private set; } = IntroState.Inactive;
        public bool IsInBlackVoid => State == IntroState.BlackVoid;
        public bool IsInitializing => State == IntroState.Initializing;
        public bool IsShattering => State == IntroState.Shattering;
        public bool IsCompleted => State == IntroState.Completed;
        public float InitProgress01 { get; private set; }
        public bool VoidDomeActive => _voidDome != null && _voidDome.activeInHierarchy;
        public float VoidOverlayAlpha => _voidMat != null ? _voidMat.color.a : 0f;
        public int ActiveShatterParticleCount =>
            (_shardPs != null ? _shardPs.particleCount : 0) +
            (_dustPs != null ? _dustPs.particleCount : 0);

        private static readonly string[] StageLabels =
        {
            "КАЛИБРОВКА VR-ОПТИКИ И СЕНСОРОВ",
            "ЗАПУСК РЕАКТОРА И СИЛОВОЙ УСТАНОВКИ",
            "АКТИВАЦИЯ MFD И ГОЛОГРАФИЧЕСКОГО HUD",
            "МАТЕРИАЛИЗАЦИЯ КАБИНЫ КОРАБЛЯ"
        };

        private GameObject _voidDome;
        private Mesh _voidMesh;
        private Material _voidMat;
        private Material _particleMat;
        private ParticleSystem _initSparks;
        private ParticleSystem _shardPs;
        private ParticleSystem _dustPs;
        private GameObject _canopyHoloGo;
        private GameObject _seatHoloGo;
        private Coroutine _sequenceRoutine;
        private Camera _maskedCamera;
        private CameraClearFlags _savedClearFlags;
        private Color _savedBgColor;
        private int _savedCullingMask;
        private bool _cameraMasked;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            ApplyVoidCameraMask(false);
            if (Instance == this) Instance = null;
            if (_voidDome != null) Destroy(_voidDome);
            if (_voidMesh != null) Destroy(_voidMesh);
            if (_voidMat != null) Destroy(_voidMat);
            if (_particleMat != null) Destroy(_particleMat);
            if (_initSparks != null) Destroy(_initSparks.gameObject);
            if (_shardPs != null) Destroy(_shardPs.gameObject);
            if (_dustPs != null) Destroy(_dustPs.gameObject);
        }

        private void LateUpdate()
        {
            Transform camTf = GetViewTransform();
            if (_voidDome != null && _voidDome.activeSelf && camTf != null)
            {
                _voidDome.transform.position = camTf.position;
            }

            if (State == IntroState.BlackVoid || State == IntroState.Initializing)
            {
                ApplyVoidCameraMask(true);
                if (_initSparks != null && _initSparks.gameObject.activeSelf && camTf != null)
                {
                    _initSparks.transform.position = camTf.position;
                }
                SetCockpitAndOverlaysVisible(false);
            }
        }

        /// <summary>Переводит сцену в чёрное пространство перед показом стартового меню.</summary>
        public void EnterBlackVoid()
        {
            if (_sequenceRoutine != null)
            {
                StopCoroutine(_sequenceRoutine);
                _sequenceRoutine = null;
            }

            EnsureVisuals();
            State = IntroState.BlackVoid;
            InitProgress01 = 0f;

            if (_initSparks != null) _initSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_shardPs != null) _shardPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_dustPs != null) _dustPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (_voidDome != null)
            {
                _voidDome.layer = IntroUiLayer;
                Transform camTf = GetViewTransform();
                if (camTf != null) _voidDome.transform.position = camTf.position;
                SetVoidColor(new Color(0f, 0f, 0f, 1f));
                _voidDome.SetActive(true);
            }

            ApplyVoidCameraMask(true);
            SetCockpitAndOverlaysVisible(false);
        }

        /// <summary>Запускает последовательность инициализации, затем взрыв белых частиц и показ кабины.</summary>
        public void BeginInitialization(
            string modeTitle,
            Action onRevealAndStart,
            Action<float, string, int> onProgress)
        {
            if (State == IntroState.Initializing || State == IntroState.Shattering) return;

            EnsureVisuals();
            if (_sequenceRoutine != null) StopCoroutine(_sequenceRoutine);
            _sequenceRoutine = StartCoroutine(RunIntroSequence(modeTitle, onRevealAndStart, onProgress));
        }

        private IEnumerator RunIntroSequence(
            string modeTitle,
            Action onRevealAndStart,
            Action<float, string, int> onProgress)
        {
            State = IntroState.Initializing;
            InitProgress01 = 0f;

            Transform camTf = GetViewTransform();
            if (_initSparks != null)
            {
                if (camTf != null) _initSparks.transform.position = camTf.position;
                var em = _initSparks.emission;
                em.rateOverTime = 18f;
                _initSparks.Play();
            }

            float duration = Mathf.Max(0.4f, initDuration);
            float elapsed = 0f;
            int lastStage = -1;

            while (elapsed < duration)
            {
                float p = Mathf.Clamp01(elapsed / duration);
                InitProgress01 = p;
                int stageIdx = Mathf.Clamp(Mathf.FloorToInt(p * StageLabels.Length), 0, StageLabels.Length - 1);
                if (stageIdx != lastStage)
                {
                    lastStage = stageIdx;
                    if (EngineAudio.Instance != null) EngineAudio.Instance.PlayDataTick(p);
                }

                if (_initSparks != null)
                {
                    var em = _initSparks.emission;
                    em.rateOverTime = Mathf.Lerp(18f, 65f, p);
                }

                onProgress?.Invoke(p, StageLabels[stageIdx], stageIdx);
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            InitProgress01 = 1f;
            onProgress?.Invoke(1f, StageLabels[StageLabels.Length - 1], StageLabels.Length - 1);
            yield return null;

            if (_initSparks != null)
                _initSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            State = IntroState.Shattering;
            if (_voidDome != null)
            {
                _voidDome.layer = 0;
                SetVoidColor(new Color(0f, 0f, 0f, 1f));
                _voidDome.SetActive(true);
            }
            if (_voidMat != null) _voidMat.renderQueue = 3990;
            ApplyVoidCameraMask(false);
            SetCockpitAndOverlaysVisible(true);
            onRevealAndStart?.Invoke();

            if (EngineAudio.Instance != null)
                EngineAudio.Instance.PlayRing();
            HapticFeedbackManager.PlayRingPass(0.75f);
            if (PlatformMotionCue.Instance != null)
                PlatformMotionCue.Instance.AddImpulse(2.0f, 0f);

            camTf = GetViewTransform();
            Vector3 burstPos = camTf != null ? camTf.position : transform.position;
            if (_shardPs != null)
            {
                _shardPs.transform.position = burstPos;
                _shardPs.Play();
            }
            if (_dustPs != null)
            {
                _dustPs.transform.position = burstPos;
                _dustPs.Play();
            }

            float fadeDur = Mathf.Max(0.2f, shatterFadeDuration);
            float fadeElapsed = 0f;
            while (fadeElapsed < fadeDur)
            {
                float u = Mathf.Clamp01(fadeElapsed / fadeDur);
                Color col;
                if (u < 0.2f)
                {
                    float flashT = u / 0.2f;
                    col = Color.Lerp(new Color(0f, 0f, 0f, 1f), new Color(0.95f, 0.98f, 1f, 0.72f), flashT);
                }
                else
                {
                    float outT = (u - 0.2f) / 0.8f;
                    float alpha = 0.72f * (1f - outT * outT);
                    col = new Color(1f, 1f, 1f, alpha);
                }
                SetVoidColor(col);
                yield return null;
                fadeElapsed += Time.unscaledDeltaTime;
            }

            SetVoidColor(new Color(1f, 1f, 1f, 0f));
            if (_voidDome != null) _voidDome.SetActive(false);

            float settleDur = Mathf.Max(0.2f, shatterSettleDuration);
            float settleElapsed = 0f;
            while (settleElapsed < settleDur)
            {
                yield return null;
                settleElapsed += Time.unscaledDeltaTime;
            }

            if (_shardPs != null) _shardPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_dustPs != null) _dustPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            State = IntroState.Completed;
            _sequenceRoutine = null;
        }

        private void SetCockpitAndOverlaysVisible(bool visible)
        {
            var mission = ReactorDeliveryMission.Instance ?? FindAnyObjectByType<ReactorDeliveryMission>();
            if (mission != null)
            {
                mission.SetCockpitVisible(visible);
            }

            var ship = GetComponent<ShipFlightController>() ?? FindAnyObjectByType<ShipFlightController>();
            if (ship != null)
            {
                var cockpitRoot = CockpitControlsAnimator.FindDeep(ship.transform, "Cockpit_Root");
                if (cockpitRoot != null && cockpitRoot.gameObject.activeSelf != visible)
                    cockpitRoot.gameObject.SetActive(visible);

                foreach (var c in ship.GetComponentsInChildren<Canvas>(true))
                {
                    if (c.name.StartsWith("HUD_SCR_") && c.gameObject.activeSelf != visible)
                        c.gameObject.SetActive(visible);
                }

                var lighting = ship.GetComponent<CockpitLighting>();
                if (lighting != null && lighting.enabled != visible)
                {
                    lighting.enabled = visible;
                    foreach (var l in ship.GetComponentsInChildren<Light>(true))
                    {
                        if (l.name.StartsWith("Lamp ") || l.name.Contains("Console") || l.name.Contains("Footwell") || l.name.Contains("Beacon"))
                            l.enabled = visible;
                    }
                }

                if (_seatHoloGo == null)
                {
                    var seatTf = CockpitControlsAnimator.FindDeep(ship.transform, "PilotSeat_Holo");
                    if (seatTf != null) _seatHoloGo = seatTf.gameObject;
                }
                if (_seatHoloGo != null && _seatHoloGo.activeSelf != visible)
                    _seatHoloGo.SetActive(visible);
            }

            if (_canopyHoloGo == null)
                _canopyHoloGo = GameObject.Find("HUD_CanopyHolo");
            if (_canopyHoloGo != null && _canopyHoloGo.activeSelf != visible)
                _canopyHoloGo.SetActive(visible);
        }

        private void EnsureVisuals()
        {
            if (_voidDome == null)
            {
                _voidMesh = BuildInvertedSphereMesh(24, 16, 2.5f);
                var baseMat = Resources.Load<Material>("SpaceVR/Materials/MAT_IntroVoid")
                              ?? Resources.Load<Material>("SpaceVR/Materials/MAT_VR_LightFlood");
                if (baseMat != null)
                {
                    _voidMat = new Material(baseMat) { name = "MAT_IntroVoid_Runtime" };
                }
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                    _voidMat = new Material(sh) { name = "MAT_IntroVoid_Runtime" };
                    _voidMat.SetFloat("_Surface", 1f);
                    _voidMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _voidMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _voidMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    _voidMat.SetInt("_ZWrite", 0);
                }
                _voidMat.SetInt("_ZTest", (int)CompareFunction.Always);
                _voidMat.renderQueue = 3990;
                SetVoidColor(new Color(0f, 0f, 0f, 1f));

                _voidDome = new GameObject("IntroVoid_Dome");
                _voidDome.layer = IntroUiLayer;
                _voidDome.AddComponent<MeshFilter>().sharedMesh = _voidMesh;
                var mr = _voidDome.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _voidMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _voidDome.SetActive(false);
            }

            if (_particleMat == null)
            {
                var basePartMat = Resources.Load<Material>("SpaceVR/Materials/MAT_CockpitGlow");
                if (basePartMat != null)
                {
                    _particleMat = new Material(basePartMat) { name = "MAT_IntroParticle_Runtime" };
                }
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                    _particleMat = new Material(sh) { name = "MAT_IntroParticle_Fallback" };
                }
                _particleMat.renderQueue = 4000;
            }

            if (_initSparks == null)
                _initSparks = CreateInitSparks();

            if (_shardPs == null)
                _shardPs = CreateShatterShards();

            if (_dustPs == null)
                _dustPs = CreateShatterDust();
        }

        public static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;
            var t = root.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
        }

        private void ApplyVoidCameraMask(bool enable)
        {
            if (enable)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    if (!_cameraMasked || _maskedCamera != cam)
                    {
                        if (_cameraMasked && _maskedCamera != null)
                        {
                            _maskedCamera.clearFlags = _savedClearFlags;
                            _maskedCamera.backgroundColor = _savedBgColor;
                            _maskedCamera.cullingMask = _savedCullingMask;
                        }
                        _maskedCamera = cam;
                        _savedClearFlags = cam.clearFlags;
                        _savedBgColor = cam.backgroundColor;
                        _savedCullingMask = cam.cullingMask;
                        _cameraMasked = true;
                    }
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = Color.black;
                    cam.cullingMask = 1 << IntroUiLayer;
                }

                var menuCanvas = GameObject.Find("SpaceVR_Menu_Canvas");
                if (menuCanvas != null && menuCanvas.layer != IntroUiLayer)
                    SetLayerRecursively(menuCanvas, IntroUiLayer);
            }
            else if (_cameraMasked)
            {
                if (_maskedCamera != null)
                {
                    _maskedCamera.clearFlags = _savedClearFlags;
                    _maskedCamera.backgroundColor = _savedBgColor;
                    _maskedCamera.cullingMask = _savedCullingMask;
                }
                _cameraMasked = false;
                _maskedCamera = null;
            }
        }

        private ParticleSystem CreateInitSparks()
        {
            var go = new GameObject("IntroInit_Sparks");
            go.layer = IntroUiLayer;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            main.maxParticles = 120;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 18f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.35f;
            shape.radiusThickness = 0.25f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.sortingOrder = 5;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private ParticleSystem CreateShatterShards()
        {
            var go = new GameObject("IntroShatter_Shards");
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.6f;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 7.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.062f);
            main.startColor = Color.white;
            main.maxParticles = 500;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 420) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.15f;
            shape.radiusThickness = 0.30f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.8f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.4f;
            psr.velocityScale = 0.06f;
            psr.sharedMaterial = _particleMat;
            psr.sortingOrder = 10;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private ParticleSystem CreateShatterDust()
        {
            var go = new GameObject("IntroShatter_Dust");
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.8f;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.022f);
            main.startColor = Color.white;
            main.maxParticles = 320;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 260) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.85f;
            shape.radiusThickness = 0.65f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = _particleMat;
            psr.sortingOrder = 10;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private void SetVoidColor(Color col)
        {
            if (_voidMat == null) return;
            _voidMat.color = col;
            if (_voidMat.HasProperty("_BaseColor")) _voidMat.SetColor("_BaseColor", col);
        }

        private Transform GetViewTransform()
        {
            var cam = Camera.main;
            if (cam != null) return cam.transform;
            var ship = GetComponent<ShipFlightController>() ?? FindAnyObjectByType<ShipFlightController>();
            if (ship != null && ship.eyePoint != null) return ship.eyePoint;
            return ship != null ? ship.transform : transform;
        }

        private static Mesh BuildInvertedSphereMesh(int lonSegments, int latSegments, float radius)
        {
            var mesh = new Mesh { name = "IntroVoid_InvertedSphere" };
            int vertCount = (lonSegments + 1) * (latSegments + 1);
            var vertices = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];

            int idx = 0;
            for (int lat = 0; lat <= latSegments; lat++)
            {
                float v = (float)lat / latSegments;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegments; lon++)
                {
                    float u = (float)lon / lonSegments;
                    float theta = u * Mathf.PI * 2f;
                    var dir = new Vector3(
                        sinPhi * Mathf.Cos(theta),
                        cosPhi,
                        sinPhi * Mathf.Sin(theta));
                    vertices[idx] = dir * radius;
                    normals[idx] = -dir;
                    uvs[idx] = new Vector2(u, v);
                    idx++;
                }
            }

            var triangles = new int[lonSegments * latSegments * 6];
            int t = 0;
            int stride = lonSegments + 1;
            for (int lat = 0; lat < latSegments; lat++)
            {
                for (int lon = 0; lon < lonSegments; lon++)
                {
                    int a = lat * stride + lon;
                    int b = a + stride;
                    // Инвертированный порядок обхода: видима внутренняя поверхность сферы.
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;

                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                    triangles[t++] = a + 1;
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
