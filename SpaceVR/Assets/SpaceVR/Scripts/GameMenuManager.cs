using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR;
using TMPro;

namespace SpaceVR
{
    /// <summary>
    /// Главное меню, экран настроек и экран окончания миссии (Debriefing Screen).
    /// • Работает в мировом пространстве (VR World Space Canvas) прямо перед пилотом в кабине.
    /// • Управляется мышью (клик), клавиатурой (стрелки/Enter/Esc), а также кнопками джойстика/руля.
    /// • Поддерживает паузу, переключение режимов, инверсию осей, центровку шлема и подсветку.
    /// </summary>
    public class GameMenuManager : MonoBehaviour
    {
        public static GameMenuManager Instance { get; private set; }

        public ShipFlightController ship;

        [Header("Настройки")]
        public bool showMenuAtStart = true;
        public Key toggleKey = Key.Escape;

        // Панели
        public enum MenuState { Hidden, MainMenu, Settings, MissionDebriefing }
        public MenuState CurrentState { get; private set; } = MenuState.Hidden;

        // Ссылки на системы игры
        private ThrustMasterInput _thrustmaster;
        private MozaShipInput _moza;
        private PlatformMotionCue _platform;
        private EngineAudio _audio;
        private ShipMalfunctions _malfunctions;
        private CockpitLighting _lighting;
        private ReactorDeliveryMission _reactorMission;
        private RingCourse _ringCourse;

        // UI объекты
        private GameObject _canvasGo;
        private RectTransform _panelRoot;

        // Тексты и элементы главного меню
        private GameObject _mainPanelGo;
        private GameObject _settingsPanelGo;
        private GameObject _debriefingPanelGo;

        // Детали Debriefing
        private TextMeshProUGUI _debriefTitle;
        private TextMeshProUGUI _debriefStats;
        private TextMeshProUGUI _debriefRank;

        // Детали настроек
        private TextMeshProUGUI _txtInvertPitch;
        private TextMeshProUGUI _txtInvertRoll;
        private TextMeshProUGUI _txtInvertYaw;
        private TextMeshProUGUI _txtSens;
        private TextMeshProUGUI _txtDeadzone;
        private TextMeshProUGUI _txt4DofInt;
        private TextMeshProUGUI _txt4DofInvP;
        private TextMeshProUGUI _txt4DofInvR;
        private TextMeshProUGUI _txtAudioVol;
        private TextMeshProUGUI _txtFaults;
        private TextMeshProUGUI _txtBrightness;
        private TextMeshProUGUI _txtLiveMonitor;

        // Цвета темы (тускло-белая sci-fi стилистика)
        private readonly Color _colWhite = new Color(0.88f, 0.91f, 0.95f);
        private readonly Color _colAccent = new Color(0.15f, 0.85f, 1f);
        private readonly Color _colGreen = new Color(0.2f, 1f, 0.4f);
        private readonly Color _colWarn = new Color(1f, 0.65f, 0.15f);
        private readonly Color _colDanger = new Color(1f, 0.25f, 0.25f);
        private readonly Color _colBg = new Color(0.04f, 0.06f, 0.09f, 0.92f);
        private readonly Color _colBtnBg = new Color(0.12f, 0.16f, 0.22f, 0.95f);

        private TMP_FontAsset _tmpFont;

        private readonly List<Button> _navButtons = new List<Button>();
        private int _navIndex = -1;
        private int _lastNavDirection;
        private float _nextNavTime;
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
            _malfunctions = FindAnyObjectByType<ShipMalfunctions>();
            _lighting = FindAnyObjectByType<CockpitLighting>();
            _reactorMission = FindAnyObjectByType<ReactorDeliveryMission>();
            _ringCourse = FindAnyObjectByType<RingCourse>();

            LoadSettings();
            BuildMenuUI();

            if (showMenuAtStart)
            {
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

            if (CurrentState == MenuState.Settings && _txtLiveMonitor != null)
                UpdateLiveMonitor();
        }

        private void LateUpdate()
        {
            UpdateCanvasFollow();
        }

