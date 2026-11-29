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
        [Tooltip("Дистанция появления помощника захода, м")] public float approachDistance = 450f;
        [Tooltip("Максимальная скорость корабля для захвата, м/с")] public float maxDockingSpeed = 35f;
        [Tooltip("Максимальная ошибка курса для захвата, град")] public float maxDockingAngle = 15f;
        [Tooltip("Радиус зоны захвата у портала, м")] public float captureRadius = 25f;
        [Tooltip("Глубина зоны захвата до и после плоскости портала, м")] public float captureDepth = 24f;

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
        public string ApproachHint => !DockingSpeedOk ? "СНИЗЬТЕ СКОРОСТЬ"
            : !DockingCourseOk ? "ВЫРОВНЯЙТЕ НОС"
            : !DockingOffsetOk ? "КОРРЕКЦИЯ КУРСА"
            : "ЗАХВАТ РАЗРЕШЁН";

        public Transform HangarEntrance => _hangarEntrance;
        public float ElapsedTime => _missionTimer;
        public string MissionStatusText { get; private set; } = "ДОСТАВКА РЕАКТОРА";

        // Объекты станции
        private GameObject _stationRoot;
        private Transform _hangarEntrance;
        private Transform _landingPad;
        private Transform _rotatingRing;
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
        private bool _dockingComplete;
        private bool _missionEnded;
        private float _dockProgress;
        private float _dockDuration = 3f;
        private Vector3 _dockStartPos;
        private Vector3 _dockStartVelocity;
        private Quaternion _dockStartRot;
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
            _matBeam = MakeEmitMat("Station_TractorBeam", new Color(0.05f, 0.8f, 1f), 3.0f);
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
                SetVRFadeAlpha(0f);
                if (_greenFlashLight != null) _greenFlashLight.enabled = false;
                SetCockpitVisible(true);

                ReactorStability = 100f;
                CoreTemperature = 150f;
                PurgeCooldownLeft = 0f;
                State = MissionState.InFlight;
                _missionTimer = 0f;
                _dockingComplete = false;
                _missionEnded = false;
                _dockProgress = 0f;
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

            // Вращение кольца станции
            if (_rotatingRing != null)
            {
                _rotatingRing.Rotate(Vector3.forward, 3.5f * Time.deltaTime, Space.Self);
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
            bool inPortalRing = Mathf.Abs(localPos.z) <= captureDepth && DockingLateralOffset < captureRadius;

            if (inPortalRing && DockingCaptureAllowed && DockingClosingSpeed > 0.5f)
                StartDockingSequence();
        }

        private void StartDockingSequence()
        {
            if (_missionEnded || State == MissionState.DockingSequence || State == MissionState.Docked) return;

            State = MissionState.DockingSequence;
            _dockProgress = 0f;
            _cockpitHidden = false;
            MissionStatusText = "СИЛОВОЙ ЗАХВАТ: ПОСАДКА В АНГАР СТАНЦИИ";
            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayTractorHum();
            if (PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.AddImpulse(-2.5f, 0f);
            foreach (var c in _stationColliders) if (c != null) c.enabled = false;

            if (ship != null)
            {
                ship.enabled = false;
                _dockStartPos = ship.transform.position;
                _dockStartRot = ship.transform.rotation;
            }

            _dockStartVelocity = _shipRb != null ? _shipRb.linearVelocity : ship.ForwardWorld * ship.Speed;
            if (_shipRb != null)
            {
                _shipRb.linearVelocity = Vector3.zero;
                _shipRb.angularVelocity = Vector3.zero;
            }

            // Целевая точка: посадочная площадка внутри ангара станции (Z ~ 110м)
            Vector3 targetInsidePos = _landingPad != null
                ? _landingPad.position + Vector3.up * 1.2f
                : _hangarEntrance.position + _hangarEntrance.forward * 110f;

            float travelDist = Vector3.Distance(_dockStartPos, targetInsidePos);
            _dockDuration = Mathf.Clamp(travelDist / 120f, 2.8f, 4.5f);

            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayRing();

            // Переключаем навигационные огни на зеленый цвет
            foreach (var r in _guidanceRenderers)
            {
                if (r != null) r.sharedMaterial = _matGreen;
            }
        }

        private void ExecuteDockingSequence()
        {
            _dockProgress += Time.deltaTime / Mathf.Max(0.1f, _dockDuration);
            float t = Mathf.Clamp01(_dockProgress);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 targetInsidePos = _landingPad != null
                ? _landingPad.position + Vector3.up * 1.2f
                : _hangarEntrance.position + _hangarEntrance.forward * 110f;

            // Кривая сохраняет начальную скорость и плавно гасит её к посадке, без мгновенного скачка в ноль.
            Vector3 currentPos = Vector3.Lerp(_dockStartPos, targetInsidePos, smoothT)
                               + _dockStartVelocity * (_dockDuration * t * (1f - t) * (1f - t));

            // Ориентация входа сохраняется без резких доворотов камеры.
            if (_shipRb != null)
            {
                _shipRb.linearVelocity = Vector3.zero;
                _shipRb.angularVelocity = Vector3.zero;
                _shipRb.MovePosition(currentPos);
                _shipRb.MoveRotation(_dockStartRot);
            }
            ship.transform.SetPositionAndRotation(currentPos, _dockStartRot);

            // ПОСТЕПЕННАЯ ЗАЛИВКА СВЕТОМ ВСЕГО ЭКРАНА В VR:
            // От 0 до 85% пути свет плавно заливает экран до 100% белого
            float lightAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.85f));
            SetVRFadeAlpha(lightAlpha);

            // Под белой заливкой скрываем кабину, но результат показываем только после полной остановки.
            if (t >= 0.85f && !_cockpitHidden)
            {
                _cockpitHidden = true;
                SetCockpitVisible(false);
            }

            if (t >= 1f && !_dockingComplete)
            {
                _dockingComplete = true;
                CompleteMission(true);
                SetVRFadeAlpha(1f);
            }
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

            // Снимаем показания до ремонта или уничтожения, чтобы результат отражал фактический полёт.
            float hull = _damage != null ? _damage.Hull : 100f;
            float stability = ReactorStability;
            State = success ? MissionState.Docked : MissionState.Failed;
            MissionStatusText = success ? "РЕАКТОР ДОСТАВЛЕН! СТЫКОВКА УСПЕШНА" : failureReason;

            if (success)
            {
                if (_damage != null) _damage.Repair(100f);
                if (EngineAudio.Instance != null) EngineAudio.Instance.PlayRing();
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
            SetVRFadeAlpha(0f);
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

                // Привязка вращающегося экваториального пояса
                var beltT = model.transform.Find("Anomaly_Belt");
                if (beltT != null) _rotatingRing = beltT;

                // Посадочная площадка в глубине ангара
                var padT = model.transform.Find("Hangar_Interior");
                if (padT != null) _landingPad = padT;

                // Настройка тёмных металлических материалов (без слепящего засвета)
                SetupAnomalyMaterials(model);

                // Ориентируем _hangarEntrance СТРОГО по реальному центру кольца Anomaly_Portal и внутрь станции!
                var portalMesh = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Portal");
                if (portalMesh != null)
                {
                    var pr = portalMesh.GetComponent<Renderer>();
                    Vector3 portalWorldPos = pr != null ? pr.bounds.center : portalMesh.position;
                    Vector3 inward = (stationPos - portalWorldPos).normalized;
                    if (inward.sqrMagnitude > 0.01f)
                    {
                        portalGo.transform.SetPositionAndRotation(portalWorldPos, Quaternion.LookRotation(inward, Vector3.up));
                    }
                }
            }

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

            // Голографический 3D-маркер над Аномалией
            BuildHolographicWaypoint(_stationRoot.transform);

            // Очищаем астероиды в радиусе сферы Аномалии (350 м)
            ClearAsteroids(stationPos, 350f);
        }

        private void BuildStationInterior(Transform stationRoot, Transform entrance)
        {
            // Внутренняя оболочка сферы (Cull Front — видна только изнутри, не закрывает вход снаружи)
            var inner = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            inner.name = "Station_Inner_Shell";
            StripCollider(inner);
            inner.transform.SetParent(stationRoot, false);
            inner.transform.localPosition = Vector3.zero;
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
                var r = inner.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Посадочные направляющие огни внутри ангара (от кольца вглубь)
            var matGuide = MakeEmitMat("MAT_Hangar_Strip", new Color(0.15f, 0.75f, 0.95f), 1.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = side < 0 ? "Hangar_Guide_L" : "Hangar_Guide_R";
                StripCollider(strip);
                strip.transform.SetParent(entrance, false);
                strip.transform.localPosition = new Vector3(side * 12f, -7f, 45f);
                strip.transform.localScale = new Vector3(0.45f, 0.35f, 80f);
                var sr = strip.GetComponent<Renderer>();
                sr.sharedMaterial = matGuide;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildApproachGateGuides(Transform entrance)
        {
            float[] distances = { -22f, -46f };
            float[] scales = { 1.05f, 1.25f };
            var subtleMat = MakeEmitMat("MAT_Gate_Subtle", new Color(0.18f, 0.85f, 1.0f), 1.4f);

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
            keyLight.intensity = 2.0f;

            // Мягкий холодный контровой свет с другой стороны сферы
            var rimLightGo = new GameObject("Station_Rim_Light");
            rimLightGo.transform.SetParent(root, false);
            rimLightGo.transform.localPosition = new Vector3(110f, -60f, 140f);
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.28f, 0.62f, 1.0f);
            rimLight.range = 400f;
            rimLight.intensity = 1.1f;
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
            var emitPortal = MakeEmitMat("MAT_Anomaly_Portal_Glow", new Color(0.18f, 0.85f, 1.0f), 1.6f);
            var emitGreen = MakeEmitMat("MAT_Anomaly_Green", new Color(0.15f, 0.90f, 0.35f), 1.8f);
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

            // 2. Ионные факелы двигателей станции (снизу/сзади сферы)
            var engGo = new GameObject("Anomaly_Engine_Plumes");
            engGo.transform.SetParent(stationRoot, false);
            engGo.transform.localPosition = new Vector3(0f, -95f, 45f);
            engGo.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);

            var eps = engGo.AddComponent<ParticleSystem>();
            var emain = eps.main;
            emain.simulationSpace = ParticleSystemSimulationSpace.Local;
            emain.startLifetime = 1.4f;
            emain.startSpeed = 42f;
            emain.startSize = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            emain.startColor = new Color(1.0f, 0.52f, 0.14f, 0.45f);
            emain.maxParticles = 120;

            var eem = eps.emission; eem.rateOverTime = 50f;
            var esh = eps.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 14f; esh.radius = 14f;
            var epsr = engGo.GetComponent<ParticleSystemRenderer>();
            if (pMat != null) epsr.sharedMaterial = pMat;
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
