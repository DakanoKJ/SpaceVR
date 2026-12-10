using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;

namespace SpaceVR
{
    public partial class GameMenuManager
    {
        // =========================================================================
        // СОЗДАНИЕ ГОЛОГРАФИЧЕСКОГО UI (VR WORLD SPACE CANVAS)
        // =========================================================================

        private void BuildMenuUI()
        {
            if (_canvasGo != null) Destroy(_canvasGo);
            _allButtons.Clear();
            _navEntries.Clear();
            EnsureEventSystem();

            VRMenuBindings bindings;
            if (menuCanvasPrefab != null)
            {
                _canvasGo = Instantiate(menuCanvasPrefab);
                _canvasGo.name = "SpaceVR_Menu_Canvas";
                bindings = _canvasGo.GetComponent<VRMenuBindings>();
                if (bindings == null)
                {
                    Destroy(_canvasGo);
                    _canvasGo = new GameObject("SpaceVR_Menu_Canvas");
                    bindings = BuildMenuHierarchyInto(_canvasGo);
                }
            }
            else
            {
                _canvasGo = new GameObject("SpaceVR_Menu_Canvas");
                bindings = BuildMenuHierarchyInto(_canvasGo);
            }

            _canvasPoseInitialized = false;
            BindFromVRMenuBindings(bindings);
            IntroTransitionController.SetLayerRecursively(_canvasGo, IntroTransitionController.IntroUiLayer);
            PositionCanvasInFrontOfPilot();
        }

        /// <summary>
        /// Строит иерархию изогнутого VR-меню внутри переданного GameObject и заполняет VRMenuBindings.
        /// Используется как в Edit Mode для запекания VR_MenuCanvas.prefab, так и в рантайме как фолбэк.
        /// </summary>
        public VRMenuBindings BuildMenuHierarchyInto(GameObject existingCanvasGo)
        {
            if (_tmpFont == null) _tmpFont = CockpitHUD.GetTMPFont();
            _allButtons.Clear();

            var bindings = existingCanvasGo.GetComponent<VRMenuBindings>();
            if (bindings == null) bindings = existingCanvasGo.AddComponent<VRMenuBindings>();
            bindings.buttons.Clear();

            var canvas = existingCanvasGo.GetComponent<Canvas>();
            if (canvas == null) canvas = existingCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 3000;
            canvas.worldCamera = Camera.main;
            if (existingCanvasGo.GetComponent<GraphicRaycaster>() == null)
                existingCanvasGo.AddComponent<GraphicRaycaster>();

            var rt = existingCanvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(900f, 620f);
            rt.localScale = Vector3.one * MenuScale;
            _panelRoot = rt;
            bindings.panelRoot = rt;

            // Общая стеклянная панель с изогнутой рамкой
            CreateImage("Menu_Background", _panelRoot, Vector2.zero, new Vector2(900f, 620f), _colBg);
            CreateImage("Frame_TopGlow", _panelRoot, new Vector2(0f, 308f), new Vector2(900f, 4f), _colAccent);
            CreateImage("Frame_BotGlow", _panelRoot, new Vector2(0f, -308f), new Vector2(900f, 4f), _colAccent);

            // Общая верхняя полоса и нижний футер с подсказками
            CreateImage("TopBar_Bg", _panelRoot, new Vector2(0f, 278f), new Vector2(860f, 42f), new Color(0.03f, 0.08f, 0.14f, 0.9f));
            CreateText("TopBar_Brand", _panelRoot, new Vector2(-215f, 278f), new Vector2(400f, 36f),
                "<b><color=#26D6FF>SPACE VR</color></b>  <color=#789BB2>//  ORION-7</color>", 20, TextAnchor.MiddleLeft, _colWhite);
            _topBarStatus = CreateText("TopBar_Status", _panelRoot, new Vector2(195f, 278f), new Vector2(440f, 36f),
                "ВВОД: KEYBOARD", 16, TextAnchor.MiddleRight, _colMuted);
            bindings.topBarStatus = _topBarStatus;

            CreateImage("Footer_Bg", _panelRoot, new Vector2(0f, -280f), new Vector2(860f, 36f), new Color(0.03f, 0.07f, 0.12f, 0.88f));
            _bottomHint = CreateText("Footer_Hint", _panelRoot, new Vector2(0f, -280f), new Vector2(840f, 32f),
                "▲▼ НАВИГАЦИЯ   •   A / ENTER / КУРОК — ВЫБОР   •   B / ESC — НАЗАД", 15, TextAnchor.MiddleCenter, _colDim);
            bindings.bottomHint = _bottomHint;

            BuildMainMenuPanel(bindings);
            BuildSettingsPanel(bindings);
            BuildDebriefingPanel(bindings);
            BuildInitPanel(bindings);

            _mainPanelGo.SetActive(true);
            _settingsPanelGo.SetActive(false);
            _debriefingPanelGo.SetActive(false);
            _initPanelGo.SetActive(false);
            return bindings;
        }

