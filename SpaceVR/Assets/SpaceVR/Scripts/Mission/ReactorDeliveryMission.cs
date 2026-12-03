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
    /// • Доступна аварийная продувка хладагента (C, P на MOZA или кнопка 2 на Thrustmaster).
    /// • Станция величественно возвышается в космосе с мощным световым маяком, солнечными крыльями и 3D-маркером.
    /// • При подлете срабатывает захватный луч станции, бережно сажает корабль в ангаре и открывает экран debriefing.
    /// </summary>
    public partial class ReactorDeliveryMission : MonoBehaviour
    {
        public static ReactorDeliveryMission Instance { get; private set; }

        public ShipFlightController ship;

        [Header("Префабы и конфиг")]
        public MissionConfig missionConfig;
        public StationView stationPrefab;
        public DataBeaconView beaconPrefab;
        public Material matHullAsset, matArmorAsset, matWhiteAsset, matAccentAsset, matGreenAsset, matWarningAsset, matHazardAsset, matSolarAsset, matBeamAsset, matBeamCoreAsset, matRouteAsset, matDataLinkAsset, matVrFadeAsset;

        [Header("Параметры станции")]
        [Tooltip("Дистанция до станции от точки старта, м")]
        public float stationDistance = 12000f;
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
        public float baseDecayRate = 0.24f;
        [Tooltip("Множитель нагрева при форсаже (Boost)")]
        public float boostDecayMultiplier = 1.6f;
        [Tooltip("Урон стабильности при столкновении с астероидом, %")]
        public float collisionStabilityPenalty = 12f;
        [Tooltip("Охлаждение за одну продувку хладагента, %")]
        public float purgeRestoreAmount = 18f;
        [Tooltip("Кулдаун продувки хладагента, с")]
        public float purgeCooldown = 15f;

        [Header("Маршрут и маяки данных")]
        [Tooltip("Количество промежуточных маяков для сбора данных")]
        public int beaconCount = 3;
        [Tooltip("Дистанция от старта до первого маяка, м")]
        public float firstBeaconDistance = 4800f;
        [Tooltip("Длина отрезков между маяками, м")]
        public float legDistance = 6200f;
        [Tooltip("Длина финального отрезка от последнего маяка до станции, м")]
        public float finalStationLegDistance = 7200f;
        [Tooltip("Минимальный излом курса по горизонтали (рыскание), град")]
        public float minTurnYawDeg = 28f;
        [Tooltip("Максимальный излом курса по горизонтали (рыскание), град")]
        public float maxTurnYawDeg = 48f;
        [Tooltip("Максимальный излом курса по высоте (тангаж), град")]
        public float maxTurnPitchDeg = 16f;
        [Tooltip("Предельный наклон трассы к горизонту, град")]
        public float maxRoutePitchDeg = 20f;
        [Tooltip("Seed генерации ломаного маршрута")]
        public int routeSeed = 4077;
        [Tooltip("Радиус зоны сканирования и загрузки данных с маяка, м")]
        public float beaconScanRadius = 115f;
        [Tooltip("Длительность загрузки данных с одного маяка, с")]
        public float beaconDownloadDuration = 3.5f;
        [Tooltip("Скорость отката прогресса при выходе из зоны маяка, 1/с")]
        public float beaconDecayRate = 0.15f;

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
        public enum MissionState { CollectingData, InFlight, Approach, DockingSequence, Docked, Failed }
        public MissionState State { get; private set; } = MissionState.CollectingData;

        public int TotalBeacons => _beacons.Count;
        public int CollectedBeacons { get; private set; }
        public bool AllBeaconsCollected => _beacons.Count == 0 || CollectedBeacons >= _beacons.Count;
        public bool IsDownloadingData { get; private set; }
        public float CurrentBeaconProgress { get; private set; }
        public Transform ActiveBeacon => (!AllBeaconsCollected && CollectedBeacons < _beacons.Count && _beacons[CollectedBeacons].root != null)
            ? _beacons[CollectedBeacons].root.transform : null;
        public Transform CurrentObjective => ActiveBeacon != null ? ActiveBeacon : _hangarEntrance;
        public float DistanceToCurrentObjective => ship != null && CurrentObjective != null
            ? Vector3.Distance(ship.transform.position, CurrentObjective.position) : DistanceToStation;
        public string CurrentObjectiveShortLabel => ActiveBeacon != null
            ? $"МАЯК {CollectedBeacons + 1}/{TotalBeacons}" : "СТАНЦИЯ";

        public float DistanceToStation => ship != null && _hangarEntrance != null
            ? Vector3.Distance(ship.transform.position, _hangarEntrance.position) : stationDistance;

        public float DockingClosingSpeed { get; private set; }
        public float DockingLateralOffset { get; private set; }
        public float DockingAngleError { get; private set; }
        public bool DockingSpeedOk => ship != null && ship.Speed <= maxDockingSpeed;
        public bool DockingCourseOk => DockingAngleError <= maxDockingAngle;
        public bool DockingOffsetOk => DockingLateralOffset <= captureRadius;
        public bool DockingCaptureAllowed => AllBeaconsCollected && DockingSpeedOk && DockingCourseOk && DockingOffsetOk;
        public string ApproachHint => !AllBeaconsCollected ? $"СОБЕРИТЕ МАЯКИ ({CollectedBeacons}/{TotalBeacons})"
            : !DockingSpeedOk ? "СНИЗЬТЕ СКОРОСТЬ ДО 90 М/С"
            : !DockingCourseOk ? "НАПРАВЬТЕ КОРАБЛЬ К ПОРТАЛУ"
            : !DockingOffsetOk ? "ВОЙДИТЕ В ГОЛУБОЙ КОРИДОР"
            : "АВТОЗАХВАТ ГОТОВ";

        public Transform HangarEntrance => _hangarEntrance;
        public float ElapsedTime => _missionTimer;
        public string MissionStatusText { get; private set; } = "ДОСТАВКА ДАННЫХ";

        public IReadOnlyList<Vector3> GetRouteWaypointsWorld()
        {
            var points = new List<Vector3>(_beacons.Count + 1);
            foreach (var b in _beacons)
            {
                if (b.root != null) points.Add(b.root.transform.position);
            }
            if (_hangarEntrance != null) points.Add(_hangarEntrance.position);
            return points;
        }

        private class DataBeacon
        {
            public GameObject root;
            public Transform ring;
            public Transform waypoint;
            public Text waypointText;
            public Light beaconLight;
            public readonly List<Renderer> statusRenderers = new List<Renderer>();
            public bool collected;
            public int lastDisplayDist = -1;
            public int lastDisplayPct = -1;
        }

        // Маршрут и маяки данных
        private GameObject _routeRoot;
        private SpaceScenery _scenery;
        private readonly List<DataBeacon> _beacons = new List<DataBeacon>();
        private LineRenderer _routeLine;
        private LineRenderer _dataLinkLine;
        private Material _matRoute;
        private Material _matDataLink;
        private float _nextDataTickTime;
        private float _nextBeaconTextUpdate;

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
        private ThrustMasterInput _thrustmaster;
        private MozaShipInput _moza;
        private Rigidbody _shipRb;

        private float _missionTimer;
        private bool _reactorOverheatNotified;
        private float _nextOverheatHaptic;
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
        private Material _matHull, _matArmor, _matWhite, _matAccent, _matGreen, _matWarning, _matHazard, _matSolar, _matBeam, _matBeamCore;

        private void Awake()
        {
            Instance = this;
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            ApplyMissionConfig();
            LoadMaterials();
        }

        private void ApplyMissionConfig()
        {
            if (missionConfig == null) return;
            beaconCount = missionConfig.beaconCount;
            firstBeaconDistance = missionConfig.firstBeaconDistance;
            legDistance = missionConfig.legDistance;
            finalStationLegDistance = missionConfig.finalStationLegDistance;
            minTurnYawDeg = missionConfig.minTurnYawDeg;
            maxTurnYawDeg = missionConfig.maxTurnYawDeg;
            maxTurnPitchDeg = missionConfig.maxTurnPitchDeg;
            maxRoutePitchDeg = missionConfig.maxRoutePitchDeg;
            routeSeed = missionConfig.routeSeed;
            beaconScanRadius = missionConfig.beaconScanRadius;
            beaconDownloadDuration = missionConfig.beaconDownloadDuration;
            beaconDecayRate = missionConfig.beaconDecayRate;

            baseDecayRate = missionConfig.baseDecayRate;
            boostDecayMultiplier = missionConfig.boostDecayMultiplier;
            collisionStabilityPenalty = missionConfig.collisionStabilityPenalty;
            purgeRestoreAmount = missionConfig.purgeRestoreAmount;
            purgeCooldown = missionConfig.purgeCooldown;

            stationDistance = missionConfig.stationDistance;
            hangarLength = missionConfig.hangarLength;
            hangarWidth = missionConfig.hangarWidth;
            hangarHeight = missionConfig.hangarHeight;
            approachDistance = missionConfig.approachDistance;
            maxDockingSpeed = missionConfig.maxDockingSpeed;
            maxDockingAngle = missionConfig.maxDockingAngle;
            captureRadius = missionConfig.captureRadius;
            captureDepth = missionConfig.captureDepth;
            waypointTextUpdateRate = missionConfig.waypointTextUpdateRate;
        }

        private void OnDestroy()
        {
            RestoreShipPhysics();
            if (_damage != null) _damage.OnDestroyed -= OnShipDestroyed;
            if (ship != null) ship.Collided -= OnShipCollided;
            if (Instance == this) Instance = null;
            if (_vrFadeQuad != null) Destroy(_vrFadeQuad);
            if (_routeRoot != null) Destroy(_routeRoot);
            if (_scenery != null) Destroy(_scenery.gameObject);
            if (_dataLinkLine != null) Destroy(_dataLinkLine.gameObject);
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

            BuildBrokenRouteAndStation();
            ResetMission();
            StartCoroutine(ClearAsteroidsNextFrame());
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
                _nextOverheatHaptic = 0f;
                PurgeCooldownLeft = 0f;
                CollectedBeacons = 0;
                CurrentBeaconProgress = 0f;
                IsDownloadingData = false;
                _nextDataTickTime = 0f;
                _nextBeaconTextUpdate = 0f;
                State = _beacons.Count > 0 ? MissionState.CollectingData : MissionState.InFlight;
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
                if (_routeRoot != null) _routeRoot.SetActive(true);
                if (_scenery != null) _scenery.gameObject.SetActive(true);
                if (_dataLinkLine != null) _dataLinkLine.gameObject.SetActive(false);
                if (_routeLine != null) _routeLine.gameObject.SetActive(true);
                foreach (var c in _stationColliders) if (c != null) c.enabled = true;
                MissionStatusText = _beacons.Count > 0
                    ? $"СБОР ДАННЫХ: МАЯК 1/{_beacons.Count}"
                    : "ДОСТАВКА ДАННЫХ НА СТАНЦИЮ";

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

                for (int i = 0; i < _beacons.Count; i++)
                {
                    var b = _beacons[i];
                    b.collected = false;
                    b.lastDisplayDist = -1;
                    b.lastDisplayPct = -1;
                    if (b.waypoint != null) b.waypoint.gameObject.SetActive(true);
                }
                UpdateBeaconVisuals();
                ClearAllRouteAsteroids();
                UpdateRouteLine();

                var gateMat = AllBeaconsCollected ? _matAccent : _matWarning;
                foreach (var r in _guidanceRenderers)
                {
                    if (r != null) r.sharedMaterial = gateMat;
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
            HapticFeedbackManager.PlayCollision(dir, dv);
            float penalty = collisionStabilityPenalty * Mathf.Clamp01(dv / 8f);
            ReactorStability = Mathf.Max(0f, ReactorStability - penalty);
            CoreTemperature += penalty * 25f;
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

            // Вращение колец маяков данных
            for (int i = 0; i < _beacons.Count; i++)
            {
                var b = _beacons[i];
                if (b.ring != null)
                {
                    float speed = b.collected ? 18f : (i == CollectedBeacons ? 75f : 32f);
                    b.ring.Rotate(Vector3.up, speed * Time.deltaTime, Space.Self);
                }
            }

            // Обновление 3D-маркеров станции и маяков
            UpdateWaypointMarker();
            UpdateBeaconWaypoints();
            UpdateRouteLine();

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

            if (State == MissionState.CollectingData)
            {
                UpdateBeaconCollection();
                UpdateDockingGuidance();
                return;
            }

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
                if (!AllBeaconsCollected)
                {
                    _waypointText.text = $"<size=28><color=#FFAA33>⬡ СТАНЦИЯ «ОРИОН-7»</color></size>\n<size=20><b>[ НУЖНЫ ДАННЫЕ: {CollectedBeacons}/{TotalBeacons} ]</b></size>";
                }
                else
                {
                    _waypointText.text = $"<size=28><color=#26D6FF>⬡ СТАНЦИЯ «ОРИОН-7»</color></size>\n<size=22><b>[ {distanceMeters} М ]</b></size>";
                }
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
            float decay = baseDecayRate * (ship != null && ship.Boost && ship.EffectiveThrottle > 0.1f ? boostDecayMultiplier : 1f);

            ReactorStability = Mathf.Max(0f, ReactorStability - decay * Time.deltaTime);
            CoreTemperature = Mathf.Lerp(CoreTemperature, 150f + (100f - ReactorStability) * 6.5f, Time.deltaTime * 0.8f);

            if (CoreTemperature >= 700f)
            {
                if (!_reactorOverheatNotified || Time.unscaledTime >= _nextOverheatHaptic)
                {
                    _reactorOverheatNotified = true;
                    _nextOverheatHaptic = Time.unscaledTime + 2.5f;
                    HapticFeedbackManager.PlayReactorOverheat(Mathf.Clamp01((CoreTemperature - 650f) / 250f + 0.5f));
                }
            }
            else if (CoreTemperature < 650f)
            {
                _reactorOverheatNotified = false;
                _nextOverheatHaptic = 0f;
            }

            // Нулевая стабильность не отключает управление кораблём; миссия завершается только стыковкой/поломкой корпуса.
        }

        public void PurgeCoolant()
        {
            PurgeCooldownLeft = purgeCooldown;
            ReactorStability = Mathf.Min(100f, ReactorStability + purgeRestoreAmount);
            CoreTemperature = Mathf.Max(120f, CoreTemperature - 220f);
            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayCoolantPurge();
            if (CockpitEffects.Instance != null) CockpitEffects.Instance.PlayCoolantMist();
            HapticFeedbackManager.PlayCoolantPurge();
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
            MissionStatusText = success ? "ДАННЫЕ ДОСТАВЛЕНЫ! СТЫКОВКА УСПЕШНА" : failureReason;

            if (_dataLinkLine != null) _dataLinkLine.gameObject.SetActive(false);
            if (_routeLine != null) _routeLine.gameObject.SetActive(false);
            IsDownloadingData = false;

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
                menu.ShowDebriefing(success, _missionTimer, stability, hull, _maxRecordedSpeed, failureReason, CollectedBeacons, TotalBeacons);
        }

        /// <summary>Остановить миссию перед запуском другого режима.</summary>
        public void StopMission()
        {
            enabled = false;
            IsDownloadingData = false;
            RestoreShipPhysics();
            SetVRFadeAlpha(0f);
            SetTractorBeamActive(false);
            if (_greenFlashLight != null) _greenFlashLight.enabled = false;
            if (_waypointGo != null) _waypointGo.SetActive(false);
            if (_routeRoot != null) _routeRoot.SetActive(false);
            if (_scenery != null) _scenery.gameObject.SetActive(false);
            if (_dataLinkLine != null) _dataLinkLine.gameObject.SetActive(false);
            if (_routeLine != null) _routeLine.gameObject.SetActive(false);
            SetCockpitVisible(true);
        }
    }
}
