using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>
    /// Миссия: Доставка нестабильного реактора на космическую станцию (в стиле No Man's Sky).
    /// • На борту корабля — нестабильный термоядерный реактор (шкала стабильности и температуры).
    /// • Форсаж и столкновения ускоряют дестабилизацию.
    /// • По мере падения стабильности активируются поломки корабля (ShipMalfunctions).
    /// • Доступна аварийная продувка хладагента (C, P на MOZA или кнопка 2 на Thrustmaster).
    /// • Станция величественно возвышается в космосе с мощным световым маяком, солнечными крыльями и 3D-маркером.
    /// • При подлете срабатывает захватный луч станции, бережно сажает корабль в ангаре и открывает экран debriefing.
    /// </summary>
    public class ReactorDeliveryMission : MonoBehaviour
    {
        public static ReactorDeliveryMission Instance { get; private set; }

        public ShipFlightController ship;

        [Header("Параметры станции")]
        [Tooltip("Дистанция до станции от точки старта, м")]
        public float stationDistance = 4000f;
        [Tooltip("Длина ангарного тоннеля станции, м")]
        public float hangarLength = 160f;
        [Tooltip("Ширина ангара, м")]
        public float hangarWidth = 60f;
        [Tooltip("Высота ангара, м")]
        public float hangarHeight = 32f;
        [Tooltip("Обновлений текстовой подписи маркера станции в секунду")]
        public float waypointTextUpdateRate = 10f;

        [Header("Нестабильный реактор")]
        [Tooltip("Базовая скорость падения стабильности в секунду, %")]
        public float baseDecayRate = 0.65f;
        [Tooltip("Множитель нагрева при форсаже (Boost)")]
        public float boostDecayMultiplier = 2.5f;
        [Tooltip("Урон стабильности при столкновении с астероидом, %")]
        public float collisionStabilityPenalty = 12f;
        [Tooltip("Охлаждение за одну продувку хладагента, %")]
        public float purgeRestoreAmount = 18f;
        [Tooltip("Кулдаун продувки хладагента, с")]
        public float purgeCooldown = 15f;

        [Header("Стыковка")]
        [Tooltip("Дистанция появления помощника захода, м")] public float approachDistance = 650f;
        [Tooltip("Максимальная скорость корабля для автозахвата, м/с")] public float maxDockingSpeed = 90f;
        [Tooltip("Максимальная ошибка курса для автозахвата, град")] public float maxDockingAngle = 65f;
        [Tooltip("Радиус зоны захвата у портала, м")] public float captureRadius = 32f;
        [Tooltip("Глубина зоны захвата до и после плоскости портала, м")] public float captureDepth = 65f;

        // Состояние реактора
        public float ReactorStability { get; private set; } = 100f; // 0..100%
        public float CoreTemperature { get; private set; } = 150f;   // °C
        public float PurgeCooldownLeft { get; private set; } = 0f;
        public bool PurgeReady => PurgeCooldownLeft <= 0f;

        // Состояние миссии
        public enum MissionState { InFlight, Approach, DockingSequence, Docked, Failed }
        public MissionState State { get; private set; } = MissionState.InFlight;

        public float DistanceToStation => ship != null && _hangarEntrance != null
            ? Vector3.Distance(ship.transform.position, _hangarEntrance.position) : stationDistance;

        public float DockingClosingSpeed { get; private set; }
        public float DockingLateralOffset { get; private set; }
        public float DockingAngleError { get; private set; }
        public bool DockingSpeedOk => ship != null && ship.Speed <= maxDockingSpeed;
        public bool DockingCourseOk => DockingAngleError <= maxDockingAngle;
        public bool DockingOffsetOk => DockingLateralOffset <= captureRadius;
        public bool DockingCaptureAllowed => DockingSpeedOk && DockingCourseOk && DockingOffsetOk;
        public string ApproachHint => !DockingSpeedOk ? "СНИЗЬТЕ СКОРОСТЬ ДО 90 М/С"
            : !DockingCourseOk ? "НАПРАВЬТЕ КОРАБЛЬ К ПОРТАЛУ"
            : !DockingOffsetOk ? "ВОЙДИТЕ В ГОЛУБОЙ КОРИДОР"
            : "АВТОЗАХВАТ ГОТОВ";

        public Transform HangarEntrance => _hangarEntrance;
        public float ElapsedTime => _missionTimer;
        public string MissionStatusText { get; private set; } = "ДОСТАВКА РЕАКТОРА";

        // Объекты станции
        private GameObject _stationRoot;
        private Transform _hangarEntrance;
        private Transform _landingPad;
        private Transform _rotatingRing;
        private LineRenderer _tractorBeamLine;
        private LineRenderer _tractorBeamCore;
        private ParticleSystem _tractorParticles;
        private float _hangarDepth = 130f;
        private float _hangarInteriorWidth = 48f;
        private readonly List<Renderer> _guidanceRenderers = new List<Renderer>();
        private readonly List<Light> _strobeLights = new List<Light>();
        private readonly List<Collider> _stationColliders = new List<Collider>();

        // Голографический 3D-маркер станции в пространстве
        private GameObject _waypointGo;
        private Text _waypointText;
        private float _nextWaypointTextUpdate;
        private int _lastWaypointDistance = -1;

        // Ссылки на системы корабля
        private ShipDamage _damage;
        private ShipMalfunctions _malfunctions;
        private ThrustMasterInput _thrustmaster;
        private MozaShipInput _moza;
        private Rigidbody _shipRb;

        private float _missionTimer;
        private float _lastFaultTime;
        private bool _reactorOverheatNotified;
        private bool _dockingComplete;
        private bool _missionEnded;
        private float _dockProgress;
        private float _dockDuration = 7f;
        private Vector3 _dockStartLocal;
        private Vector3 _dockCenterLocal;
        private Vector3 _dockAbovePadLocal;
        private Vector3 _dockLandingLocal;
        private Quaternion _dockStartRot;
        private Quaternion _dockTargetRot;
        private Quaternion _dockFinalRot;
        private bool _shipRbWasKinematic;
        private RigidbodyInterpolation _shipRbInterpolation;
        public bool DockingTouchdown { get; private set; }
        public float DockingTurnProgress { get; private set; }
        private float _maxRecordedSpeed;
        private bool _cockpitHidden;
        private bool _isResetting;
        private Light _greenFlashLight;
        private GameObject _vrFadeQuad;
        private Material _vrFadeMat;

        // Материалы URP
        private Material _matHull, _matArmor, _matWhite, _matAccent, _matGreen, _matWarning, _matHazard, _matSolar, _matBeam;

        private void Awake()
        {
            Instance = this;
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            LoadMaterials();
        }

        private void OnDestroy()
        {
            RestoreShipPhysics();
            if (_damage != null) _damage.OnDestroyed -= OnShipDestroyed;
            if (ship != null) ship.Collided -= OnShipCollided;
            if (Instance == this) Instance = null;
            if (_vrFadeQuad != null) Destroy(_vrFadeQuad);
        }

        private void Start()
        {
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship == null) return;

            _shipRb = ship.GetComponent<Rigidbody>();
            if (_shipRb != null)
            {
                _shipRbWasKinematic = _shipRb.isKinematic;
                _shipRbInterpolation = _shipRb.interpolation;
            }
            _damage = ship.GetComponent<ShipDamage>();
            _malfunctions = ship.GetComponent<ShipMalfunctions>();
            _thrustmaster = FindAnyObjectByType<ThrustMasterInput>();
            _moza = FindAnyObjectByType<MozaShipInput>();

            SetupVRFade();

            // Автоматическое добавление меню и экрана концовки, если отсутствует в сцене
            if (GameMenuManager.Instance == null)
            {
                var mgr = ship.GetComponent<GameMenuManager>() ?? ship.gameObject.AddComponent<GameMenuManager>();
                mgr.ship = ship;
            }

            if (_damage != null)
            {
                _damage.autoRespawn = false;
                _damage.OnDestroyed += OnShipDestroyed;
            }

            ship.Collided += OnShipCollided;

            BuildSpaceStation();
            ResetMission();
        }

        private void LoadMaterials()
        {
            _matHull = Resources.Load<Material>("SpaceVR/Materials/MAT_Hull") ?? MakeLitMat("Station_Hull", new Color(0.06f, 0.08f, 0.11f), 0.85f, 0.7f);
            _matArmor = Resources.Load<Material>("SpaceVR/Materials/MAT_Armor") ?? MakeLitMat("Station_Armor", new Color(0.42f, 0.46f, 0.52f), 0.6f, 0.65f);
            _matWhite = Resources.Load<Material>("SpaceVR/Materials/MAT_White") ?? MakeLitMat("Station_White", new Color(0.88f, 0.90f, 0.94f), 0.75f, 0.85f);
            _matAccent = Resources.Load<Material>("SpaceVR/Materials/EMIT_Accent") ?? MakeEmitMat("Station_Accent", new Color(0.1f, 0.85f, 1f), 5.0f);
            _matGreen = Resources.Load<Material>("SpaceVR/Materials/EMIT_Green") ?? MakeEmitMat("Station_Green", new Color(0.15f, 1f, 0.35f), 4.0f);
            _matWarning = Resources.Load<Material>("SpaceVR/Materials/EMIT_Warning") ?? MakeEmitMat("Station_Warning", new Color(1f, 0.45f, 0.05f), 4.0f);
            _matHazard = Resources.Load<Material>("SpaceVR/Materials/MAT_Hazard") ?? MakeLitMat("Station_Hazard", new Color(0.85f, 0.75f, 0.1f), 0.1f, 0.5f);
            _matSolar = MakeEmitMat("Station_Solar", new Color(0.08f, 0.45f, 0.95f), 2.2f);
            _matBeam = MakeBeamMat();
        }

        private Material MakeBeamMat()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "Station_TractorBeam" };
            var color = new Color(0.12f, 0.85f, 1f, 0.7f);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private Material MakeLitMat(string name, Color baseCol, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.color = baseCol;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private Material MakeEmitMat(string name, Color emitCol, float intensity)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.color = emitCol * 0.25f;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emitCol * intensity);
            return mat;
        }

        public void ResetMission()
        {
            if (_isResetting) return;
            _isResetting = true;
            try
            {
                _cockpitHidden = false;
                RestoreShipPhysics();
                SetVRFadeAlpha(0f);
                SetTractorBeamActive(false);
                if (_greenFlashLight != null) _greenFlashLight.enabled = false;
                SetCockpitVisible(true);

                ReactorStability = 100f;
                CoreTemperature = 150f;
                _reactorOverheatNotified = false;
                PurgeCooldownLeft = 0f;
                State = MissionState.InFlight;
                _missionTimer = 0f;
                _dockingComplete = false;
                _missionEnded = false;
                _dockProgress = 0f;
                DockingTouchdown = false;
                DockingTurnProgress = 0f;
                _maxRecordedSpeed = 0f;
                _nextWaypointTextUpdate = 0f;
                _lastWaypointDistance = -1;
                if (_waypointGo != null) _waypointGo.SetActive(true);
                foreach (var c in _stationColliders) if (c != null) c.enabled = true;
                MissionStatusText = "ДОСТАВКА РЕАКТОРА НА СТАНЦИЮ";

                if (ship != null)
                {
                    var dmg = ship.GetComponent<ShipDamage>();
                    if (dmg != null)
                    {
                        dmg.autoRespawn = false;
                        dmg.Respawn();
                    }
                    else ship.ResetToSpawn();
                    ship.enabled = true;
                }

                foreach (var r in _guidanceRenderers)
                {
                    if (r != null) r.sharedMaterial = _matAccent;
                }
            }
            finally
            {
                _isResetting = false;
            }
        }

        /// <summary>Включение / скрытие кабины пилота при завершении миссии.</summary>
        public void SetCockpitVisible(bool visible)
        {
            if (ship == null) return;

            // 1. Корень геометрии кабины Cockpit_Root
            var cockpitRoot = CockpitControlsAnimator.FindDeep(ship.transform, "Cockpit_Root");
            if (cockpitRoot != null)
            {
                cockpitRoot.gameObject.SetActive(visible);
            }

            // 2. Экраны приборов кабины
            var canvases = ship.GetComponentsInChildren<Canvas>(true);
            foreach (var c in canvases)
            {
                if (c.name.StartsWith("HUD_SCR_"))
                {
                    c.gameObject.SetActive(visible);
                }
            }

            // 3. Подсветка кабины
            var lighting = ship.GetComponent<CockpitLighting>();
            if (lighting != null)
            {
                lighting.enabled = visible;
                var lights = ship.GetComponentsInChildren<Light>(true);
                foreach (var l in lights)
                {
                    if (l.name.StartsWith("Lamp ") || l.name.Contains("Console") || l.name.Contains("Footwell") || l.name.Contains("Beacon"))
                    {
                        l.enabled = visible;
                    }
                }
            }
        }

        private void OnShipCollided(float dv, Vector3 dir)
        {
            if (State == MissionState.Docked || State == MissionState.DockingSequence || State == MissionState.Failed) return;
            HapticFeedbackManager.PlayCollision(dir);
            float penalty = collisionStabilityPenalty * Mathf.Clamp01(dv / 8f);
            ReactorStability = Mathf.Max(0f, ReactorStability - penalty);
            CoreTemperature += penalty * 25f;

            if (_malfunctions != null && Random.value < 0.6f)
            {
                _malfunctions.Trigger((ShipMalfunctions.Fault)Random.Range(1, 7));
            }
        }

        private void Update()
        {
            if (ship == null || Time.timeScale <= 0f) return;

            if (ship.Speed > _maxRecordedSpeed) _maxRecordedSpeed = ship.Speed;

            // Кольцо вращается в собственной плоскости вокруг оси туннеля, без кувыркания.
            // Ось задаётся станцией, а не импортированным transform, у которого своя FBX-ориентация.
            if (_rotatingRing != null && _hangarEntrance != null)
            {
                _rotatingRing.RotateAround(_hangarEntrance.position, _hangarEntrance.forward, 3.5f * Time.deltaTime);
            }

            // Мерцание проблесковых строб-огней на антеннах станции
            float strobe = Mathf.Repeat(Time.time * 2f, 1f) < 0.15f ? 4.5f : 0.2f;
            foreach (var l in _strobeLights) if (l != null) l.intensity = strobe;

            // Обновление 3D-маркера станции
            UpdateWaypointMarker();

            if (State == MissionState.Docked || State == MissionState.Failed) return;

            _missionTimer += Time.deltaTime;
            if (PurgeCooldownLeft > 0f) PurgeCooldownLeft -= Time.deltaTime;

            // Продувка хладагента (C, P на MOZA или кнопка 2 Thrustmaster)
            bool purgeInput = (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame) ||
                              (_thrustmaster != null && _thrustmaster.CoolantPurgePressed) ||
                              (_moza != null && _moza.WasPressed("BTN_Purge"));

            if (purgeInput && PurgeReady)
            {
                PurgeCoolant();
            }

            if (State == MissionState.DockingSequence)
            {
                ExecuteDockingSequence();
                return;
            }

            // Динамика реактора
            UpdateReactor();
            if (State == MissionState.Failed) return;

            // Проверка сближения
            UpdateDockingGuidance();
            float dist = DistanceToStation;
            if (dist < approachDistance && State == MissionState.InFlight)
            {
                State = MissionState.Approach;
                MissionStatusText = "ЗАХОД В АНГАР СТАНЦИИ";
            }

            // Проверка входа в створ ворот ангара
            CheckHangarEntry();
        }

        private void UpdateWaypointMarker()
        {
            if (_waypointGo == null || ship == null) return;

            int distanceMeters = Mathf.RoundToInt(DistanceToStation);
            if (distanceMeters != _lastWaypointDistance && Time.unscaledTime >= _nextWaypointTextUpdate)
            {
                _nextWaypointTextUpdate = Time.unscaledTime + 1f / Mathf.Max(1f, waypointTextUpdateRate);
                _lastWaypointDistance = distanceMeters;
                _waypointText.text = $"<size=28><color=#26D6FF>⬡ КОСМИЧЕСКАЯ АНОМАЛИЯ</color></size>\n<size=22><b>[ {distanceMeters} М ]</b></size>";
            }

            // Маркер всегда смотрит на корабль
            Vector3 toShip = ship.transform.position - _waypointGo.transform.position;
            if (toShip.sqrMagnitude > 1f)
            {
                _waypointGo.transform.rotation = Quaternion.LookRotation(toShip);
            }
        }

        private void UpdateReactor()
        {
            float mult = ship.Boost ? boostDecayMultiplier : 1f;
            float speedFactor = Mathf.Clamp01(ship.Speed / Mathf.Max(1f, ship.maxSpeed));
            float decay = baseDecayRate * mult * (0.8f + speedFactor * 0.6f);

            ReactorStability = Mathf.Max(0f, ReactorStability - decay * Time.deltaTime);
            CoreTemperature = Mathf.Lerp(CoreTemperature, 150f + (100f - ReactorStability) * 6.5f + (ship.Boost ? 180f : 0f), Time.deltaTime * 0.8f);

            if (CoreTemperature >= 700f && !_reactorOverheatNotified)
            {
                _reactorOverheatNotified = true;
                HapticFeedbackManager.PlayReactorOverheat();
            }
            else if (CoreTemperature < 650f)
            {
                _reactorOverheatNotified = false;
            }

            // Интеграция поломок при критической нестабильности
            if (_malfunctions != null && Time.time - _lastFaultTime > 16f)
            {
                if (ReactorStability < 25f)
                {
                    _malfunctions.Trigger(Random.value < 0.5f ? ShipMalfunctions.Fault.Surge : ShipMalfunctions.Fault.EngineSputter);
                    _lastFaultTime = Time.time;
                }
                else if (ReactorStability < 50f)
                {
                    _malfunctions.Trigger(Random.value < 0.5f ? ShipMalfunctions.Fault.StuckThruster : ShipMalfunctions.Fault.YawPull);
                    _lastFaultTime = Time.time;
                }
                else if (ReactorStability < 75f && Random.value < 0.4f)
                {
                    _malfunctions.Trigger(ShipMalfunctions.Fault.PowerFlicker);
                    _lastFaultTime = Time.time;
                }
            }

            // Взрыв реактора при 0%
            if (ReactorStability <= 0f)
                CompleteMission(false, "КРИТИЧЕСКИЙ СРЫВ РЕАКТОРА");
        }

        public void PurgeCoolant()
        {
            PurgeCooldownLeft = purgeCooldown;
            ReactorStability = Mathf.Min(100f, ReactorStability + purgeRestoreAmount);
            CoreTemperature = Mathf.Max(120f, CoreTemperature - 220f);
            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayCoolantPurge();
            if (CockpitEffects.Instance != null) CockpitEffects.Instance.PlayCoolantMist();
            HapticFeedbackManager.PlayCoolantPurge();
            if (_malfunctions != null && _malfunctions.Active != ShipMalfunctions.Fault.None)
            {
                _malfunctions.StartReboot();
            }
        }

        private void UpdateDockingGuidance()
        {
            if (_hangarEntrance == null || ship == null) return;

            Vector3 localPos = _hangarEntrance.InverseTransformPoint(ship.transform.position);
            DockingLateralOffset = new Vector2(localPos.x, localPos.y).magnitude;
            float facing = Vector3.Dot(ship.ForwardWorld, _hangarEntrance.forward);
            DockingAngleError = Mathf.Acos(Mathf.Clamp(facing, -1f, 1f)) * Mathf.Rad2Deg;

            Vector3 velocity = _shipRb != null ? _shipRb.linearVelocity : ship.ForwardWorld * ship.Speed;
            DockingClosingSpeed = Vector3.Dot(velocity, _hangarEntrance.forward);
        }

        private void CheckHangarEntry()
        {
            if (_hangarEntrance == null || ship == null) return;

            Vector3 localPos = _hangarEntrance.InverseTransformPoint(ship.transform.position);
            bool inCaptureCorridor = localPos.z >= -captureDepth && localPos.z <= captureDepth * 0.65f;

            // Как в No Man's Sky: достаточно влететь в обозначенный коридор на безопасной скорости.
            // Нулевая скорость сближения и небольшая ошибка курса больше не блокируют помощь станции.
            if (inCaptureCorridor && DockingCaptureAllowed)
                StartDockingSequence();
        }

        private void StartDockingSequence()
        {
            if (_missionEnded || State == MissionState.DockingSequence || State == MissionState.Docked) return;

            State = MissionState.DockingSequence;
            _dockProgress = 0f;
            DockingTouchdown = false;
            DockingTurnProgress = 0f;
            _cockpitHidden = false;
            MissionStatusText = "АВТОЗАХВАТ: ВЫРАВНИВАНИЕ И ПОСАДКА";
            SetTractorBeamActive(true);
            HapticFeedbackManager.PlayTractorBeamDocking();
            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayTractorHum();
            if (PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.AddImpulse(-2.5f, 0f);
            foreach (var c in _stationColliders) if (c != null) c.enabled = false;

            ship.enabled = false;
            _dockStartLocal = _hangarEntrance.InverseTransformPoint(ship.transform.position);
            _dockStartRot = ship.transform.rotation;

            Quaternion shipBasis = Quaternion.LookRotation(ship.ForwardWorld, ship.UpWorld);
            Quaternion dockBasis = Quaternion.LookRotation(_hangarEntrance.forward, _hangarEntrance.up);
            _dockTargetRot = dockBasis * Quaternion.Inverse(shipBasis) * ship.transform.rotation;
            _dockFinalRot = Quaternion.AngleAxis(180f, _hangarEntrance.up) * _dockTargetRot;

            float centerDepth = Mathf.Clamp(_dockStartLocal.z + 34f, 26f, 44f);
            _dockCenterLocal = new Vector3(0f, 0f, centerDepth);
            _dockLandingLocal = _landingPad != null
                ? _hangarEntrance.InverseTransformPoint(_landingPad.position) + Vector3.up * 1.4f
                : new Vector3(0f, -hangarHeight * 0.5f + 2.5f, 110f);
            _dockAbovePadLocal = _dockLandingLocal + Vector3.up * 5.5f;

            if (_shipRb != null)
            {
                _shipRb.linearVelocity = Vector3.zero;
                _shipRb.angularVelocity = Vector3.zero;
                _shipRb.isKinematic = true;
                _shipRb.interpolation = RigidbodyInterpolation.None;
            }

            float travelDist = Vector3.Distance(_dockStartLocal, _dockCenterLocal)
                + Vector3.Distance(_dockCenterLocal, _dockAbovePadLocal)
                + 5.5f;
            _dockDuration = Mathf.Clamp(travelDist / 25f, 6.5f, 9f);

            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayRing();
            foreach (var r in _guidanceRenderers)
            {
                if (r != null) r.sharedMaterial = _matGreen;
            }
        }

        private void ExecuteDockingSequence()
        {
            if (!DockingTouchdown)
            {
                _dockProgress += Time.deltaTime / Mathf.Max(0.1f, _dockDuration);
                float t = Mathf.Clamp01(_dockProgress);
                Vector3 localPos;

                if (t < 0.35f)
                {
                    float alignT = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                    localPos = Vector3.Lerp(_dockStartLocal, _dockCenterLocal, alignT);
                }
                else if (t < 0.80f)
                {
                    float approachT = Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.45f);
                    localPos = Vector3.Lerp(_dockCenterLocal, _dockAbovePadLocal, approachT);
                }
                else
                {
                    float descentT = Mathf.SmoothStep(0f, 1f, (t - 0.80f) / 0.20f);
                    localPos = Vector3.Lerp(_dockAbovePadLocal, _dockLandingLocal, descentT);
                }

                float rotationT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.48f));
                Quaternion currentRot = Quaternion.Slerp(_dockStartRot, _dockTargetRot, rotationT);

                if (t >= 1f)
                {
                    DockingTouchdown = true;
                    localPos = _dockLandingLocal;
                    currentRot = _dockTargetRot;
                    MissionStatusText = "КАСАНИЕ ПОДТВЕРЖДЕНО: РАЗВОРОТ К ВЫХОДУ";
                    SetTractorBeamActive(false);
                    if (EngineAudio.Instance != null) EngineAudio.Instance.PlayDockingTouchdown();
                }

                // Траектория всегда локальна: сдвиг FloatingOrigin не изменяет её координаты.
                ApplyDockingPose(_hangarEntrance.TransformPoint(localPos), currentRot);
                if (!DockingTouchdown) UpdateTractorBeam();
            }
            else
            {
                DockingTurnProgress = Mathf.Clamp01(DockingTurnProgress + Time.deltaTime / 2.6f);
                float turnT = Mathf.SmoothStep(0f, 1f, DockingTurnProgress);
                Quaternion currentRot = Quaternion.Slerp(_dockTargetRot, _dockFinalRot, turnT);
                ApplyDockingPose(_hangarEntrance.TransformPoint(_dockLandingLocal), currentRot);

                // Миссия завершается только после полной остановки на круглом стенде и разворота на 180°.
                if (DockingTurnProgress >= 1f && !_dockingComplete)
                {
                    _dockingComplete = true;
                    CompleteMission(true);
                }
            }

            SetVRFadeAlpha(0f);
        }

        private void ApplyDockingPose(Vector3 position, Quaternion rotation)
        {
            if (_shipRb != null)
            {
                _shipRb.position = position;
                _shipRb.rotation = rotation;
            }
            ship.transform.SetPositionAndRotation(position, rotation);
        }

        private void RestoreShipPhysics()
        {
            if (_shipRb == null) return;
            _shipRb.isKinematic = _shipRbWasKinematic;
            _shipRb.interpolation = _shipRbInterpolation;
        }

        private void OnShipDestroyed()
        {
            if (!isActiveAndEnabled || _missionEnded) return;
            CompleteMission(false, "КОРПУС КОРАБЛЯ РАЗРУШЕН");
        }

        private void CompleteMission(bool success, string failureReason = null)
        {
            if (_missionEnded) return;
            _missionEnded = true;
            SetTractorBeamActive(false);

            // Снимаем показания до ремонта или уничтожения, чтобы результат отражал фактический полёт.
            float hull = _damage != null ? _damage.Hull : 100f;
            float stability = ReactorStability;
            State = success ? MissionState.Docked : MissionState.Failed;
            MissionStatusText = success ? "РЕАКТОР ДОСТАВЛЕН! СТЫКОВКА УСПЕШНА" : failureReason;

            if (success)
            {
                if (_damage != null) _damage.Repair(100f);
                if (EngineAudio.Instance != null) EngineAudio.Instance.PlayMissionSuccess();
                SpawnGreenArrivalFlash();
                SetCockpitVisible(false);
            }
            else
            {
                if (_damage != null && !_damage.Destroyed) _damage.Kill();
                SetVRFadeAlpha(0f);
                if (_greenFlashLight != null) _greenFlashLight.enabled = false;
                SetCockpitVisible(true);
            }

            if (ship != null) ship.enabled = false;
            if (_shipRb != null)
            {
                _shipRb.linearVelocity = Vector3.zero;
                _shipRb.angularVelocity = Vector3.zero;
            }
            if (_waypointGo != null) _waypointGo.SetActive(false);

            var menu = GameMenuManager.Instance;
            if (menu == null && ship != null)
            {
                menu = ship.GetComponent<GameMenuManager>() ?? ship.gameObject.AddComponent<GameMenuManager>();
                menu.ship = ship;
            }
            if (menu != null)
                menu.ShowDebriefing(success, _missionTimer, stability, hull, _maxRecordedSpeed, failureReason);
        }

        /// <summary>Остановить реакторную миссию перед запуском другого режима.</summary>
        public void StopMission()
        {
            enabled = false;
            RestoreShipPhysics();
            SetVRFadeAlpha(0f);
            SetTractorBeamActive(false);
            if (_greenFlashLight != null) _greenFlashLight.enabled = false;
            if (_waypointGo != null) _waypointGo.SetActive(false);
            SetCockpitVisible(true);
        }

        private void SetupVRFade()
        {
            if (_vrFadeQuad != null) return;

            var cam = Camera.main;
            if (cam == null) return;

            _vrFadeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _vrFadeQuad.name = "VR_Light_Flood_Overlay";
            var col = _vrFadeQuad.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            _vrFadeQuad.transform.SetParent(cam.transform, false);
            _vrFadeQuad.transform.localPosition = new Vector3(0f, 0f, 1.80f); // 1.80м перед камерой (позади UI канваса на 1.10м!)
            _vrFadeQuad.transform.localRotation = Quaternion.identity;
            _vrFadeQuad.transform.localScale = new Vector3(18f, 18f, 1f); // полностью перекрывает FOV обоих глаз

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _vrFadeMat = new Material(shader) { name = "MAT_VR_LightFlood" };
            _vrFadeMat.SetFloat("_Surface", 1f); // Transparent
            _vrFadeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _vrFadeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _vrFadeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _vrFadeMat.SetInt("_ZWrite", 0);
            _vrFadeMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual); // Нормальный ZTest (LessEqual), чтобы UI Canvas на 1.15м рендерился поверх
            _vrFadeMat.renderQueue = 2999; // До UI очереди (3000+)

            var color = new Color(0.98f, 0.99f, 1f, 0f);
            _vrFadeMat.color = color;
            if (_vrFadeMat.HasProperty("_BaseColor")) _vrFadeMat.SetColor("_BaseColor", color);

            var mr = _vrFadeQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _vrFadeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _vrFadeQuad.SetActive(false);
        }

        private void SetVRFadeAlpha(float alpha)
        {
            if (_vrFadeQuad == null) SetupVRFade();
            if (_vrFadeMat == null || _vrFadeQuad == null) return;

            alpha = Mathf.Clamp01(alpha);
            if (alpha > 0.001f)
            {
                if (!_vrFadeQuad.activeSelf) _vrFadeQuad.SetActive(true);
                Color c = new Color(0.98f, 0.99f, 1f, alpha);
                _vrFadeMat.color = c;
                if (_vrFadeMat.HasProperty("_BaseColor")) _vrFadeMat.SetColor("_BaseColor", c);
            }
            else
            {
                if (_vrFadeQuad.activeSelf) _vrFadeQuad.SetActive(false);
            }
        }

        private void SpawnGreenArrivalFlash()
        {
            if (_greenFlashLight == null && _hangarEntrance != null)
            {
                var flashGo = new GameObject("Arrival_Green_Flash");
                flashGo.transform.SetParent(_hangarEntrance, false);
                flashGo.transform.localPosition = new Vector3(0f, 10f, 15f);
                _greenFlashLight = flashGo.AddComponent<Light>();
                _greenFlashLight.type = LightType.Point;
                _greenFlashLight.color = new Color(0.12f, 1f, 0.35f);
                _greenFlashLight.range = 140f;
            }
            if (_greenFlashLight != null)
            {
                _greenFlashLight.intensity = 12f;
                _greenFlashLight.enabled = true;
            }
        }

        // =========================================================================
        // КОСМИЧЕСКАЯ АНОМАЛИЯ «ОРИОН-7» (NO MAN'S SKY SPACE ANOMALY)
        // =========================================================================

        private void BuildSpaceStation()
        {
            if (_stationRoot != null) Destroy(_stationRoot);

            _stationRoot = new GameObject("Space Station «Орион-7»");
            Vector3 startPos = ship != null ? ship.transform.position : Vector3.zero;
            Vector3 forward = ship != null ? ship.ForwardWorld : Vector3.forward;
            Vector3 stationPos = startPos + forward * stationDistance;
            _stationRoot.transform.SetPositionAndRotation(stationPos, Quaternion.LookRotation(forward, Vector3.up));

            var portalGo = new GameObject("Hangar_Entrance");
            portalGo.transform.SetParent(_stationRoot.transform, false);
            portalGo.transform.localPosition = Vector3.zero;
            portalGo.transform.localRotation = Quaternion.identity;
            _hangarEntrance = portalGo.transform;

            _hangarDepth = 130f;
            _hangarInteriorWidth = 48f;
            _stationColliders.Clear();

            var stationPrefab = Resources.Load<GameObject>("SpaceVR/Models/Helix_Gate_Station");
            if (stationPrefab != null)
            {
                var model = Instantiate(stationPrefab, portalGo.transform, false);
                model.name = "Helix_Gate_Station";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                foreach (var col in model.GetComponentsInChildren<Collider>(true)) StripCollider(col.gameObject);
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    string partName = mf.gameObject.name;
                    bool solid = partName == "Station_Exterior" || partName == "Anomaly_Portal" ||
                                 partName == "Hangar_Interior" || partName == "Hangar_Circular_Landing_Pad";
                    if (solid && mf.sharedMesh != null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                        _stationColliders.Add(mc);
                    }
                }
                _rotatingRing = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Belt");
            }
            else
            {
                Debug.LogError("[SpaceVR] Helix Gate Station не найдена в Resources. Включён процедурный резерв.");
                _hangarDepth = Mathf.Clamp(hangarLength - 30f, 100f, 140f);
                _hangarInteriorWidth = Mathf.Clamp(hangarWidth - 12f, 40f, 52f);
                BuildStationExterior(portalGo.transform);
                BuildStationInterior(_stationRoot.transform, portalGo.transform);
            }

            // У всех мешей исходника origin находится у входа, поэтому стенд задаём отдельной точкой.
            var landingPad = new GameObject("Hangar_Landing_Pad");
            landingPad.transform.SetParent(portalGo.transform, false);
            landingPad.transform.localPosition = new Vector3(0f, -15.075f, 110f);
            _landingPad = landingPad.transform;

            BuildStationLighting(_stationRoot.transform);
            BuildHelixHangarLighting(portalGo.transform);
            BuildApproachGateGuides(portalGo.transform);
            BuildStationParticles(portalGo.transform, _stationRoot.transform);
            BuildTractorBeam(portalGo.transform);
            BuildHolographicWaypoint(_stationRoot.transform);
            ClearAsteroids(stationPos, 350f);
        }

        // Старая FBX-версия оставлена как резерв для сравнения в редакторе.
        private void BuildLegacySpaceStation()
        {
            if (_stationRoot != null) Destroy(_stationRoot);

            _stationRoot = new GameObject("Space Anomaly «Орион-7»");
            Vector3 startPos = ship != null ? ship.transform.position : Vector3.zero;
            Vector3 forward = ship != null ? ship.ForwardWorld : Vector3.forward;

            Vector3 stationPos = startPos + forward * stationDistance;
            _stationRoot.transform.SetPositionAndRotation(stationPos, Quaternion.LookRotation(forward, Vector3.up));

            var portalGo = new GameObject("Hangar_Entrance");
            portalGo.transform.SetParent(_stationRoot.transform, false);
            portalGo.transform.localPosition = Vector3.zero;
            portalGo.transform.localRotation = Quaternion.identity;
            _hangarEntrance = portalGo.transform;

            // 1. Загрузка высокодетализированной 3D-модели Аномалии из Blender в корень станции
            GameObject model = null;
            Renderer interiorRenderer = null;
            _hangarDepth = hangarLength;
            _hangarInteriorWidth = hangarWidth;
            var stationPrefab = Resources.Load<GameObject>("SpaceVR/Station/Station_Orion7");
            if (stationPrefab != null)
            {
                model = Instantiate(stationPrefab, _stationRoot.transform, false);
                model.name = "Station_Orion7_Mesh";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // Настройка коллизий станции: внешняя оболочка осязаема, а портал и внутренняя палуба открыты для влёта
                _stationColliders.Clear();
                foreach (var col in model.GetComponentsInChildren<Collider>(true))
                {
                    StripCollider(col.gameObject);
                }
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    string mn = mf.gameObject.name;
                    // Anomaly_Belt вращается каждый кадр: concave MeshCollider на нём заставляет PhysX
                    // постоянно перестраивать статическую геометрию. Столкновения оставляем только с корпусом.
                    if (mn == "Anomaly_Body" || mn == "Anomaly_Plates" || mn == "Anomaly_Rear")
                    {
                        if (mf.sharedMesh != null)
                        {
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            mc.convex = false;
                            _stationColliders.Add(mc);
                        }
                    }
                }

                // В FBX детали лежат внутри Station_Orion7_Root, поэтому ищем во всей иерархии.
                _rotatingRing = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Belt");
                var interior = CockpitControlsAnimator.FindDeep(model.transform, "Hangar_Interior");
                if (interior != null)
                {
                    interiorRenderer = interior.GetComponent<Renderer>();
                    if (interiorRenderer != null)
                    {
                        Bounds meshBounds = interiorRenderer.localBounds;
                        Bounds stationBounds = new Bounds();
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                            Vector3 local = _stationRoot.transform.InverseTransformPoint(interiorRenderer.transform.TransformPoint(corner));
                            if (i == 0) stationBounds = new Bounds(local, Vector3.zero);
                            else stationBounds.Encapsulate(local);
                        }
                        Vector3 size = stationBounds.size;
                        _hangarDepth = Mathf.Clamp(size.z - 8f, 40f, hangarLength);
                        _hangarInteriorWidth = Mathf.Clamp(size.x, 24f, hangarWidth);
                    }
                }

                SetupAnomalyMaterials(model);

                // Направление входа берём от портала к реальному центру ангара, а не к корню модели.
                var portalMesh = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Portal");
                if (portalMesh != null)
                {
                    var pr = portalMesh.GetComponent<Renderer>();
                    Vector3 portalWorldPos = pr != null ? pr.bounds.center : portalMesh.position;
                    Vector3 interiorCenter = interiorRenderer != null
                        ? interiorRenderer.bounds.center
                        : portalWorldPos - _stationRoot.transform.forward * 50f;
                    Vector3 inward = interiorCenter - portalWorldPos;
                    if (inward.sqrMagnitude > 0.01f)
                        portalGo.transform.SetPositionAndRotation(portalWorldPos, Quaternion.LookRotation(inward, Vector3.up));
                }
            }
            else
            {
                Debug.LogError("[SpaceVR] Не найдена модель Resources/SpaceVR/Station/Station_Orion7");
            }

            // Отдельная точка посадки: корень Hangar_Interior стоит у входа и для неё не подходит.
            var landingPad = new GameObject("Hangar_Landing_Pad");
            landingPad.transform.SetParent(portalGo.transform, false);
            landingPad.transform.localPosition = new Vector3(0f, -hangarHeight * 0.5f + 1.1f, Mathf.Max(30f, _hangarDepth - 20f));
            _landingPad = landingPad.transform;

            // Закрываем внутреннюю полость станции тёмной ангарной сферой (чтобы не просвечивала на звёзды)
            BuildStationInterior(_stationRoot.transform, portalGo.transform);

            // Добавляем умеренное локальное освещение станции
            BuildStationLighting(_stationRoot.transform);

            // Мягкое освещение внутреннего ангара
            var hangarLightGo = new GameObject("Hangar_Interior_Light");
            hangarLightGo.transform.SetParent(portalGo.transform, false);
            hangarLightGo.transform.localPosition = new Vector3(0f, 4f, 45f);
            var hl = hangarLightGo.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(0.22f, 0.78f, 0.95f);
            hl.range = 140f;
            hl.intensity = 2.2f;

            // Лёгкие навигационные кольца перед самим порталом
            BuildApproachGateGuides(portalGo.transform);

            // Поток частиц втягивающего луча (начинается прямо от кольца портала) и факелы двигателей
            BuildStationParticles(portalGo.transform, _stationRoot.transform);
            BuildTractorBeam(portalGo.transform);

            // Голографический 3D-маркер над Аномалией
            BuildHolographicWaypoint(_stationRoot.transform);

            // Очищаем астероиды в радиусе сферы Аномалии (350 м)
            ClearAsteroids(stationPos, 350f);
        }

        private void BuildStationExterior(Transform entrance)
        {
            var exterior = new GameObject("Station_Exterior");
            exterior.transform.SetParent(entrance, false);

            // Три контура придают порталу глубину, центр остаётся полностью открытым для корабля.
            BuildOctagonalFrame(exterior.transform, "Portal_Armor", 1f, 27f, 4.2f, 7f, _matArmor, false);
            BuildOctagonalFrame(exterior.transform, "Portal_Light", -2.7f, 25.6f, 0.65f, 0.7f, _matAccent, true);
            BuildOctagonalFrame(exterior.transform, "Portal_Outer_Frame", 10f, 36f, 3.2f, 12f, _matHull, false);

            for (int side = -1; side <= 1; side += 2)
            {
                // Боковые жилые и технические секции.
                MakeHangarPart(exterior.transform, "Station_Side_Arm", new Vector3(side * 48f, 0f, 76f), new Vector3(18f, 28f, 126f), _matHull);
                MakeHangarPart(exterior.transform, "Station_Armor_Spine", new Vector3(side * 58f, 0f, 72f), new Vector3(4f, 20f, 105f), _matArmor);
                MakeHangarPart(exterior.transform, "Station_Window_Band", new Vector3(side * 48f, 6f, 12.8f), new Vector3(11f, 1.2f, 0.3f), _matWarning);
                MakeHangarPart(exterior.transform, "Station_Portal_Strut", new Vector3(side * 38f, 0f, 21f), new Vector3(24f, 7f, 9f), _matArmor);

                // Солнечные крылья вынесены в стороны и не закрывают вход.
                MakeHangarPart(exterior.transform, "Solar_Truss", new Vector3(side * 79f, 0f, 80f), new Vector3(46f, 3f, 4f), _matArmor);
                MakeHangarPart(exterior.transform, "Solar_Panel", new Vector3(side * 111f, 0f, 82f), new Vector3(62f, 1.1f, 58f), _matSolar);
                for (float x = 86f; x <= 136f; x += 10f)
                {
                    MakeHangarPart(exterior.transform, "Solar_Grid", new Vector3(side * x, 0.7f, 82f), new Vector3(0.3f, 0.15f, 56f), _matAccent);
                }
                for (float z = 58f; z <= 106f; z += 12f)
                {
                    MakeHangarPart(exterior.transform, "Solar_Grid", new Vector3(side * 111f, 0.7f, z), new Vector3(60f, 0.15f, 0.3f), _matHull);
                }

                // Двигательные блоки на корме.
                MakeHangarPart(exterior.transform, "Station_Engine", new Vector3(side * 48f, -4f, 145f), new Vector3(13f, 13f, 18f), _matArmor);
                MakeHangarPart(exterior.transform, "Station_Engine_Glow", new Vector3(side * 48f, -4f, 154.2f), new Vector3(8f, 8f, 0.5f), _matWarning);
            }

            MakeHangarPart(exterior.transform, "Station_Command_Deck", new Vector3(0f, 43f, 78f), new Vector3(34f, 16f, 82f), _matArmor);
            MakeHangarPart(exterior.transform, "Station_Command_Glass", new Vector3(0f, 43f, 36.8f), new Vector3(26f, 4f, 0.4f), _matAccent);
            MakeHangarPart(exterior.transform, "Station_Lower_Keel", new Vector3(0f, -42f, 83f), new Vector3(25f, 18f, 95f), _matHull);
            MakeHangarPart(exterior.transform, "Station_Antenna", new Vector3(0f, 66f, 73f), new Vector3(2f, 32f, 2f), _matArmor);
            MakeHangarPart(exterior.transform, "Station_Antenna_Light", new Vector3(0f, 82.5f, 73f), new Vector3(3f, 2f, 3f), _matWarning);

            var serviceRing = new GameObject("Station_Service_Ring");
            serviceRing.transform.SetParent(exterior.transform, false);
            serviceRing.transform.localPosition = new Vector3(0f, 0f, 116f);
            BuildOctagonalFrame(serviceRing.transform, "Service_Ring_Armor", 0f, 57f, 2.5f, 3f, _matArmor, false);
            BuildOctagonalFrame(serviceRing.transform, "Service_Ring_Light", -1.8f, 55f, 0.45f, 0.5f, _matAccent, true);
            _rotatingRing = serviceRing.transform;

            for (int side = -1; side <= 1; side += 2)
            {
                var strobeGo = new GameObject("Station_Strobe");
                strobeGo.transform.SetParent(exterior.transform, false);
                strobeGo.transform.localPosition = new Vector3(side * 58f, 18f, 20f);
                var strobe = strobeGo.AddComponent<Light>();
                strobe.type = LightType.Point;
                strobe.color = new Color(1f, 0.35f, 0.12f);
                strobe.range = 35f;
                _strobeLights.Add(strobe);
            }
        }

        private void BuildOctagonalFrame(Transform parent, string name, float z, float radius, float thickness, float depth, Material material, bool guidance)
        {
            var frame = new GameObject(name);
            frame.transform.SetParent(parent, false);
            frame.transform.localPosition = new Vector3(0f, 0f, z);
            for (int i = 0; i < 8; i++)
            {
                float a1 = (i + 0.5f) * Mathf.PI * 2f / 8f;
                float a2 = (i + 1.5f) * Mathf.PI * 2f / 8f;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, Mathf.Sin(a2) * radius, 0f);
                Vector3 diff = p2 - p1;
                var part = MakeHangarPart(frame.transform, name + "_Segment", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, thickness, depth), material);
                part.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                if (guidance) _guidanceRenderers.Add(part.GetComponent<Renderer>());
            }
        }

        private void BuildStationInterior(Transform stationRoot, Transform entrance)
        {
            float length = _hangarDepth;
            float width = _hangarInteriorWidth;
            float height = hangarHeight;
            float floor = -height * 0.5f;
            var detail = new GameObject("Hangar_Interior_Detail");
            detail.transform.SetParent(entrance, false);

            MakeHangarPart(detail.transform, "Hangar_Floor", new Vector3(0f, floor, length * 0.5f), new Vector3(width, 0.8f, length), _matHull);
            MakeHangarPart(detail.transform, "Hangar_Ceiling", new Vector3(0f, -floor, length * 0.5f), new Vector3(width, 0.6f, length), _matHull);
            MakeHangarPart(detail.transform, "Hangar_Backwall", new Vector3(0f, 0f, length), new Vector3(width, height, 1.2f), _matArmor);
            for (int side = -1; side <= 1; side += 2)
            {
                MakeHangarPart(detail.transform, "Hangar_Wall", new Vector3(side * width * 0.5f, 0f, length * 0.5f), new Vector3(0.8f, height, length), _matHull);
                MakeHangarPart(detail.transform, "Hangar_Floor_Guide", new Vector3(side * (width * 0.5f - 3f), floor + 0.55f, length * 0.5f), new Vector3(0.32f, 0.18f, length - 4f), _matAccent);
                MakeHangarPart(detail.transform, "Hangar_Wall_Pipe", new Vector3(side * (width * 0.5f - 0.8f), -6f, length * 0.5f), new Vector3(0.7f, 0.7f, length - 5f), _matArmor);
            }

            var matGuide = MakeEmitMat("MAT_Hangar_Strip", new Color(0.12f, 0.65f, 0.9f), 1.0f);
            var matWarm = MakeEmitMat("MAT_Hangar_Warm", new Color(1f, 0.58f, 0.18f), 0.9f);
            for (float z = 8f; z < length; z += 16f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    MakeHangarPart(detail.transform, "Hangar_Tunnel_Frame", new Vector3(side * (width * 0.5f - 0.9f), 0f, z), new Vector3(1.5f, height, 1.4f), _matArmor);
                    MakeHangarPart(detail.transform, "Hangar_Wall_Light", new Vector3(side * (width * 0.5f - 1.7f), 3f, z - 0.8f), new Vector3(0.25f, 8f, 0.3f), matGuide);
                    MakeHangarPart(detail.transform, "Hangar_Service_Crate", new Vector3(side * (width * 0.5f - 4f), floor + 2.3f, z + 5f), new Vector3(4f, 4.5f, 5.5f), _matArmor);
                    MakeHangarPart(detail.transform, "Hangar_Crate_Mark", new Vector3(side * (width * 0.5f - 4f), floor + 2.5f, z + 2.2f), new Vector3(2.2f, 0.5f, 0.15f), matWarm);
                }
                MakeHangarPart(detail.transform, "Hangar_Rib_Top", new Vector3(0f, -floor - 0.8f, z), new Vector3(width, 1.4f, 1.4f), _matArmor);
                MakeHangarPart(detail.transform, "Hangar_Ceiling_Light", new Vector3(0f, -floor - 1.3f, z), new Vector3(12f, 0.22f, 0.8f), matGuide);
                MakeHangarPart(detail.transform, "Hangar_Runway_Dash", new Vector3(0f, floor + 0.48f, z), new Vector3(0.5f, 0.12f, 6f), matWarm);
            }

            float padZ = length - 20f;
            var circularPad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            circularPad.name = "Hangar_Circular_Landing_Pad";
            StripCollider(circularPad);
            circularPad.transform.SetParent(detail.transform, false);
            circularPad.transform.localPosition = new Vector3(0f, floor + 0.65f, padZ);
            circularPad.transform.localScale = new Vector3(10f, 0.55f, 10f);
            circularPad.GetComponent<Renderer>().sharedMaterial = _matArmor;
            circularPad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int ring = 0; ring < 2; ring++)
            {
                float radius = ring == 0 ? 10.4f : 7.2f;
                int segments = ring == 0 ? 40 : 28;
                Material ringMat = ring == 0 ? matGuide : matWarm;
                for (int i = 0; i < segments; i++)
                {
                    float a1 = i * Mathf.PI * 2f / segments;
                    float a2 = (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, floor + 1.25f, padZ + Mathf.Sin(a1) * radius);
                    Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, floor + 1.25f, padZ + Mathf.Sin(a2) * radius);
                    Vector3 diff = p2 - p1;
                    var segment = MakeHangarPart(detail.transform, "Hangar_Circular_Pad_Ring", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, 0.14f, 0.28f), ringMat);
                    segment.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                MakeHangarPart(detail.transform, "Hangar_Pad_H", new Vector3(side * 3.5f, floor + 1.28f, padZ), new Vector3(0.7f, 0.14f, 8f), matWarm);
            }
            MakeHangarPart(detail.transform, "Hangar_Pad_H", new Vector3(0f, floor + 1.28f, padZ), new Vector3(7f, 0.14f, 0.7f), matWarm);
            MakeHangarPart(detail.transform, "Hangar_Backwall_Light", new Vector3(0f, 8f, length - 0.8f), new Vector3(26f, 0.7f, 0.3f), matGuide);

            for (float z = 18f; z < length; z += 28f)
            {
                var lightGo = new GameObject("Hangar_Deck_Light");
                lightGo.transform.SetParent(detail.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, -floor - 4f, z);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = z > padZ - 25f ? new Color(1f, 0.72f, 0.42f) : new Color(0.42f, 0.7f, 1f);
                light.range = 45f;
                light.intensity = 1.35f;
            }
        }

        private void BuildLegacyStationInterior(Transform stationRoot, Transform entrance)
        {
            var inner = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            inner.name = "Station_Inner_Shell";
            StripCollider(inner);
            inner.transform.SetParent(stationRoot, false);
            inner.transform.localScale = Vector3.one * 184f;

            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh != null)
            {
                var mat = new Material(sh);
                var col = new Color(0.045f, 0.055f, 0.075f);
                mat.color = col;
                mat.SetColor("_BaseColor", col);
                mat.SetFloat("_Metallic", 0.65f);
                mat.SetFloat("_Smoothness", 0.30f);
                mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Front);
                inner.GetComponent<Renderer>().sharedMaterial = mat;
            }

            float length = _hangarDepth;
            float width = _hangarInteriorWidth;
            float height = hangarHeight;
            float floor = -height * 0.5f;
            var detail = new GameObject("Hangar_Interior_Detail");
            detail.transform.SetParent(entrance, false);

            // Палуба, потолок, стены и задняя переборка — ангар больше не пустая сфера.
            MakeHangarPart(detail.transform, "Hangar_Floor", new Vector3(0f, floor, length * 0.5f), new Vector3(width, 0.8f, length), _matHull);
            MakeHangarPart(detail.transform, "Hangar_Ceiling", new Vector3(0f, -floor, length * 0.5f), new Vector3(width, 0.6f, length), _matHull);
            MakeHangarPart(detail.transform, "Hangar_Backwall", new Vector3(0f, 0f, length), new Vector3(width, height, 0.8f), _matArmor);
            for (int side = -1; side <= 1; side += 2)
            {
                MakeHangarPart(detail.transform, "Hangar_Wall", new Vector3(side * width * 0.5f, 0f, length * 0.5f), new Vector3(0.6f, height, length), _matHull);
                MakeHangarPart(detail.transform, "Hangar_Guide", new Vector3(side * (width * 0.5f - 2f), floor + 0.8f, length * 0.5f), new Vector3(0.35f, 0.25f, length - 4f), _matAccent);
            }

            var matGuide = MakeEmitMat("MAT_Hangar_Strip", new Color(0.15f, 0.75f, 0.95f), 1.4f);
            for (float z = 10f; z < length; z += 20f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    MakeHangarPart(detail.transform, "Hangar_Rib", new Vector3(side * (width * 0.5f - 0.8f), 0f, z), new Vector3(1.2f, height, 1.2f), _matArmor);
                    MakeHangarPart(detail.transform, "Hangar_Service_Crate", new Vector3(side * (width * 0.5f - 3f), floor + 2f, z + 5f), new Vector3(3.5f, 4f, 5f), _matArmor);
                }
                MakeHangarPart(detail.transform, "Hangar_Rib_Top", new Vector3(0f, -floor - 0.8f, z), new Vector3(width, 1.2f, 1.2f), _matArmor);
                MakeHangarPart(detail.transform, "Hangar_Ceiling_Light", new Vector3(0f, -floor - 1.2f, z), new Vector3(8f, 0.25f, 0.8f), matGuide);
            }

            float padZ = Mathf.Max(30f, length - 20f);
            MakeHangarPart(detail.transform, "Hangar_Landing_Deck", new Vector3(0f, floor + 0.8f, padZ), new Vector3(Mathf.Min(18f, width - 6f), 0.8f, 16f), _matArmor);
            MakeHangarPart(detail.transform, "Hangar_Landing_Mark", new Vector3(0f, floor + 1.25f, padZ), new Vector3(8f, 0.12f, 0.8f), _matWarning);

            for (float z = 20f; z < length; z += 30f)
            {
                var lightGo = new GameObject("Hangar_Deck_Light");
                lightGo.transform.SetParent(detail.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, -floor - 3f, z);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.32f, 0.72f, 1f);
                light.range = 42f;
                light.intensity = 1.8f;
            }
        }

        private GameObject MakeHangarPart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            StripCollider(part);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }

        private void BuildTractorBeam(Transform entrance)
        {
            _tractorBeamLine = CreateBeamLine(entrance, "TractorBeam_Line", _matBeam, 2.1f);
            var coreMat = new Material(_matBeam) { name = "Station_TractorBeam_Core" };
            var coreColor = new Color(0.72f, 0.97f, 1f, 0.92f);
            coreMat.color = coreColor;
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", coreColor);
            _tractorBeamCore = CreateBeamLine(entrance, "TractorBeam_Core", coreMat, 0.48f);
        }

        private LineRenderer CreateBeamLine(Transform entrance, string name, Material material, float width)
        {
            var beam = new GameObject(name);
            beam.transform.SetParent(entrance, false);
            var line = beam.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 13;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.55f, 0.7f), new Keyframe(1f, 0f));
            line.numCornerVertices = 4;
            line.numCapVertices = 4;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            beam.SetActive(false);
            return line;
        }

        private void SetTractorBeamActive(bool active)
        {
            if (!active && EngineAudio.Instance != null) EngineAudio.Instance.StopTractorHum();
            if (_tractorBeamLine != null) _tractorBeamLine.gameObject.SetActive(active);
            if (_tractorBeamCore != null) _tractorBeamCore.gameObject.SetActive(active);
            if (active) UpdateTractorBeam();
            if (_tractorParticles != null)
            {
                if (active) _tractorParticles.Play();
                else _tractorParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void UpdateTractorBeam()
        {
            if (_tractorBeamLine == null || ship == null || _hangarEntrance == null) return;

            float depth = _hangarEntrance.InverseTransformPoint(ship.transform.position).z;
            Vector3 start = depth < 14f || _landingPad == null
                ? _hangarEntrance.TransformPoint(new Vector3(0f, 5f, 18f))
                : _landingPad.position + _hangarEntrance.up * 5f;
            Vector3 end = ship.transform.position + _hangarEntrance.forward * 6f + _hangarEntrance.up * 1.5f;
            if ((start - end).sqrMagnitude < 4f) start = end + _hangarEntrance.forward * 8f;

            for (int i = 0; i < _tractorBeamLine.positionCount; i++)
            {
                float t = i / (float)(_tractorBeamLine.positionCount - 1);
                float envelope = Mathf.Sin(t * Mathf.PI);
                float wave = Mathf.Sin(Time.time * 16f - t * 15f) * 0.32f * envelope;
                Vector3 point = Vector3.Lerp(start, end, t) + _hangarEntrance.right * wave;
                _tractorBeamLine.SetPosition(i, point);
                if (_tractorBeamCore != null) _tractorBeamCore.SetPosition(i, point);
            }
            _tractorBeamLine.widthMultiplier = 2.1f + Mathf.Sin(Time.time * 10f) * 0.25f;
            if (_tractorBeamCore != null) _tractorBeamCore.widthMultiplier = 0.48f;
        }

        private void BuildApproachGateGuides(Transform entrance)
        {
            float[] distances = { -22f, -46f, -78f };
            float[] scales = { 1.05f, 1.25f, 1.48f };
            var subtleMat = MakeEmitMat("MAT_Gate_Subtle", new Color(0.18f, 0.85f, 1.0f), 0.9f);

            for (int i = 0; i < distances.Length; i++)
            {
                var gateGo = new GameObject($"Approach_Gate_Ring_{i + 1}");
                gateGo.transform.SetParent(entrance, false);
                gateGo.transform.localPosition = new Vector3(0f, 0f, distances[i]);

                int segs = 6;
                float radius = 19f * scales[i];
                for (int s = 0; s < segs; s++)
                {
                    float a1 = s * Mathf.PI * 2f / segs;
                    float a2 = (s + 1) * Mathf.PI * 2f / segs;
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                    Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, Mathf.Sin(a2) * radius, 0f);
                    Vector3 mid = (p1 + p2) * 0.5f;
                    Vector3 diff = p2 - p1;

                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    beam.transform.SetParent(gateGo.transform, false);
                    beam.transform.localPosition = mid;
                    beam.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                    beam.transform.localScale = new Vector3(diff.magnitude, 0.55f, 0.55f);
                    StripCollider(beam);

                    var mr = beam.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = subtleMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _guidanceRenderers.Add(mr);
                }
            }
        }

        private void BuildStationLighting(Transform root)
        {
            // Локальный ключевой свет у фасада станции (не Directional, чтобы не засвечивать всю сцену!)
            var keyLightGo = new GameObject("Station_Key_Light");
            keyLightGo.transform.SetParent(root, false);
            keyLightGo.transform.localPosition = new Vector3(-110f, 95f, -150f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(0.95f, 0.96f, 1.0f);
            keyLight.range = 420f;
            keyLight.intensity = 3.2f;

            // Мягкий холодный контровой свет выделяет корпус и солнечные крылья.
            var rimLightGo = new GameObject("Station_Rim_Light");
            rimLightGo.transform.SetParent(root, false);
            rimLightGo.transform.localPosition = new Vector3(110f, -60f, 140f);
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.28f, 0.62f, 1.0f);
            rimLight.range = 400f;
            rimLight.intensity = 1.5f;
        }

        private void BuildHelixHangarLighting(Transform entrance)
        {
            float[] depths = { 18f, 48f, 78f, 108f };
            foreach (float depth in depths)
            {
                var lightGo = new GameObject($"Helix_Hangar_Light_{depth:F0}");
                lightGo.transform.SetParent(entrance, false);
                lightGo.transform.localPosition = new Vector3(0f, 10f, depth);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.48f, 0.72f, 1f);
                light.range = 43f;
                light.intensity = 2.8f;
                light.shadows = LightShadows.None;
            }

            var padLightGo = new GameObject("Helix_Landing_Pad_Light");
            padLightGo.transform.SetParent(entrance, false);
            padLightGo.transform.localPosition = new Vector3(0f, -5f, 110f);
            var padLight = padLightGo.AddComponent<Light>();
            padLight.type = LightType.Point;
            padLight.color = new Color(1f, 0.68f, 0.34f);
            padLight.range = 28f;
            padLight.intensity = 2.2f;
            padLight.shadows = LightShadows.None;

            var rearLightGo = new GameObject("Helix_Rear_Bulkhead_Light");
            rearLightGo.transform.SetParent(entrance, false);
            rearLightGo.transform.localPosition = new Vector3(0f, 1f, 121f);
            var rearLight = rearLightGo.AddComponent<Light>();
            rearLight.type = LightType.Point;
            rearLight.color = new Color(0.62f, 0.80f, 1f);
            rearLight.range = 32f;
            rearLight.intensity = 5f;
            rearLight.shadows = LightShadows.None;
        }

        private void SetupAnomalyMaterials(GameObject model)
        {
            var pbrHullDark = MakeLitMat("MAT_Anomaly_Hull_Dark", new Color(0.19f, 0.21f, 0.25f), 0.55f, 0.38f);
            var texBrushed = Resources.Load<Texture2D>("SpaceVR/Textures/TEX_Brushed_Albedo");
            var texBrushedN = Resources.Load<Texture2D>("SpaceVR/Textures/TEX_Brushed_Normal");
            if (texBrushed != null)
            {
                pbrHullDark.mainTexture = texBrushed;
                pbrHullDark.SetTexture("_BaseMap", texBrushed);
                pbrHullDark.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
            }
            if (texBrushedN != null)
            {
                pbrHullDark.EnableKeyword("_NORMALMAP");
                pbrHullDark.SetTexture("_BumpMap", texBrushedN);
                pbrHullDark.SetFloat("_BumpScale", 0.5f);
                pbrHullDark.SetTextureScale("_BumpMap", new Vector2(8f, 8f));
            }

            var pbrStripesRed = MakeLitMat("MAT_Anomaly_Stripes_Red", new Color(0.42f, 0.07f, 0.08f), 0.30f, 0.38f);
            var pbrMachinery = MakeLitMat("MAT_Anomaly_Machinery", new Color(0.08f, 0.09f, 0.12f), 0.78f, 0.40f);
            var emitPortal = MakeEmitMat("MAT_Anomaly_Portal_Glow", new Color(0.18f, 0.85f, 1.0f), 0.55f);
            var emitGreen = MakeEmitMat("MAT_Anomaly_Green", new Color(0.15f, 0.90f, 0.35f), 0.65f);
            var emitEngine = MakeEmitMat("MAT_Anomaly_Engine_Glow", new Color(1.0f, 0.48f, 0.06f), 2.5f);
            var emitAmber = MakeEmitMat("MAT_Anomaly_Amber_Light", new Color(0.95f, 0.72f, 0.2f), 1.5f);
            var emitWindows = MakeEmitMat("MAT_Anomaly_Windows", new Color(0.95f, 0.80f, 0.35f), 1.3f);

            var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in renderers)
            {
                var sharedMats = mr.sharedMaterials;
                for (int i = 0; i < sharedMats.Length; i++)
                {
                    var m = sharedMats[i];
                    if (m == null) continue;
                    string name = m.name;
                    if (name.Contains("Stripes_Red") || name.Contains("Red")) sharedMats[i] = pbrStripesRed;
                    else if (name.Contains("Hull_White") || name.Contains("White")) sharedMats[i] = pbrHullDark;
                    else if (name.Contains("Portal_Glow") || name.Contains("Accent")) sharedMats[i] = emitPortal;
                    else if (name.Contains("Engine_Glow") || name.Contains("Flame")) sharedMats[i] = emitEngine;
                    else if (name.Contains("Windows") || name.Contains("Window")) sharedMats[i] = emitWindows;
                    else if (name.Contains("Amber")) sharedMats[i] = emitAmber;
                    else if (name.Contains("Green") || name.Contains("Guidance"))
                    {
                        sharedMats[i] = emitGreen;
                        _guidanceRenderers.Add(mr);
                    }
                    else if (name.Contains("Machinery") || name.Contains("Deck") || name.Contains("Body") || name.Contains("Rear")) sharedMats[i] = pbrMachinery;
                }
                mr.sharedMaterials = sharedMats;
            }
        }

        private void BuildHolographicWaypoint(Transform entrance)
        {
            _waypointGo = new GameObject("Station_Holo_Waypoint");
            _waypointGo.transform.SetParent(entrance, false);
            _waypointGo.transform.localPosition = new Vector3(0f, 110f, 0f);

            var canvas = _waypointGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = _waypointGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(500f, 160f);
            rt.localScale = Vector3.one * 0.15f;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            _waypointText = tgo.GetComponent<Text>();
            _waypointText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _waypointText.alignment = TextAnchor.MiddleCenter;
            _waypointText.color = _matAccent.GetColor("_EmissionColor");
            _waypointText.supportRichText = true;
            _waypointText.text = "⬡ КОСМИЧЕСКАЯ АНОМАЛИЯ\n[ 1600 М ]";
        }

        private void CreateBeam(Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.transform.SetParent(parent, false);
            beam.transform.localPosition = localPos;
            beam.transform.localScale = localScale;
            StripCollider(beam);
            var r = beam.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            _guidanceRenderers.Add(r);
        }

        private void CreateAngledBeam(Transform parent, Vector3 localPos, float zRot, Material mat)
        {
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.transform.SetParent(parent, false);
            beam.transform.localPosition = localPos;
            beam.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);
            beam.transform.localScale = new Vector3(15f, 3f, 4f);
            StripCollider(beam);
            var r = beam.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            _guidanceRenderers.Add(r);
        }

        private void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private void BuildStationParticles(Transform entrance, Transform stationRoot)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material pMat = null;
            if (sh != null)
            {
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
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
                tex.SetPixels(pix); tex.Apply();

                pMat = new Material(sh);
                pMat.mainTexture = tex; pMat.SetTexture("_BaseMap", tex);
                pMat.SetFloat("_Surface", 1f); pMat.SetFloat("_Blend", 2f);
                pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                pMat.SetInt("_ZWrite", 0);
                pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pMat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                pMat.renderQueue = 3000;
            }

            // 1. Поток частиц втягивающего луча (начинается строго из светящегося кольца и бьёт внутрь)
            var tractorGo = new GameObject("TractorBeam_Particles");
            tractorGo.transform.SetParent(entrance, false);
            tractorGo.transform.localPosition = Vector3.zero;
            tractorGo.transform.localRotation = Quaternion.identity;

            var ps = tractorGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 2.4f;
            main.startSpeed = 36f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.40f, 1.15f);
            main.startColor = new Color(0.22f, 0.92f, 1.0f, 0.50f);
            main.maxParticles = 240;

            var em = ps.emission;
            em.rateOverTime = 85f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 12f;
            shape.radiusThickness = 0.85f;

            var psr = tractorGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.08f;
            psr.lengthScale = 2.5f;
            if (pMat != null) psr.sharedMaterial = pMat;
            _tractorParticles = ps;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // 2. Четыре ионных факела совпадают с соплами на корме Helix Station.
            var enginePositions = new[]
            {
                new Vector3(-20f, -8f, 145f), new Vector3(-20f, 10f, 145f),
                new Vector3(20f, -8f, 145f), new Vector3(20f, 10f, 145f)
            };
            foreach (Vector3 enginePosition in enginePositions)
            {
                var engGo = new GameObject("Anomaly_Engine_Plume");
                engGo.transform.SetParent(stationRoot, false);
                engGo.transform.localPosition = enginePosition;
                engGo.transform.localRotation = Quaternion.identity;

                var eps = engGo.AddComponent<ParticleSystem>();
                var emain = eps.main;
                emain.simulationSpace = ParticleSystemSimulationSpace.Local;
                emain.startLifetime = 0.9f;
                emain.startSpeed = 22f;
                emain.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
                emain.startColor = new Color(0.12f, 0.72f, 1f, 0.38f);
                emain.maxParticles = 80;

                var eem = eps.emission; eem.rateOverTime = 30f;
                var esh = eps.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 4f; esh.radius = 2.6f;
                var epsr = engGo.GetComponent<ParticleSystemRenderer>();
                if (pMat != null) epsr.sharedMaterial = pMat;
            }
        }

        private void ClearAsteroids(Vector3 center, float radius)
        {
            var field = FindAnyObjectByType<AsteroidField>();
            if (field == null) return;
            foreach (Transform a in field.transform)
            {
                var d = a.position - center;
                if (d.sqrMagnitude < radius * radius)
                {
                    a.position = center + (d.sqrMagnitude > 1f ? d.normalized : Random.onUnitSphere) * radius;
                }
            }
        }
    }
}