        private void BindFromVRMenuBindings(VRMenuBindings b)
        {
            _panelRoot = b.panelRoot;
            _mainPanelGo = b.mainPanelGo;
            _settingsPanelGo = b.settingsPanelGo;
            _debriefingPanelGo = b.debriefingPanelGo;
            _initPanelGo = b.initPanelGo;
            _topBarStatus = b.topBarStatus;
            _bottomHint = b.bottomHint;
            _briefingHeader = b.briefingHeader;
            _briefingBody = b.briefingBody;
            _briefingMeta = b.briefingMeta;
            _debriefTitle = b.debriefTitle;
            _debriefStats = b.debriefStats;
            _debriefRank = b.debriefRank;
            _debriefRankNote = b.debriefRankNote;
            _debriefBannerBg = b.debriefBannerBg;
            _txtLiveMonitor = b.txtLiveMonitor;
            _initTitle = b.initTitle;
            _initSubtitle = b.initSubtitle;
            _initPercent = b.initPercent;
            _initLog = b.initLog;
            _initBarFill = b.initBarFill;

            if (_initPanelGo == null && _panelRoot != null)
            {
                BuildInitPanel(b);
                _initPanelGo.SetActive(false);
            }

            _allButtons.Clear();
            _btnResumeEntry = null;
            _btnInvertPitch = _btnInvertRoll = _btnInvertYaw = _btnSens = _btnDeadzone = null;
            _btn4DofInt = _btn4DofInvP = _btn4DofInvR = _btnAudioVol = _btnBrightness = null;

            foreach (var slot in b.buttons)
            {
                if (slot.button == null) continue;
                var entry = new MenuButtonEntry
                {
                    button = slot.button,
                    rt = slot.rt,
                    bg = slot.bg,
                    accentBar = slot.accentBar,
                    borderTop = slot.borderTop,
                    borderBot = slot.borderBot,
                    label = slot.label,
                    baseLabel = slot.baseLabel,
                    isDanger = slot.isDanger,
                    panel = slot.panel
                };
                _allButtons.Add(entry);

                var ptr = slot.button.GetComponent<MenuButtonPointerHandler>();
                if (ptr == null) ptr = slot.button.gameObject.AddComponent<MenuButtonPointerHandler>();
                ptr.owner = this;
                ptr.button = slot.button;

                slot.button.onClick.RemoveAllListeners();
                var capturedBtn = slot.button;
                slot.button.onClick.AddListener(() =>
                {
                    if (_audio != null) _audio.PlayUiClick();
                    SelectButton(capturedBtn);
                });
                var action = ResolveButtonAction(slot.id, entry);
                if (action != null) slot.button.onClick.AddListener(action);
            }
        }

        private UnityAction ResolveButtonAction(string id, MenuButtonEntry entry)
        {
            switch (id)
            {
                case "Btn_StartReactor": return StartReactorMission;
                case "Btn_StartRings": return StartRingCourse;
                case "Btn_Settings": return OpenSettings;
                case "Btn_Resume": _btnResumeEntry = entry; return ResumeOrRestart;
                case "Btn_Quit": return QuitGame;

                case "Btn_InvertPitch": _btnInvertPitch = entry; return ToggleInvertPitch;
                case "Btn_InvertRoll": _btnInvertRoll = entry; return ToggleInvertRoll;
                case "Btn_InvertYaw": _btnInvertYaw = entry; return ToggleInvertYaw;
                case "Btn_Sens": _btnSens = entry; return CycleSensitivity;
                case "Btn_Deadzone": _btnDeadzone = entry; return CycleDeadzone;

                case "Btn_4DofInt": _btn4DofInt = entry; return Cycle4DofIntensity;
                case "Btn_4DofInvP": _btn4DofInvP = entry; return Toggle4DofInvertPitch;
                case "Btn_4DofInvR": _btn4DofInvR = entry; return Toggle4DofInvertRoll;
                case "Btn_AudioVol": _btnAudioVol = entry; return CycleAudioVolume;
                case "Btn_Bright": _btnBrightness = entry; return CycleBrightness;

                case "Btn_Recenter": return RecenterVR;
                case "Btn_ResetCal": return ResetCalibrationDefaults;
                case "Btn_Back": return OpenMainMenu;

                case "Btn_Retry": return RestartCurrentMission;
                case "Btn_ToMenu": return OpenMainMenu;
                default: return null;
            }
        }