        private void UpdateMenuInput()
        {
            var kb = Keyboard.current;
            var gp = Gamepad.current;

            bool cancelHeld = kb != null && kb[toggleKey].wasPressedThisFrame;
            cancelHeld |= gp != null && gp.buttonEast.wasPressedThisFrame;
            cancelHeld |= _moza != null && _moza.WasPressed("BTN_East");
            cancelHeld |= _thrustmaster != null && CurrentState != MenuState.Hidden && _thrustmaster.RebootPressed;
            bool cancelPressed = cancelHeld && !_prevCancel;
            _prevCancel = cancelHeld;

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
                    _nextNavTime = Time.unscaledTime + (changedDirection ? 0.35f : 0.15f);
                }
                _lastNavDirection = direction;

                bool submitHeld = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
                submitHeld |= gp != null && gp.buttonSouth.wasPressedThisFrame;
                submitHeld |= _moza != null && _moza.IsPressed("BTN_South");
                submitHeld |= _thrustmaster != null && _thrustmaster.Boost;
                bool submitPressed = submitHeld && !_prevSubmit;
                _prevSubmit = submitHeld;
                if (submitPressed) SubmitSelection();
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

            CurrentState = MenuState.MainMenu;
            SetCanvasActive(true);
            _mainPanelGo.SetActive(true);
            _settingsPanelGo.SetActive(false);
            _debriefingPanelGo.SetActive(false);
            Time.timeScale = 0f; // Пауза полета
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (_reactorMission != null)
                _reactorMission.SetCockpitVisible(true);
            ConfigureNavigation(_mainPanelGo);
        }

        public void OpenSettings()
        {
            CurrentState = MenuState.Settings;
            _mainPanelGo.SetActive(false);
            _settingsPanelGo.SetActive(true);
            _debriefingPanelGo.SetActive(false);
            UpdateSettingsLabels();
            ConfigureNavigation(_settingsPanelGo);
        }

        public void ShowDebriefing(bool success, float elapsed, float stability, float hull, float maxSpeed, string failureReason = null)
        {
            if (_canvasGo == null) BuildMenuUI();
            PositionCanvasInFrontOfPilot();

            CurrentState = MenuState.MissionDebriefing;
            Time.timeScale = 0f;
            SetCanvasActive(true);
            _mainPanelGo.SetActive(false);
            _settingsPanelGo.SetActive(false);
            _debriefingPanelGo.SetActive(true);

            _debriefTitle.text = success ? "<color=#32FF66>● МИССИЯ ВЫПОЛНЕНА ●</color>\n<size=22>РЕАКТОР УСПЕШНО ДОСТАВЛЕН В АНГАР</size>"
                                         : $"<color=#FF4444>▲ МИССИЯ ПРОВАЛЕНА ▲</color>\n<size=22>{failureReason ?? "КОРАБЛЬ ПОТЕРЯН"}</size>";

            string rank;
            Color rankCol;
            if (!success) { rank = "[ F ]"; rankCol = _colDanger; }
            else if (stability > 70f && elapsed < 90f) { rank = "[ S - РАНГ ]"; rankCol = _colAccent; }
            else if (stability > 50f) { rank = "[ A - РАНГ ]"; rankCol = _colGreen; }
            else if (stability > 25f) { rank = "[ B - РАНГ ]"; rankCol = _colWarn; }
            else { rank = "[ C - РАНГ ]"; rankCol = _colWhite; }

            _debriefRank.text = $"ИТОГОВЫЙ РАНГ:\n<size=46><color=#{ColorUtility.ToHtmlStringRGB(rankCol)}>{rank}</color></size>";

            int m = (int)(elapsed / 60);
            float s = elapsed % 60;
            _debriefStats.text =
                $"ВРЕМЯ ДОСТАВКИ:    <b>{m:00}:{s:00.0}</b>\n" +
                $"СТАБИЛЬНОСТЬ ЯДРА: <b>{stability:0}%</b>\n" +
                $"ПРОЧНОСТЬ КОРПУСА: <b>{hull:0}%</b>\n" +
                $"МАКС. СКОРОСТЬ:    <b>{maxSpeed:0} м/с</b>";

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            ConfigureNavigation(_debriefingPanelGo);
        }

        public void CloseAll()
        {
            CurrentState = MenuState.Hidden;
            SetCanvasActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Time.timeScale = 1f;
        }

