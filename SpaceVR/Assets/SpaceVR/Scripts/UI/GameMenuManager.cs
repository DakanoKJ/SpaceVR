using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace SpaceVR
{
    /// <summary>
    /// Главное меню, экран настроек и экран окончания миссии (Debriefing Screen).
    /// • Работает в мировом пространстве (VR World Space Canvas) перед пилотом в кабине.
    /// • Изогнутая цилиндрическая геометрия для комфортного чтения в VR-шлеме.
    /// • Детерминированное управление выделением (без отката к первому пункту) с мышью, клавиатурой, геймпадом, MOZA и Thrustmaster.
    /// </summary>
    public partial class GameMenuManager : MonoBehaviour
    {
        public static GameMenuManager Instance { get; private set; }

        public ShipFlightController ship;

        [Header("Настройки")]
        public bool showMenuAtStart = true;
        public Key toggleKey = Key.Escape;
        [Tooltip("Автоматический возврат в главное меню после завершения сессии, с (0 — выкл)")]
        public float debriefAutoReturnSeconds = 10f;

        [Header("Запечённый префаб меню")]
        public GameObject menuCanvasPrefab;

        // Панели
        public enum MenuState { Hidden, MainMenu, Settings, MissionDebriefing, Initializing }
        public MenuState CurrentState { get; private set; } = MenuState.Hidden;
        public static bool IsMenuBlockingFlight => Instance != null && Instance.CurrentState != MenuState.Hidden;

        public int SelectedIndex => _navIndex;
        public float DebriefAutoReturnRemaining => CurrentState == MenuState.MissionDebriefing && _debriefReturnAt > 0f
            ? Mathf.Max(0f, _debriefReturnAt - Time.unscaledTime) : -1f;

        // Ссылки на системы игры
        private ThrustMasterInput _thrustmaster;
        private MozaShipInput _moza;
        private PlatformMotionCue _platform;
        private EngineAudio _audio;
        private CockpitLighting _lighting;
        private ReactorDeliveryMission _reactorMission;
        private RingCourse _ringCourse;
        private ShipDamage _damage;
        private IntroTransitionController _intro;

        // UI объекты
        private GameObject _canvasGo;
        private RectTransform _panelRoot;

        // Панели
        private GameObject _mainPanelGo;
        private GameObject _settingsPanelGo;
        private GameObject _debriefingPanelGo;
        private GameObject _initPanelGo;

        // Общая шапка и подвал
        private TextMeshProUGUI _topBarStatus;
        private TextMeshProUGUI _bottomHint;

        // Главное меню: карточка брифинга и динамическая кнопка продолжения
        private TextMeshProUGUI _briefingHeader;
        private TextMeshProUGUI _briefingBody;
        private TextMeshProUGUI _briefingMeta;
        private MenuButtonEntry _btnResumeEntry;

        // Детали Debriefing
        private TextMeshProUGUI _debriefTitle;
        private TextMeshProUGUI _debriefStats;
        private TextMeshProUGUI _debriefRank;
        private TextMeshProUGUI _debriefRankNote;
        private CurvedMenuImage _debriefBannerBg;

        // Детали настроек (кнопки)
        private MenuButtonEntry _btnInvertPitch;
        private MenuButtonEntry _btnInvertRoll;
        private MenuButtonEntry _btnInvertYaw;
        private MenuButtonEntry _btnSens;
        private MenuButtonEntry _btnDeadzone;
        private MenuButtonEntry _btn4DofInt;
        private MenuButtonEntry _btn4DofInvP;
        private MenuButtonEntry _btn4DofInvR;
        private MenuButtonEntry _btnAudioVol;
        private MenuButtonEntry _btnBrightness;
        private TextMeshProUGUI _txtLiveMonitor;

        // Панель инициализации
        private TextMeshProUGUI _initTitle;
        private TextMeshProUGUI _initSubtitle;
        private TextMeshProUGUI _initPercent;
        private TextMeshProUGUI _initLog;
        private CurvedMenuImage _initBarFill;

        // Палитра sci-fi HUD
        private readonly Color _colWhite = new Color(0.92f, 0.96f, 1.00f);
        private readonly Color _colMuted = new Color(0.72f, 0.80f, 0.88f);
        private readonly Color _colDim = new Color(0.48f, 0.66f, 0.78f);
        private readonly Color _colAccent = new Color(0.15f, 0.86f, 1.00f);
        private readonly Color _colAccentBright = new Color(0.28f, 0.94f, 1.00f);
        private readonly Color _colGreen = new Color(0.20f, 0.95f, 0.48f);
        private readonly Color _colWarn = new Color(1.00f, 0.68f, 0.16f);
        private readonly Color _colDanger = new Color(1.00f, 0.28f, 0.32f);
        private readonly Color _colBg = new Color(0.025f, 0.045f, 0.075f, 0.94f);
        private readonly Color _colCardBg = new Color(0.04f, 0.075f, 0.12f, 0.90f);
        private readonly Color _colBtnIdle = new Color(0.06f, 0.095f, 0.145f, 0.88f);
        private readonly Color _colBtnSel = new Color(0.08f, 0.34f, 0.48f, 0.96f);
        private readonly Color _colBtnFlash = new Color(0.16f, 0.66f, 0.82f, 0.98f);
        private readonly Color _colBtnDangerSel = new Color(0.42f, 0.10f, 0.13f, 0.96f);

        private TMP_FontAsset _tmpFont;

        private sealed class MenuButtonEntry
        {
            public Button button;
            public RectTransform rt;
            public CurvedMenuImage bg;
            public CurvedMenuImage accentBar;
            public CurvedMenuImage borderTop;
            public CurvedMenuImage borderBot;
            public TextMeshProUGUI label;
            public string baseLabel;
            public bool isDanger;
            public GameObject panel;
        }

        private sealed class MenuButtonPointerHandler : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler
        {
            public GameMenuManager owner;
            public Button button;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (owner != null && button != null) owner.SelectButton(button);
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (owner != null && button != null) owner.SelectButton(button);
            }
        }

        private enum ActiveGameMode { ReactorDelivery, RingCourse }
        private ActiveGameMode _activeMode = ActiveGameMode.ReactorDelivery;

        private readonly List<MenuButtonEntry> _allButtons = new List<MenuButtonEntry>();
        private readonly List<MenuButtonEntry> _navEntries = new List<MenuButtonEntry>();
        private int _navIndex = -1;
        private int _lastMainMenuIndex = 0;
        private int _submitFlashIndex = -1;
        private float _submitFlashUntil = -1f;
        private int _lastNavDirection;
        private float _nextNavTime;
        private float _nextHeaderRefresh;
        private float _debriefReturnAt = -1f;
        private float _menuInputUnlockAt = -1f;
        private bool _prevSubmit;
        private bool _prevCancel;

        private const float MenuScale = 0.0006f;
        private const float MenuDistance = 0.60f;
        private const float MenuCurveRadius = 0.60f;
        private const float MenuFollowSharpness = 7f;
        private Vector3 _canvasTargetPosition;
        private Quaternion _canvasTargetRotation;
        private bool _canvasPoseInitialized;
        private bool _snapCanvasPose = true;

        private void Awake()
        {
            Instance = this;
            _tmpFont = CockpitHUD.GetTMPFont();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            _thrustmaster = FindAnyObjectByType<ThrustMasterInput>();
            _moza = FindAnyObjectByType<MozaShipInput>();
            _platform = FindAnyObjectByType<PlatformMotionCue>();
            _audio = FindAnyObjectByType<EngineAudio>();
            _lighting = FindAnyObjectByType<CockpitLighting>();
            _reactorMission = FindAnyObjectByType<ReactorDeliveryMission>();
            _ringCourse = FindAnyObjectByType<RingCourse>();
            _damage = ship != null ? ship.GetComponent<ShipDamage>() : null;
            _intro = GetComponent<IntroTransitionController>() ?? gameObject.AddComponent<IntroTransitionController>();

            LoadSettings();
            BuildMenuUI();

            if (showMenuAtStart)
            {
                _intro.EnterBlackVoid();
                OpenMainMenu();
            }
            else
            {
                CloseAll();
            }
        }

        private void Update()
        {
            UpdateMenuInput();

            if (CurrentState == MenuState.Hidden) return;

            if (_submitFlashIndex >= 0 && Time.unscaledTime >= _submitFlashUntil)
            {
                _submitFlashIndex = -1;
                RefreshButtonVisuals();
            }

            if (Time.unscaledTime >= _nextHeaderRefresh)
            {
                _nextHeaderRefresh = Time.unscaledTime + 0.25f;
                UpdateTopBarStatus();
                if (CurrentState == MenuState.MainMenu) UpdateMainBriefingCard();
            }

            if (CurrentState == MenuState.Settings && _txtLiveMonitor != null)
                UpdateLiveMonitor();

            if (CurrentState == MenuState.MissionDebriefing && _debriefReturnAt > 0f)
            {
                UpdateDebriefCountdownHint();
                if (Time.unscaledTime >= _debriefReturnAt)
                {
                    _debriefReturnAt = -1f;
                    OpenMainMenu();
                }
            }
        }

        private void LateUpdate()
        {
            UpdateCanvasFollow();
        }

        private void UpdateMenuInput()
        {
            if (CurrentState == MenuState.Initializing) return;

            var kb = Keyboard.current;
            var gp = Gamepad.current;

            bool cancelHeld = kb != null && kb[toggleKey].wasPressedThisFrame;
            cancelHeld |= gp != null && gp.buttonEast.wasPressedThisFrame;
            cancelHeld |= _moza != null && _moza.WasPressed("BTN_East");
            cancelHeld |= _thrustmaster != null && CurrentState != MenuState.Hidden && _thrustmaster.RebootPressed;
            bool cancelPressed = cancelHeld && !_prevCancel;
            _prevCancel = cancelHeld;

            if (CurrentState != MenuState.Hidden && Time.unscaledTime < _menuInputUnlockAt)
            {
                bool lockSubmit = kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed);
                lockSubmit |= gp != null && gp.buttonSouth.isPressed;
                lockSubmit |= _moza != null && _moza.IsPressed("BTN_South");
                lockSubmit |= _thrustmaster != null && _thrustmaster.Boost;
                _prevSubmit = lockSubmit;
                _lastNavDirection = 0;
                return;
            }

            if (cancelPressed)
            {
                HandleCancel();
                _prevSubmit = true; // не активировать кнопку в том же кадре, что и Cancel
                return;
            }

            bool restartPressed = CurrentState == MenuState.MissionDebriefing &&
                ((kb != null && kb.rKey.wasPressedThisFrame) ||
                 (gp != null && gp.buttonNorth.wasPressedThisFrame) ||
                 (_moza != null && _moza.WasPressed("BTN_Restart")));
            if (restartPressed)
            {
                RestartCurrentMission();
                return;
            }

            if (CurrentState != MenuState.Hidden)
            {
                int direction = ReadMenuDirection(kb, gp);
                bool changedDirection = direction != _lastNavDirection;
                if (direction != 0 && (changedDirection || Time.unscaledTime >= _nextNavTime))
                {
                    MoveSelection(direction);
                    _nextNavTime = Time.unscaledTime + (changedDirection ? 0.32f : 0.14f);
                }
                _lastNavDirection = direction;

                bool submitHeld = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
                submitHeld |= gp != null && gp.buttonSouth.wasPressedThisFrame;
                submitHeld |= _moza != null && _moza.IsPressed("BTN_South");
                submitHeld |= _thrustmaster != null && _thrustmaster.Boost;
                bool submitPressed = submitHeld && !_prevSubmit;
                _prevSubmit = submitHeld;
                if (submitPressed) TriggerSubmitSelection();
            }
            else
            {
                _lastNavDirection = 0;
                _prevSubmit = false;
            }
        }

        private int ReadMenuDirection(Keyboard kb, Gamepad gp)
        {
            bool previous = kb != null && (kb.upArrowKey.isPressed || kb.leftArrowKey.isPressed || kb.wKey.isPressed || kb.aKey.isPressed);
            bool next = kb != null && (kb.downArrowKey.isPressed || kb.rightArrowKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed);
            if (gp != null)
            {
                Vector2 move = gp.leftStick.ReadValue();
                Vector2 dpad = gp.dpad.ReadValue();
                previous |= move.y > 0.6f || move.x < -0.6f || dpad.y > 0.5f || dpad.x < -0.5f;
                next |= move.y < -0.6f || move.x > 0.6f || dpad.y < -0.5f || dpad.x > 0.5f;
            }
            if (_moza != null)
            {
                previous |= _moza.IsPressed("HAT_Up") || _moza.IsPressed("HAT_Left");
                next |= _moza.IsPressed("HAT_Down") || _moza.IsPressed("HAT_Right");
            }
            if (_thrustmaster != null)
            {
                Vector2 move = _thrustmaster.MenuAxes;
                previous |= move.y > 0.6f || move.x < -0.6f;
                next |= move.y < -0.6f || move.x > 0.6f;
            }
            return previous == next ? 0 : previous ? -1 : 1;
        }

        private void HandleCancel()
        {
            if (_audio != null) _audio.PlayUiBack();
            switch (CurrentState)
            {
                case MenuState.Hidden:
                    OpenMainMenu();
                    break;
                case MenuState.Settings:
                case MenuState.MissionDebriefing:
                    OpenMainMenu();
                    break;
                case MenuState.MainMenu:
                    ResumeOrRestart();
                    break;
            }
        }

        // =========================================================================
        // ПЕРЕКЛЮЧЕНИЕ СОСТОЯНИЙ МЕНЮ
        // =========================================================================

        public void OpenMainMenu()
        {
            if (_canvasGo == null) BuildMenuUI();
            PositionCanvasInFrontOfPilot();

            bool fromDebrief = CurrentState == MenuState.MissionDebriefing;
            if (fromDebrief)
            {
                _lastMainMenuIndex = _activeMode == ActiveGameMode.RingCourse ? 1 : 0;
                _menuInputUnlockAt = Time.unscaledTime + 0.65f;
            }
            _debriefReturnAt = -1f;
            CurrentState = MenuState.MainMenu;
            SetCanvasActive(true);
            _mainPanelGo.SetActive(true);
            _settingsPanelGo.SetActive(false);
            _debriefingPanelGo.SetActive(false);
            if (_initPanelGo != null) _initPanelGo.SetActive(false);
            Time.timeScale = 0f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (_reactorMission != null && (_intro == null || _intro.IsCompleted || _intro.State == IntroTransitionController.IntroState.Inactive))
                _reactorMission.SetCockpitVisible(true);

            UpdateResumeButtonText();
            _submitFlashIndex = -1;
            ConfigureNavigation(_mainPanelGo, _lastMainMenuIndex);
            UpdateTopBarStatus();
            UpdateMainBriefingCard();
            if (_bottomHint != null)
                _bottomHint.text = "▲▼ НАВИГАЦИЯ   •   A / ENTER / КУРОК — ВЫБОР   •   B / ESC — В ПОЛЁТ";
        }

        public void OpenSettings()
        {
            if (CurrentState == MenuState.MainMenu && _navIndex >= 0)
                _lastMainMenuIndex = _navIndex;

            _debriefReturnAt = -1f;
            CurrentState = MenuState.Settings;
            _mainPanelGo.SetActive(false);
            _settingsPanelGo.SetActive(true);
            _debriefingPanelGo.SetActive(false);
            if (_initPanelGo != null) _initPanelGo.SetActive(false);
            _submitFlashIndex = -1;
            UpdateSettingsLabels();
            ConfigureNavigation(_settingsPanelGo, 0);
            UpdateTopBarStatus();
            if (_bottomHint != null)
                _bottomHint.text = "▲▼ ВЫБОР ПАРАМЕТРА   •   A / ENTER / КЛИК — ИЗМЕНИТЬ   •   B / ESC — В МЕНЮ";
        }

        public void ShowDebriefing(bool success, float elapsed, float stability, float hull, float maxSpeed, string failureReason = null, int collectedBeacons = 0, int totalBeacons = 0)
        {
            if (_canvasGo == null) BuildMenuUI();
            PositionCanvasInFrontOfPilot();

            CurrentState = MenuState.MissionDebriefing;
            Time.timeScale = 0f;
            SetCanvasActive(true);
            _mainPanelGo.SetActive(false);
            _settingsPanelGo.SetActive(false);
            _debriefingPanelGo.SetActive(true);
            if (_initPanelGo != null) _initPanelGo.SetActive(false);

            _debriefTitle.text = success
                ? "<color=#32FF7A>● МИССИЯ ВЫПОЛНЕНА ●</color>\n<size=20><color=#CDE8F5>ДАННЫЕ СОБРАНЫ И ДОСТАВЛЕНЫ НА СТАНЦИЮ</color></size>"
                : $"<color=#FF4D55>▲ МИССИЯ ПРОВАЛЕНА ▲</color>\n<size=20><color=#F5CACA>{failureReason ?? "КОРАБЛЬ ПОТЕРЯН"}</color></size>";

            if (_debriefBannerBg != null)
            {
                _debriefBannerBg.color = success
                    ? new Color(0.06f, 0.24f, 0.16f, 0.90f)
                    : new Color(0.28f, 0.06f, 0.08f, 0.90f);
                _debriefBannerBg.SetVerticesDirty();
            }

            string rank;
            string rankNote;
            Color rankCol;
            if (!success) { rank = "F"; rankCol = _colDanger; rankNote = "ПОТЕРЯ БОРТА"; }
            else if (stability > 70f && elapsed < 210f) { rank = "S"; rankCol = _colAccentBright; rankNote = "ЭЛИТНЫЙ КУРЬЕР"; }
            else if (stability > 50f) { rank = "A"; rankCol = _colGreen; rankNote = "ОТЛИЧНЫЙ РЕЙС"; }
            else if (stability > 25f) { rank = "B"; rankCol = _colWarn; rankNote = "УСПЕШНАЯ ДОСТАВКА"; }
            else { rank = "C"; rankCol = _colWhite; rankNote = "НА ПРЕДЕЛЕ"; }

            _debriefRank.text = $"<size=18><color=#8CB6CC>ИТОГОВЫЙ РАНГ</color></size>\n<size=78><color=#{ColorUtility.ToHtmlStringRGB(rankCol)}><b>[{rank}]</b></color></size>";
            if (_debriefRankNote != null)
            {
                _debriefRankNote.text = rankNote;
                _debriefRankNote.color = rankCol;
            }

            int m = (int)(elapsed / 60);
            float s = elapsed % 60;
            string beaconRow = totalBeacons > 0 ? $"МАЯКИ ДАННЫХ       <b><color=#26D6FF>{collectedBeacons}/{totalBeacons}</color></b>\n" : "";
            _debriefStats.text =
                beaconRow +
                $"ВРЕМЯ ДОСТАВКИ     <b>{m:00}:{s:00.0}</b>\n" +
                $"ПРОЧНОСТЬ КОРПУСА  <b>{hull:0}%</b>\n" +
                $"МАКС. СКОРОСТЬ     <b>{maxSpeed:0} м/с</b>";

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            _submitFlashIndex = -1;
            _menuInputUnlockAt = Time.unscaledTime + 0.65f;
            _debriefReturnAt = debriefAutoReturnSeconds > 0f ? Time.unscaledTime + debriefAutoReturnSeconds : -1f;
            ConfigureNavigation(_debriefingPanelGo, 0);
            UpdateTopBarStatus();
            UpdateDebriefCountdownHint();
        }

        private void UpdateDebriefCountdownHint()
        {
            if (_bottomHint == null) return;
            if (_debriefReturnAt > 0f)
            {
                int sec = Mathf.CeilToInt(Mathf.Max(0f, _debriefReturnAt - Time.unscaledTime));
                _bottomHint.text = $"R / A / ENTER — ПОВТОРИТЬ   •   B / ESC — МЕНЮ   •   АВТОВОЗВРАТ: {sec} С";
            }
            else
            {
                _bottomHint.text = "R / A / ENTER — ПОВТОРИТЬ   •   B / ESC — ГЛАВНОЕ МЕНЮ";
            }
        }

        public void CloseAll()
        {
            _debriefReturnAt = -1f;
            CurrentState = MenuState.Hidden;
            SetCanvasActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Time.timeScale = 1f;
        }

        public void ResumeOrRestart()
        {
            if (_intro != null && _intro.IsInBlackVoid)
            {
                StartReactorMission();
                return;
            }
            bool completed = _reactorMission != null && _reactorMission.enabled &&
                (_reactorMission.State == ReactorDeliveryMission.MissionState.Docked ||
                 _reactorMission.State == ReactorDeliveryMission.MissionState.Failed);
            if (completed) StartReactorMission();
            else CloseAll();
        }

        public void StartReactorMission()
        {
            _activeMode = ActiveGameMode.ReactorDelivery;
            if (_intro != null && _intro.IsInBlackVoid)
            {
                BeginModeInitialization("РЕЖИМ: ДОСТАВКА ДАННЫХ НА «ОРИОН-7»", StartReactorMissionImmediate);
                return;
            }
            StartReactorMissionImmediate();
        }

        private void StartReactorMissionImmediate()
        {
            _activeMode = ActiveGameMode.ReactorDelivery;
            CloseAll();
            if (_ringCourse == null) _ringCourse = FindAnyObjectByType<RingCourse>(FindObjectsInactive.Include);
            if (_ringCourse != null) _ringCourse.enabled = false;
            if (_reactorMission == null) _reactorMission = FindAnyObjectByType<ReactorDeliveryMission>(FindObjectsInactive.Include);
            if (_reactorMission != null)
            {
                _reactorMission.enabled = true;
                _reactorMission.ResetMission();
            }
            else if (ship != null)
            {
                var dmg = ship.GetComponent<ShipDamage>();
                if (dmg != null) dmg.Respawn();
                else ship.ResetToSpawn();
                ship.enabled = true;
            }
        }

        public void StartRingCourse()
        {
            _activeMode = ActiveGameMode.RingCourse;
            if (_intro != null && _intro.IsInBlackVoid)
            {
                BeginModeInitialization("РЕЖИМ: ТРЕНИРОВКА — КОЛЬЦА", StartRingCourseImmediate);
                return;
            }
            StartRingCourseImmediate();
        }

        private void StartRingCourseImmediate()
        {
            _activeMode = ActiveGameMode.RingCourse;
            CloseAll();
            if (_reactorMission == null) _reactorMission = FindAnyObjectByType<ReactorDeliveryMission>(FindObjectsInactive.Include);
            if (_reactorMission != null)
                _reactorMission.StopMission();
            if (_ringCourse == null) _ringCourse = FindAnyObjectByType<RingCourse>(FindObjectsInactive.Include);
            if (_ringCourse != null) _ringCourse.enabled = false;
            if (ship != null)
            {
                var dmg = ship.GetComponent<ShipDamage>();
                if (dmg != null)
                {
                    dmg.autoRespawn = true;
                    dmg.Respawn();
                }
                else ship.ResetToSpawn();
                ship.enabled = true;
            }
            if (_ringCourse != null)
            {
                _ringCourse.enabled = true;
                _ringCourse.Build(ship.transform.position, ship.ForwardWorld);
            }
        }

        private void BeginModeInitialization(string modeLabel, System.Action onComplete)
        {
            if (_canvasGo == null) BuildMenuUI();
            _debriefReturnAt = -1f;
            CurrentState = MenuState.Initializing;
            SetCanvasActive(true);
            _mainPanelGo.SetActive(false);
            _settingsPanelGo.SetActive(false);
            _debriefingPanelGo.SetActive(false);
            if (_initPanelGo != null) _initPanelGo.SetActive(true);
            if (_initSubtitle != null) _initSubtitle.text = modeLabel;
            if (_bottomHint != null) _bottomHint.text = "ИДЁТ ИНИЦИАЛИЗАЦИЯ СИСТЕМ КОРАБЛЯ...";
            UpdateInitPanelVisuals(0f, "КАЛИБРОВКА VR-ОПТИКИ И СЕНСОРОВ", 0);

            _intro.BeginInitialization(modeLabel, onComplete, UpdateInitPanelVisuals);
        }

        private void UpdateInitPanelVisuals(float progress01, string stageText, int stageIdx)
        {
            if (_initPercent != null)
                _initPercent.text = $"<b>{Mathf.RoundToInt(progress01 * 100f)}%</b>";

            if (_initBarFill != null)
            {
                var rt = _initBarFill.rectTransform;
                rt.sizeDelta = new Vector2(Mathf.Lerp(8f, 680f, progress01), rt.sizeDelta.y);
                _initBarFill.color = Color.Lerp(_colAccent, _colWhite, progress01 * 0.85f);
                _initBarFill.SetVerticesDirty();
            }

            if (_initLog != null)
            {
                string[] rows =
                {
                    "КАЛИБРОВКА VR-ОПТИКИ И СЕНСОРОВ",
                    "ЗАПУСК РЕАКТОРА И СИЛОВОЙ УСТАНОВКИ",
                    "АКТИВАЦИЯ MFD И ГОЛОГРАФИЧЕСКОГО HUD",
                    "МАТЕРИАЛИЗАЦИЯ КАБИНЫ КОРАБЛЯ"
                };
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < rows.Length; i++)
                {
                    if (i < stageIdx || (progress01 >= 0.999f && i == stageIdx))
                        sb.AppendLine($"<color=#32FF7A>[OK]</color> <color=#EAF6FF>{rows[i]}</color>");
                    else if (i == stageIdx)
                        sb.AppendLine($"<color=#26D6FF>►</color> <b>{rows[i]}</b>");
                    else
                        sb.AppendLine($"<color=#526D82>· {rows[i]}</color>");
                }
                _initLog.text = sb.ToString().TrimEnd();
            }
        }

        public void RestartCurrentMission()
        {
            if (_activeMode == ActiveGameMode.RingCourse)
            {
                StartRingCourse();
            }
            else
            {
                StartReactorMission();
            }
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void PositionCanvasInFrontOfPilot()
        {
            if (_canvasGo == null) BuildMenuUI();
            if (_canvasGo == null) return;

            // Меню живёт в мировом пространстве и не привязано жёстко к кабине или камере.
            _canvasGo.transform.SetParent(null, false);
            _canvasGo.transform.localScale = Vector3.one * MenuScale;
            var canvas = _canvasGo.GetComponent<Canvas>();
            if (canvas != null) canvas.worldCamera = Camera.main;
            _snapCanvasPose = true;
            UpdateCanvasFollow();
        }

        private void UpdateCanvasFollow()
        {
            if (_canvasGo == null) return;

            var cam = Camera.main;
            Transform view = cam != null ? cam.transform : null;
            if (view == null && ship != null)
                view = CockpitControlsAnimator.FindDeep(ship.transform, "PILOT_EyePoint");
            if (view == null && ship != null) view = ship.transform;
            if (view == null) return;

            Vector3 menuOffset = new Vector3(0f, -0.05f, MenuDistance);
            _canvasTargetPosition = view.position + view.rotation * menuOffset;
            _canvasTargetRotation = view.rotation;
            if (cam != null)
            {
                var canvas = _canvasGo.GetComponent<Canvas>();
                if (canvas != null) canvas.worldCamera = cam;
            }

            if (!_canvasPoseInitialized || _snapCanvasPose)
            {
                _canvasGo.transform.SetPositionAndRotation(_canvasTargetPosition, _canvasTargetRotation);
                _canvasPoseInitialized = true;
                _snapCanvasPose = false;
                return;
            }

            float blend = 1f - Mathf.Exp(-MenuFollowSharpness * Time.unscaledDeltaTime);
            Quaternion smoothRotation = Quaternion.Slerp(_canvasGo.transform.rotation, _canvasTargetRotation, blend);
            Vector3 smoothPosition = view.position + smoothRotation * menuOffset;
            _canvasGo.transform.SetPositionAndRotation(smoothPosition, smoothRotation);
        }

        private void SetCanvasActive(bool on)
        {
            if (_canvasGo != null) _canvasGo.SetActive(on);
        }

        // =========================================================================
        // НАВИГАЦИЯ И ВЫДЕЛЕНИЕ КНОПОК (БЕЗ ОТКАТА К ПЕРВОМУ ПУНКТУ)
        // =========================================================================

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("SpaceVR_EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = go.GetComponent<InputSystemUIInputModule>();
            module.move = null;
            module.submit = null;
            module.cancel = null;
        }

        private void ConfigureNavigation(GameObject panel, int preferredIndex)
        {
            _navEntries.Clear();
            _navIndex = -1;
            _lastNavDirection = 0;
            _prevSubmit = true;
            if (panel == null) return;

            foreach (var entry in _allButtons)
            {
                if (entry.panel == panel && entry.button != null && entry.button.gameObject.activeInHierarchy && entry.button.interactable)
                    _navEntries.Add(entry);
            }
            if (_navEntries.Count == 0) return;

            _navIndex = Mathf.Clamp(preferredIndex, 0, _navEntries.Count - 1);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_navEntries[_navIndex].button.gameObject);
            RefreshButtonVisuals();
        }

        public void SelectIndex(int index)
        {
            if (_navEntries.Count == 0) return;
            _navIndex = ((index % _navEntries.Count) + _navEntries.Count) % _navEntries.Count;
            if (CurrentState == MenuState.MainMenu) _lastMainMenuIndex = _navIndex;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_navEntries[_navIndex].button.gameObject);
            RefreshButtonVisuals();
            if (CurrentState == MenuState.MainMenu) UpdateMainBriefingCard();
        }

        internal void SelectButton(Button button)
        {
            if (button == null) return;
            for (int i = 0; i < _navEntries.Count; i++)
            {
                if (_navEntries[i].button == button)
                {
                    if (_navIndex != i)
                    {
                        _navIndex = i;
                        if (CurrentState == MenuState.MainMenu) _lastMainMenuIndex = _navIndex;
                        if (EventSystem.current != null)
                            EventSystem.current.SetSelectedGameObject(button.gameObject);
                        RefreshButtonVisuals();
                        if (CurrentState == MenuState.MainMenu) UpdateMainBriefingCard();
                    }
                    return;
                }
            }
        }

        private void MoveSelection(int direction)
        {
            if (_navEntries.Count == 0) return;
            SelectIndex(_navIndex + direction);
            if (_audio != null) _audio.PlayUiMove();
        }

        public void TriggerSubmitSelection()
        {
            if (_navIndex < 0 || _navIndex >= _navEntries.Count) return;
            int clickedIndex = _navIndex;
            MenuState stateBefore = CurrentState;
            _navEntries[clickedIndex].button.onClick.Invoke();
            if (CurrentState == stateBefore && clickedIndex < _navEntries.Count)
            {
                _navIndex = clickedIndex;
                _submitFlashIndex = clickedIndex;
                _submitFlashUntil = Time.unscaledTime + 0.18f;
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(_navEntries[clickedIndex].button.gameObject);
                RefreshButtonVisuals();
            }
        }

        private void RefreshButtonVisuals()
        {
            bool flashing = _submitFlashIndex >= 0 && Time.unscaledTime < _submitFlashUntil;
            for (int i = 0; i < _navEntries.Count; i++)
            {
                var e = _navEntries[i];
                bool selected = i == _navIndex;
                bool isFlash = flashing && i == _submitFlashIndex;

                Color bgCol = isFlash
                    ? (e.isDanger ? _colDanger : _colBtnFlash)
                    : selected
                        ? (e.isDanger ? _colBtnDangerSel : _colBtnSel)
                        : _colBtnIdle;

                Color accentCol = e.isDanger
                    ? (selected ? _colDanger : new Color(_colDanger.r, _colDanger.g, _colDanger.b, 0.35f))
                    : (selected ? _colAccentBright : new Color(_colAccent.r, _colAccent.g, _colAccent.b, 0.25f));

                Color borderCol = e.isDanger
                    ? (selected ? _colDanger : new Color(_colDanger.r, _colDanger.g, _colDanger.b, 0.22f))
                    : (selected ? _colAccentBright : new Color(_colAccent.r, _colAccent.g, _colAccent.b, 0.18f));

                if (e.bg != null) { e.bg.color = bgCol; e.bg.SetVerticesDirty(); }
                if (e.accentBar != null) { e.accentBar.color = accentCol; e.accentBar.SetVerticesDirty(); }
                if (e.borderTop != null) { e.borderTop.color = borderCol; e.borderTop.SetVerticesDirty(); }
                if (e.borderBot != null) { e.borderBot.color = borderCol; e.borderBot.SetVerticesDirty(); }

                if (e.rt != null)
                {
                    e.rt.localScale = selected ? new Vector3(1.025f, 1.025f, 1f) : Vector3.one;
                }
                if (e.label != null)
                {
                    e.label.text = selected ? $"<color=#38E8FF>►</color> <b>{e.baseLabel}</b>" : e.baseLabel;
                    e.label.color = selected ? _colWhite : _colMuted;
                    e.label.havePropertiesChanged = true;
                    e.label.SetVerticesDirty();
                }
            }
        }

    }
}