        private void BuildMainMenuPanel(VRMenuBindings bindings)
        {
            _mainPanelGo = CreateEmpty("Panel_MainMenu", _panelRoot);
            bindings.mainPanelGo = _mainPanelGo;
            var pRt = _mainPanelGo.GetComponent<RectTransform>();

            // Заголовок секции слева
            CreateText("Main_Title", pRt, new Vector2(-195f, 224f), new Vector2(450f, 40f),
                "<b>КОМАНДНЫЙ ТЕРМИНАЛ</b>", 24, TextAnchor.MiddleLeft, _colWhite);

            // Левая колонка: 5 кнопок с четким шагом
            CreateMenuButton(bindings, "Btn_StartReactor", pRt, _mainPanelGo, new Vector2(-195f, 152f), new Vector2(450f, 64f),
                "1. ДОСТАВКА ДАННЫХ", 20);

            CreateMenuButton(bindings, "Btn_StartRings", pRt, _mainPanelGo, new Vector2(-195f, 74f), new Vector2(450f, 64f),
                "2. ТРЕНИРОВКА: КОЛЬЦА", 20);

            CreateMenuButton(bindings, "Btn_Settings", pRt, _mainPanelGo, new Vector2(-195f, -4f), new Vector2(450f, 64f),
                "3. НАСТРОЙКИ И VR", 20);

            CreateMenuButton(bindings, "Btn_Resume", pRt, _mainPanelGo, new Vector2(-195f, -82f), new Vector2(450f, 64f),
                "4. ПРОДОЛЖИТЬ ПОЛЁТ (ESC)", 20);

            CreateMenuButton(bindings, "Btn_Quit", pRt, _mainPanelGo, new Vector2(-195f, -162f), new Vector2(450f, 58f),
                "5. ВЫХОД ИЗ СИМУЛЯТОРА", 19, true);

            // Правая колонка: динамическая карточка брифинга и телеметрии
            CreateImage("Briefing_Card", pRt, new Vector2(235f, 5f), new Vector2(370f, 412f), _colCardBg);
            CreateImage("Briefing_HeaderBg", pRt, new Vector2(235f, 182f), new Vector2(370f, 56f), new Color(0.06f, 0.16f, 0.26f, 0.92f));
            CreateImage("Briefing_Sep", pRt, new Vector2(235f, -92f), new Vector2(336f, 2f), new Color(_colAccent.r, _colAccent.g, _colAccent.b, 0.35f));

            _briefingHeader = CreateText("Briefing_Header", pRt, new Vector2(235f, 182f), new Vector2(340f, 48f),
                "ОПЕРАЦИЯ: ДОСТАВКА ДАННЫХ", 18, TextAnchor.MiddleLeft, _colAccentBright);
            _briefingBody = CreateText("Briefing_Body", pRt, new Vector2(235f, 34f), new Vector2(334f, 210f),
                "", 18, TextAnchor.UpperLeft, _colWhite);
            _briefingMeta = CreateText("Briefing_Meta", pRt, new Vector2(235f, -148f), new Vector2(334f, 88f),
                "", 16, TextAnchor.MiddleLeft, _colMuted);

            bindings.briefingHeader = _briefingHeader;
            bindings.briefingBody = _briefingBody;
            bindings.briefingMeta = _briefingMeta;
        }