        public void ResumeOrRestart()
        {
            bool completed = _reactorMission != null && _reactorMission.enabled &&
                (_reactorMission.State == ReactorDeliveryMission.MissionState.Docked ||
                 _reactorMission.State == ReactorDeliveryMission.MissionState.Failed);
            if (completed) StartReactorMission();
            else CloseAll();
        }

        public void StartReactorMission()
        {
            CloseAll();
            if (_ringCourse != null) _ringCourse.enabled = false;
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
            CloseAll();
            if (_reactorMission != null)
                _reactorMission.StopMission();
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

        public void RestartCurrentMission()
        {
            if (_reactorMission != null && _reactorMission.enabled)
            {
                StartReactorMission();
            }
            else
            {
                StartRingCourse();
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

        // =========================================================================
        // ПЕРЕКЛЮЧАТЕЛИ НАСТРОЕК И КАЛИБРОВКА (С СОХРАНЕНИЕМ В PLAYERPREFS)
        // =========================================================================

        public void ToggleInvertPitch()
        {
            if (_thrustmaster != null) _thrustmaster.invertPitch = !_thrustmaster.invertPitch;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ToggleInvertRoll()
        {
            if (_thrustmaster != null) _thrustmaster.invertRoll = !_thrustmaster.invertRoll;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ToggleInvertYaw()
        {
            if (_thrustmaster != null) _thrustmaster.invertYaw = !_thrustmaster.invertYaw;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleSensitivity()
        {
            if (_thrustmaster == null) return;
            if (_thrustmaster.pitchSensitivity < 0.85f) _thrustmaster.pitchSensitivity = 1.0f;
            else if (_thrustmaster.pitchSensitivity < 1.2f) _thrustmaster.pitchSensitivity = 1.3f;
            else if (_thrustmaster.pitchSensitivity < 1.5f) _thrustmaster.pitchSensitivity = 1.6f;
            else _thrustmaster.pitchSensitivity = 0.7f;
            _thrustmaster.rollSensitivity = _thrustmaster.pitchSensitivity;
            _thrustmaster.yawSensitivity = _thrustmaster.pitchSensitivity;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleDeadzone()
        {
            if (_thrustmaster == null) return;
            if (_thrustmaster.deadzone < 0.03f) _thrustmaster.deadzone = 0.04f;
            else if (_thrustmaster.deadzone < 0.06f) _thrustmaster.deadzone = 0.08f;
            else if (_thrustmaster.deadzone < 0.10f) _thrustmaster.deadzone = 0.12f;
            else _thrustmaster.deadzone = 0.02f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void Cycle4DofIntensity()
        {
            if (_platform == null) return;
            if (_platform.intensity < 0.1f) _platform.intensity = 0.35f;
            else if (_platform.intensity < 0.55f) _platform.intensity = 0.70f;
            else if (_platform.intensity < 0.85f) _platform.intensity = 1.00f;
            else _platform.intensity = 0.0f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void Toggle4DofInvertPitch()
        {
            if (_platform != null) _platform.invertPitch = !_platform.invertPitch;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void Toggle4DofInvertRoll()
        {
            if (_platform != null) _platform.invertRoll = !_platform.invertRoll;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleAudioVolume()
        {
            if (_audio == null) return;
            if (_audio.masterVolume < 0.1f) _audio.masterVolume = 0.4f;
            else if (_audio.masterVolume < 0.6f) _audio.masterVolume = 0.8f;
            else if (_audio.masterVolume < 0.9f) _audio.masterVolume = 1.0f;
            else _audio.masterVolume = 0.0f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ToggleFaults()
        {
            if (_malfunctions != null) _malfunctions.randomFaults = !_malfunctions.randomFaults;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleBrightness()
        {
            if (_lighting == null) return;
            if (_lighting.brightness < 0.7f) _lighting.brightness = 1.0f;
            else if (_lighting.brightness < 1.3f) _lighting.brightness = 1.6f;
            else _lighting.brightness = 0.5f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ResetCalibrationDefaults()
        {
            if (_thrustmaster != null)
            {
                _thrustmaster.invertPitch = false;
                _thrustmaster.invertRoll = false;
                _thrustmaster.invertYaw = false;
                _thrustmaster.pitchSensitivity = 1.0f;
                _thrustmaster.rollSensitivity = 1.0f;
                _thrustmaster.yawSensitivity = 1.0f;
                _thrustmaster.deadzone = 0.04f;
            }
            if (_platform != null)
            {
                _platform.intensity = 0.7f;
                _platform.invertPitch = false;
                _platform.invertRoll = false;
            }
            if (_audio != null) _audio.masterVolume = 0.8f;
            if (_malfunctions != null) _malfunctions.randomFaults = true;
            if (_lighting != null) _lighting.brightness = 1.0f;
            SaveSettings();
            UpdateSettingsLabels();
        }

        private void LoadSettings()
        {
            if (_thrustmaster != null)
            {
                _thrustmaster.invertPitch = PlayerPrefs.GetInt("SV_InvertPitch", _thrustmaster.invertPitch ? 1 : 0) == 1;
                _thrustmaster.invertRoll = PlayerPrefs.GetInt("SV_InvertRoll", _thrustmaster.invertRoll ? 1 : 0) == 1;
                _thrustmaster.invertYaw = PlayerPrefs.GetInt("SV_InvertYaw", _thrustmaster.invertYaw ? 1 : 0) == 1;
                float s = PlayerPrefs.GetFloat("SV_TmSens", _thrustmaster.pitchSensitivity);
                _thrustmaster.pitchSensitivity = _thrustmaster.rollSensitivity = _thrustmaster.yawSensitivity = s;
                _thrustmaster.deadzone = PlayerPrefs.GetFloat("SV_TmDeadzone", _thrustmaster.deadzone);
            }
            if (_platform != null)
            {
                _platform.intensity = PlayerPrefs.GetFloat("SV_4DofIntensity", _platform.intensity);
                _platform.invertPitch = PlayerPrefs.GetInt("SV_4DofInvertPitch", _platform.invertPitch ? 1 : 0) == 1;
                _platform.invertRoll = PlayerPrefs.GetInt("SV_4DofInvertRoll", _platform.invertRoll ? 1 : 0) == 1;
            }
            if (_audio != null)
                _audio.masterVolume = PlayerPrefs.GetFloat("SV_MasterVol", _audio.masterVolume);
            if (_malfunctions != null)
                _malfunctions.randomFaults = PlayerPrefs.GetInt("SV_Faults", _malfunctions.randomFaults ? 1 : 0) == 1;
            if (_lighting != null)
                _lighting.brightness = PlayerPrefs.GetFloat("SV_Brightness", _lighting.brightness);
        }

        private void SaveSettings()
        {
            if (_thrustmaster != null)
            {
                PlayerPrefs.SetInt("SV_InvertPitch", _thrustmaster.invertPitch ? 1 : 0);
                PlayerPrefs.SetInt("SV_InvertRoll", _thrustmaster.invertRoll ? 1 : 0);
                PlayerPrefs.SetInt("SV_InvertYaw", _thrustmaster.invertYaw ? 1 : 0);
                PlayerPrefs.SetFloat("SV_TmSens", _thrustmaster.pitchSensitivity);
                PlayerPrefs.SetFloat("SV_TmDeadzone", _thrustmaster.deadzone);
            }
            if (_platform != null)
            {
                PlayerPrefs.SetFloat("SV_4DofIntensity", _platform.intensity);
                PlayerPrefs.SetInt("SV_4DofInvertPitch", _platform.invertPitch ? 1 : 0);
                PlayerPrefs.SetInt("SV_4DofInvertRoll", _platform.invertRoll ? 1 : 0);
            }
            if (_audio != null) PlayerPrefs.SetFloat("SV_MasterVol", _audio.masterVolume);
            if (_malfunctions != null) PlayerPrefs.SetInt("SV_Faults", _malfunctions.randomFaults ? 1 : 0);
            if (_lighting != null) PlayerPrefs.SetFloat("SV_Brightness", _lighting.brightness);
            PlayerPrefs.Save();
        }

        public void RecenterVR()
        {
            MozaShipInput.RecenterHeadset();
            if (ship != null) ship.ResetOrientation();
        }

        private void UpdateLiveMonitor()
        {
            string dev = InputManager.GetCurrentDevice();
            float p = 0f, r = 0f, y = 0f, thr = 0f;
            if (dev == "THRUSTMASTER" && _thrustmaster != null)
            {
                p = _thrustmaster.pitch; r = _thrustmaster.roll; y = _thrustmaster.yaw; thr = _thrustmaster.ThrottlePedal;
            }
            else if (dev == "MOZA" && _moza != null)
            {
                p = _moza.pitch; r = _moza.roll; y = _moza.yaw; thr = _moza.ThrottlePedal;
            }
            else if (ship != null)
            {
                p = ship.Pitch; r = ship.Roll; y = ship.Yaw; thr = ship.Throttle;
            }
            _txtLiveMonitor.text = $"АКТИВНОЕ УСТРОЙСТВО: <color=#26D6FF>{dev}</color>   |   ТАНГ: {p:+0.00;-0.00; 0.00}   КРЕН: {r:+0.00;-0.00; 0.00}   РЫСК: {y:+0.00;-0.00; 0.00}   ТЯГА: {Mathf.RoundToInt(thr * 100f)}%";
        }

        private void UpdateSettingsLabels()
        {
            if (_txtInvertPitch != null && _thrustmaster != null)
                _txtInvertPitch.text = $"ИНВ. ТАНГАЖА: {(_thrustmaster.invertPitch ? "<color=#FFCC00>ВКЛ</color>" : "ВЫКЛ")}";
            if (_txtInvertRoll != null && _thrustmaster != null)
                _txtInvertRoll.text = $"ИНВ. КРЕНА: {(_thrustmaster.invertRoll ? "<color=#FFCC00>ВКЛ</color>" : "ВЫКЛ")}";
            if (_txtInvertYaw != null && _thrustmaster != null)
                _txtInvertYaw.text = $"ИНВ. РЫСКАНИЯ: {(_thrustmaster.invertYaw ? "<color=#FFCC00>ВКЛ</color>" : "ВЫКЛ")}";
            if (_txtSens != null && _thrustmaster != null)
                _txtSens.text = $"ЧУВСТВИТЕЛЬНОСТЬ: {_thrustmaster.pitchSensitivity:0.0}x";
            if (_txtDeadzone != null && _thrustmaster != null)
                _txtDeadzone.text = $"МЁРТВАЯ ЗОНА: {_thrustmaster.deadzone:0.00}";

            if (_txt4DofInt != null && _platform != null)
                _txt4DofInt.text = $"4DOF КРЕСЛО: {(_platform.intensity <= 0.01f ? "<color=#888888>ВЫКЛ</color>" : $"<color=#32FF66>{Mathf.RoundToInt(_platform.intensity * 100f)}%</color>")}";
            if (_txt4DofInvP != null && _platform != null)
                _txt4DofInvP.text = $"4DOF ИНВ. ТАНГ: {(_platform.invertPitch ? "<color=#FFCC00>ВКЛ</color>" : "ВЫКЛ")}";
            if (_txt4DofInvR != null && _platform != null)
                _txt4DofInvR.text = $"4DOF ИНВ. КРЕН: {(_platform.invertRoll ? "<color=#FFCC00>ВКЛ</color>" : "ВЫКЛ")}";
            if (_txtAudioVol != null && _audio != null)
                _txtAudioVol.text = $"ГРОМКОСТЬ ЗВУКА: {Mathf.RoundToInt(_audio.masterVolume * 100f)}%";
            if (_txtFaults != null && _malfunctions != null)
                _txtFaults.text = $"ПОЛОМКИ: {(_malfunctions.randomFaults ? "<color=#FF5555>ВКЛ</color>" : "ВЫКЛ")}";
            if (_txtBrightness != null && _lighting != null)
                _txtBrightness.text = $"ЯРКОСТЬ КАБИНЫ: {_lighting.brightness:0.0}x";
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

            Vector3 menuOffset = new Vector3(0f, 0.12f, MenuDistance);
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

            // Плавен только поворот. Позиция рассчитывается от текущей точки глаз,
            // поэтому движение корабля не оставляет меню за границей кабины.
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
        // СОЗДАНИЕ ГОЛОГРАФИЧЕСКОГО UI (VR WORLD SPACE CANVAS)
        // =========================================================================

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("SpaceVR_EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = go.GetComponent<InputSystemUIInputModule>();
            // Навигация обрабатывается ниже единообразно для клавиатуры, геймпада, MOZA и Thrustmaster.
            // Модуль оставляет мышь и tracked-device pointer, но не дублирует move/submit/cancel.
            module.move = null;
            module.submit = null;
            module.cancel = null;
        }

        private void ConfigureNavigation(GameObject panel)
        {
            _navButtons.Clear();
            _navIndex = -1;
            _lastNavDirection = 0;
            _prevSubmit = true; // результат/меню не должно подтвердиться ещё удерживаемой кнопкой полёта
            if (panel == null) return;

            panel.GetComponentsInChildren(false, _navButtons);
            _navButtons.RemoveAll(b => b == null || !b.gameObject.activeInHierarchy || !b.interactable);
            if (_navButtons.Count == 0 || EventSystem.current == null) return;
            _navIndex = 0;
            EventSystem.current.SetSelectedGameObject(_navButtons[0].gameObject);
        }

        private void MoveSelection(int direction)
        {
            if (_navButtons.Count == 0 || EventSystem.current == null) return;
            _navIndex = (_navIndex + direction + _navButtons.Count) % _navButtons.Count;
            EventSystem.current.SetSelectedGameObject(_navButtons[_navIndex].gameObject);
            if (_audio != null) _audio.PlayUiMove();
        }

        private void SubmitSelection()
        {
            if (_navIndex >= 0 && _navIndex < _navButtons.Count)
                _navButtons[_navIndex].onClick.Invoke();
        }

        private void BuildMenuUI()
        {
            if (_canvasGo != null) Destroy(_canvasGo);
            EnsureEventSystem();

            _canvasGo = new GameObject("SpaceVR_Menu_Canvas");
            _canvasPoseInitialized = false;

            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 3000;
            canvas.worldCamera = Camera.main;
            _canvasGo.AddComponent<GraphicRaycaster>();

            var rt = _canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(900f, 620f);
            rt.localScale = Vector3.one * MenuScale;

            _panelRoot = rt;

            PositionCanvasInFrontOfPilot();

            // Фоновая стеклянная панель
            var bgGo = CreateImage("Menu_Background", _panelRoot, Vector2.zero, new Vector2(900f, 620f), _colBg);
            var outline = bgGo.AddComponent<Outline>();
            outline.effectColor = _colAccent * 0.5f;
            outline.effectDistance = new Vector2(2f, -2f);

            // 1. Главное меню
            BuildMainMenuPanel();

            // 2. Меню настроек
            BuildSettingsPanel();

            // 3. Экран концовки
            BuildDebriefingPanel();
        }

        private void BuildMainMenuPanel()
        {
            _mainPanelGo = CreateEmpty("Panel_MainMenu", _panelRoot);
            var pRt = _mainPanelGo.GetComponent<RectTransform>();

            // Заголовок
            CreateText("Title", pRt, new Vector2(0f, 230f), new Vector2(800f, 80f),
                "<b><size=44>SPACE VR</size></b>\n<size=18><color=#26D6FF>СИМУЛЯТОР КОРАБЛЯ & СТЫКОВКИ</color></size>", 32, TextAnchor.MiddleCenter, _colWhite);

            // Кнопки
            CreateButton("Btn_StartReactor", pRt, new Vector2(0f, 110f), new Vector2(560f, 65f),
                "<b>1. НАЧАТЬ: ДОСТАВКА РЕАКТОРА</b>", StartReactorMission);

            CreateButton("Btn_StartRings", pRt, new Vector2(0f, 30f), new Vector2(560f, 65f),
                "<b>2. ТРЕНИРОВКА: ПОЛЕТ СКВОЗЬ КОЛЬЦА</b>", StartRingCourse);

            CreateButton("Btn_Settings", pRt, new Vector2(0f, -50f), new Vector2(560f, 65f),
                "<b>3. НАСТРОЙКИ УПРАВЛЕНИЯ & VR</b>", OpenSettings);

            CreateButton("Btn_Resume", pRt, new Vector2(0f, -130f), new Vector2(560f, 65f),
                "<b>4. ПРОДОЛЖИТЬ / НОВЫЙ ПОЛЕТ (ESC)</b>", ResumeOrRestart);

            CreateButton("Btn_Quit", pRt, new Vector2(0f, -210f), new Vector2(560f, 55f),
                "<color=#FF8888>5. ВЫХОД ИЗ ИГРЫ</color>", QuitGame);
        }

        private void BuildSettingsPanel()
        {
            _settingsPanelGo = CreateEmpty("Panel_Settings", _panelRoot);
            var pRt = _settingsPanelGo.GetComponent<RectTransform>();

            CreateText("SettingsTitle", pRt, new Vector2(0f, 255f), new Vector2(820f, 52f),
                "<b><size=32>КАЛИБРОВКА И НАСТРОЙКИ</size></b>", 28, TextAnchor.MiddleCenter, _colWhite);

            // Заголовки колонок
            CreateText("ColLeft", pRt, new Vector2(-215f, 205f), new Vector2(390f, 32f),
                "<color=#26D6FF><b>ШТУРВАЛ / УПРАВЛЕНИЕ</b></color>", 18, TextAnchor.MiddleCenter, _colAccent);
            CreateText("ColRight", pRt, new Vector2(215f, 205f), new Vector2(390f, 32f),
                "<color=#26D6FF><b>4DOF ПЛАТФОРМА & СИСТЕМЫ</b></color>", 18, TextAnchor.MiddleCenter, _colAccent);

            // Левая колонка: Thrustmaster / Управление
            _txtInvertPitch = CreateButton("Btn_InvertPitch", pRt, new Vector2(-215f, 155f), new Vector2(390f, 46f),
                "ИНВ. ТАНГАЖА: ВЫКЛ", ToggleInvertPitch, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txtInvertRoll = CreateButton("Btn_InvertRoll", pRt, new Vector2(-215f, 100f), new Vector2(390f, 46f),
                "ИНВ. КРЕНА: ВЫКЛ", ToggleInvertRoll, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txtInvertYaw = CreateButton("Btn_InvertYaw", pRt, new Vector2(-215f, 45f), new Vector2(390f, 46f),
                "ИНВ. РЫСКАНИЯ: ВЫКЛ", ToggleInvertYaw, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txtSens = CreateButton("Btn_Sens", pRt, new Vector2(-215f, -10f), new Vector2(390f, 46f),
                "ЧУВСТВИТЕЛЬНОСТЬ: 1.0x", CycleSensitivity, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txtDeadzone = CreateButton("Btn_Deadzone", pRt, new Vector2(-215f, -65f), new Vector2(390f, 46f),
                "МЁРТВАЯ ЗОНА: 0.04", CycleDeadzone, 18).GetComponentInChildren<TextMeshProUGUI>();

            // Правая колонка: 4DOF + Звук + Системы
            _txt4DofInt = CreateButton("Btn_4DofInt", pRt, new Vector2(215f, 155f), new Vector2(390f, 46f),
                "4DOF КРЕСЛО: 70%", Cycle4DofIntensity, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txt4DofInvP = CreateButton("Btn_4DofInvP", pRt, new Vector2(215f, 100f), new Vector2(390f, 46f),
                "4DOF ИНВ. ТАНГ: ВЫКЛ", Toggle4DofInvertPitch, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txt4DofInvR = CreateButton("Btn_4DofInvR", pRt, new Vector2(215f, 45f), new Vector2(390f, 46f),
                "4DOF ИНВ. КРЕН: ВЫКЛ", Toggle4DofInvertRoll, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txtAudioVol = CreateButton("Btn_AudioVol", pRt, new Vector2(215f, -10f), new Vector2(390f, 46f),
                "ГРОМКОСТЬ ЗВУКА: 80%", CycleAudioVolume, 18).GetComponentInChildren<TextMeshProUGUI>();

            _txtFaults = CreateButton("Btn_Faults", pRt, new Vector2(215f, -65f), new Vector2(190f, 46f),
                "ПОЛОМКИ: ВЫКЛ", ToggleFaults, 16).GetComponentInChildren<TextMeshProUGUI>();
            // Смещаем левее и ставим яркость рядом
            _txtFaults.transform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(117f, -65f);

            _txtBrightness = CreateButton("Btn_Bright", pRt, new Vector2(313f, -65f), new Vector2(190f, 46f),
                "ЯРКОСТЬ: 1.0x", CycleBrightness, 16).GetComponentInChildren<TextMeshProUGUI>();

            // Живой монитор осей (Live Calibration Monitor)
            CreateImage("MonitorBg", pRt, new Vector2(0f, -135f), new Vector2(820f, 52f), new Color(0.02f, 0.05f, 0.08f, 0.95f));
            _txtLiveMonitor = CreateText("LiveMonitor", pRt, new Vector2(0f, -135f), new Vector2(800f, 46f),
                "АКТИВНОЕ УСТРОЙСТВО: ---", 18, TextAnchor.MiddleCenter, _colWhite);

            // Нижний ряд кнопок
            CreateButton("Btn_Recenter", pRt, new Vector2(-280f, -215f), new Vector2(260f, 50f),
                "<b>ЦЕНТР VR</b>", RecenterVR, 18);

            CreateButton("Btn_ResetCal", pRt, new Vector2(0f, -215f), new Vector2(260f, 50f),
                "<color=#FFCC66><b>СБРОСИТЬ</b></color>", ResetCalibrationDefaults, 18);

            CreateButton("Btn_Back", pRt, new Vector2(280f, -215f), new Vector2(260f, 50f),
                "<b>< НАЗАД</b>", OpenMainMenu, 18);
        }

        private void BuildDebriefingPanel()
        {
            _debriefingPanelGo = CreateEmpty("Panel_Debriefing", _panelRoot);
            var pRt = _debriefingPanelGo.GetComponent<RectTransform>();

            _debriefTitle = CreateText("DebriefTitle", pRt, new Vector2(0f, 220f), new Vector2(800f, 90f),
                "● МИССИЯ ЗАВЕРШЕНА ●", 28, TextAnchor.MiddleCenter, _colWhite);

            _debriefStats = CreateText("DebriefStats", pRt, new Vector2(-120f, 60f), new Vector2(480f, 200f),
                "Статистика...", 24, TextAnchor.MiddleLeft, _colWhite);

            _debriefRank = CreateText("DebriefRank", pRt, new Vector2(250f, 60f), new Vector2(300f, 200f),
                "РАНГ:\n[ S ]", 26, TextAnchor.MiddleCenter, _colAccent);

            CreateButton("Btn_Retry", pRt, new Vector2(0f, -110f), new Vector2(560f, 65f),
                "<b>ПОВТОРИТЬ (SPACE / R / A / КУРОК)</b>", RestartCurrentMission);

            CreateButton("Btn_ToMenu", pRt, new Vector2(0f, -190f), new Vector2(560f, 55f),
                "<b>ГЛАВНОЕ МЕНЮ (ESC)</b>", OpenMainMenu);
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
            t.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            t.color = color;
            t.richText = true;
            t.raycastTarget = false;
            AddTextCurve(go);
            return t;
        }

        private GameObject CreateButton(string name, RectTransform parent, Vector2 pos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick, int fontSize = 22)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CurvedMenuImage), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.GetComponent<CurvedMenuImage>();
            img.curveRoot = _panelRoot;
            img.uiScale = MenuScale;
            img.curveRadius = MenuCurveRadius;
            img.color = _colBtnBg;
            img.SetVerticesDirty();

            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = _colBtnBg;
            colors.highlightedColor = _colBtnBg * 1.5f + new Color(0.05f, 0.15f, 0.25f, 0f);
            colors.pressedColor = _colAccent * 0.8f;
            btn.colors = colors;
            btn.onClick.AddListener(() => { if (_audio != null) _audio.PlayUiClick(); });
            btn.onClick.AddListener(onClick);

            // Текст внутри кнопки
            var tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            var t = tgo.GetComponent<TextMeshProUGUI>();
            if (_tmpFont != null) t.font = _tmpFont;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.color = _colWhite;
            t.richText = true;
            t.raycastTarget = false;
            AddTextCurve(tgo);

            return go;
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