        private void BuildSettingsPanel(VRMenuBindings bindings)
        {
            _settingsPanelGo = CreateEmpty("Panel_Settings", _panelRoot);
            bindings.settingsPanelGo = _settingsPanelGo;
            var pRt = _settingsPanelGo.GetComponent<RectTransform>();

            // Заголовки колонок с подложкой
            CreateImage("Set_CardL", pRt, new Vector2(-212f, 48f), new Vector2(414f, 362f), _colCardBg);
            CreateImage("Set_CardR", pRt, new Vector2(212f, 48f), new Vector2(414f, 362f), _colCardBg);

            CreateText("ColLeft", pRt, new Vector2(-212f, 206f), new Vector2(380f, 30f),
                "<color=#26D6FF><b>ШТУРВАЛ И УПРАВЛЕНИЕ</b></color>", 17, TextAnchor.MiddleCenter, _colAccent);
            CreateText("ColRight", pRt, new Vector2(212f, 206f), new Vector2(380f, 30f),
                "<color=#26D6FF><b>4DOF ПЛАТФОРМА И КАБИНА</b></color>", 17, TextAnchor.MiddleCenter, _colAccent);

            // Левая колонка (5 ровных кнопок)
            CreateMenuButton(bindings, "Btn_InvertPitch", pRt, _settingsPanelGo, new Vector2(-212f, 152f), new Vector2(386f, 46f),
                "ИНВ. ТАНГАЖА: ВЫКЛ", 17);
            CreateMenuButton(bindings, "Btn_InvertRoll", pRt, _settingsPanelGo, new Vector2(-212f, 96f), new Vector2(386f, 46f),
                "ИНВ. КРЕНА: ВЫКЛ", 17);
            CreateMenuButton(bindings, "Btn_InvertYaw", pRt, _settingsPanelGo, new Vector2(-212f, 40f), new Vector2(386f, 46f),
                "ИНВ. РЫСКАНИЯ: ВЫКЛ", 17);
            CreateMenuButton(bindings, "Btn_Sens", pRt, _settingsPanelGo, new Vector2(-212f, -16f), new Vector2(386f, 46f),
                "ЧУВСТВИТЕЛЬНОСТЬ: 1.0x", 17);
            CreateMenuButton(bindings, "Btn_Deadzone", pRt, _settingsPanelGo, new Vector2(-212f, -72f), new Vector2(386f, 46f),
                "МЁРТВАЯ ЗОНА: 0.04", 17);

            // Правая колонка (5 ровных кнопок)
            CreateMenuButton(bindings, "Btn_4DofInt", pRt, _settingsPanelGo, new Vector2(212f, 152f), new Vector2(386f, 46f),
                "4DOF КРЕСЛО: 70%", 17);
            CreateMenuButton(bindings, "Btn_4DofInvP", pRt, _settingsPanelGo, new Vector2(212f, 96f), new Vector2(386f, 46f),
                "4DOF ИНВ. ТАНГ: ВЫКЛ", 17);
            CreateMenuButton(bindings, "Btn_4DofInvR", pRt, _settingsPanelGo, new Vector2(212f, 40f), new Vector2(386f, 46f),
                "4DOF ИНВ. КРЕН: ВЫКЛ", 17);
            CreateMenuButton(bindings, "Btn_AudioVol", pRt, _settingsPanelGo, new Vector2(212f, -16f), new Vector2(386f, 46f),
                "ГРОМКОСТЬ ЗВУКА: 80%", 17);
            CreateMenuButton(bindings, "Btn_Bright", pRt, _settingsPanelGo, new Vector2(212f, -72f), new Vector2(386f, 46f),
                "ЯРКОСТЬ КАБИНЫ: 1.0x", 17);

            // Живой монитор осей
            CreateImage("MonitorBg", pRt, new Vector2(0f, -162f), new Vector2(838f, 42f), new Color(0.02f, 0.055f, 0.09f, 0.96f));
            _txtLiveMonitor = CreateText("LiveMonitor", pRt, new Vector2(0f, -162f), new Vector2(816f, 36f),
                "УСТРОЙСТВО: ---", 16, TextAnchor.MiddleCenter, _colWhite);
            bindings.txtLiveMonitor = _txtLiveMonitor;

            // Нижний ряд действий
            CreateMenuButton(bindings, "Btn_Recenter", pRt, _settingsPanelGo, new Vector2(-280f, -222f), new Vector2(262f, 50f),
                "ЦЕНТР VR", 18);
            CreateMenuButton(bindings, "Btn_ResetCal", pRt, _settingsPanelGo, new Vector2(0f, -222f), new Vector2(262f, 50f),
                "СБРОСИТЬ", 18);
            CreateMenuButton(bindings, "Btn_Back", pRt, _settingsPanelGo, new Vector2(280f, -222f), new Vector2(262f, 50f),
                "◀ НАЗАД", 18);
        }

        private void BuildDebriefingPanel(VRMenuBindings bindings)
        {
            _debriefingPanelGo = CreateEmpty("Panel_Debriefing", _panelRoot);
            bindings.debriefingPanelGo = _debriefingPanelGo;
            var pRt = _debriefingPanelGo.GetComponent<RectTransform>();

            _debriefBannerBg = CreateImage("Debrief_Banner", pRt, new Vector2(0f, 198f), new Vector2(838f, 84f), new Color(0.06f, 0.24f, 0.16f, 0.90f))
                .GetComponent<CurvedMenuImage>();
            _debriefTitle = CreateText("DebriefTitle", pRt, new Vector2(0f, 198f), new Vector2(800f, 76f),
                "● МИССИЯ ЗАВЕРШЕНА ●", 26, TextAnchor.MiddleCenter, _colWhite);

            CreateImage("Debrief_StatsCard", pRt, new Vector2(-132f, 22f), new Vector2(548f, 226f), _colCardBg);
            _debriefStats = CreateText("DebriefStats", pRt, new Vector2(-132f, 22f), new Vector2(496f, 196f),
                "Статистика...", 21, TextAnchor.MiddleLeft, _colWhite);

            CreateImage("Debrief_RankCard", pRt, new Vector2(290f, 22f), new Vector2(256f, 226f), _colCardBg);
            _debriefRank = CreateText("DebriefRank", pRt, new Vector2(290f, 42f), new Vector2(236f, 146f),
                "[S]", 24, TextAnchor.MiddleCenter, _colAccent);
            _debriefRankNote = CreateText("DebriefRankNote", pRt, new Vector2(290f, -54f), new Vector2(236f, 38f),
                "ЭЛИТНЫЙ КУРЬЕР", 16, TextAnchor.MiddleCenter, _colAccentBright);

            bindings.debriefBannerBg = _debriefBannerBg;
            bindings.debriefTitle = _debriefTitle;
            bindings.debriefStats = _debriefStats;
            bindings.debriefRank = _debriefRank;
            bindings.debriefRankNote = _debriefRankNote;

            CreateMenuButton(bindings, "Btn_Retry", pRt, _debriefingPanelGo, new Vector2(-190f, -162f), new Vector2(450f, 64f),
                "ПОВТОРИТЬ МИССИЮ (R)", 20);

            CreateMenuButton(bindings, "Btn_ToMenu", pRt, _debriefingPanelGo, new Vector2(226f, -162f), new Vector2(366f, 64f),
                "ГЛАВНОЕ МЕНЮ (ESC)", 20);
        }

        private void BuildInitPanel(VRMenuBindings bindings)
        {
            _initPanelGo = CreateEmpty("Panel_Initializing", _panelRoot);
            bindings.initPanelGo = _initPanelGo;
            var pRt = _initPanelGo.GetComponent<RectTransform>();

            CreateImage("Init_Card", pRt, Vector2.zero, new Vector2(820f, 380f), _colCardBg);
            CreateImage("Init_HeaderBg", pRt, new Vector2(0f, 146f), new Vector2(820f, 56f), new Color(0.06f, 0.16f, 0.26f, 0.92f));

            _initTitle = CreateText("Init_Title", pRt, new Vector2(0f, 146f), new Vector2(780f, 44f),
                "<b>ИНИЦИАЛИЗАЦИЯ СИСТЕМ</b>", 24, TextAnchor.MiddleCenter, _colAccentBright);
            _initSubtitle = CreateText("Init_Subtitle", pRt, new Vector2(0f, 94f), new Vector2(740f, 32f),
                "ПОДГОТОВКА БОРТА", 17, TextAnchor.MiddleCenter, _colMuted);
            _initPercent = CreateText("Init_Percent", pRt, new Vector2(0f, 42f), new Vector2(240f, 48f),
                "<b>0%</b>", 34, TextAnchor.MiddleCenter, _colWhite);

            var trackGo = CreateImage("Init_BarTrack", pRt, new Vector2(0f, -6f), new Vector2(680f, 22f), new Color(0.03f, 0.08f, 0.13f, 0.96f));
            var trackRt = trackGo.GetComponent<RectTransform>();
            var fillGo = CreateImage("Init_BarFill", trackRt, Vector2.zero, new Vector2(8f, 18f), _colAccent);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0.5f);
            fillRt.anchorMax = new Vector2(0f, 0.5f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = Vector2.zero;
            _initBarFill = fillGo.GetComponent<CurvedMenuImage>();
            _initBarFill.raycastTarget = false;

            _initLog = CreateText("Init_Log", pRt, new Vector2(0f, -104f), new Vector2(680f, 128f),
                "", 16, TextAnchor.UpperLeft, _colMuted);

            bindings.initTitle = _initTitle;
            bindings.initSubtitle = _initSubtitle;
            bindings.initPercent = _initPercent;
            bindings.initLog = _initLog;
            bindings.initBarFill = _initBarFill;
        }

        // =========================================================================
        // ВСПОМОГАТЕЛЬНЫЕ UI ХЕЛПЕРЫ
        // =========================================================================

        private GameObject CreateEmpty(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go;
        }

        private GameObject CreateImage(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CurvedMenuImage));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<CurvedMenuImage>();
            img.curveRoot = _panelRoot;
            img.uiScale = MenuScale;
            img.curveRadius = MenuCurveRadius;
            img.color = color;
            img.SetVerticesDirty();
            return go;
        }

        private TextMeshProUGUI CreateText(string name, RectTransform parent, Vector2 pos, Vector2 size, string text, int fontSize, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<TextMeshProUGUI>();
            if (_tmpFont != null) t.font = _tmpFont;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = anchor switch
            {
                TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
                TextAnchor.MiddleRight => TextAlignmentOptions.Right,
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                TextAnchor.UpperCenter => TextAlignmentOptions.Top,
                _ => TextAlignmentOptions.Center
            };
            t.color = color;
            t.richText = true;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            AddTextCurve(go);
            return t;
        }

        private void CreateMenuButton(VRMenuBindings bindings, string name, RectTransform parent, GameObject panelOwner, Vector2 pos, Vector2 size, string text, int fontSize = 20, bool isDanger = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CurvedMenuImage), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var bg = go.GetComponent<CurvedMenuImage>();
            bg.curveRoot = _panelRoot;
            bg.uiScale = MenuScale;
            bg.curveRadius = MenuCurveRadius;
            bg.color = _colBtnIdle;
            bg.SetVerticesDirty();

            var accentGo = CreateImage("AccentBar", rt, new Vector2(-size.x * 0.5f + 4f, 0f), new Vector2(8f, size.y), _colAccent);
            var accentBar = accentGo.GetComponent<CurvedMenuImage>();
            accentBar.raycastTarget = false;

            var topBorderGo = CreateImage("BorderTop", rt, new Vector2(0f, size.y * 0.5f - 1f), new Vector2(size.x, 2f), _colAccent);
            var borderTop = topBorderGo.GetComponent<CurvedMenuImage>();
            borderTop.raycastTarget = false;

            var botBorderGo = CreateImage("BorderBot", rt, new Vector2(0f, -size.y * 0.5f + 1f), new Vector2(size.x, 2f), _colAccent);
            var borderBot = botBorderGo.GetComponent<CurvedMenuImage>();
            borderBot.raycastTarget = false;

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            // Текст внутри кнопки
            var tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(22f, 0f); trt.offsetMax = new Vector2(-14f, 0f);

            var t = tgo.GetComponent<TextMeshProUGUI>();
            if (_tmpFont != null) t.font = _tmpFont;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Left;
            t.color = _colMuted;
            t.richText = true;
            t.raycastTarget = false;
            AddTextCurve(tgo);

            bindings.buttons.Add(new VRMenuBindings.BakedButtonSlot
            {
                id = name,
                button = btn,
                rt = rt,
                bg = bg,
                accentBar = accentBar,
                borderTop = borderTop,
                borderBot = borderBot,
                label = t,
                baseLabel = text,
                isDanger = isDanger,
                panel = panelOwner
            });
        }

        private void AddTextCurve(GameObject textGo)
        {
            var curve = textGo.AddComponent<CurvedMenuTextEffect>();
            curve.curveRoot = _panelRoot;
            curve.uiScale = MenuScale;
            curve.curveRadius = MenuCurveRadius;
            textGo.GetComponent<TextMeshProUGUI>().SetVerticesDirty();
        }
    }
}
