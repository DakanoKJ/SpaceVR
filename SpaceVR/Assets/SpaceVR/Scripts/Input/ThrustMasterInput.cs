using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SpaceVR
{
    /// <summary>
    /// Контроллер ввода Thrustmaster (T.16000M, T.Flight HOTAS, рули Thrustmaster):
    /// • Отклонение на себя: нос вверх (Pitch < 0)
    /// • Отклонение вперед: нос вниз (Pitch > 0)
    /// • Отклонение направо: крен направо (Roll > 0)
    /// • Отклонение налево: крен налево (Roll < 0)
    /// • Поворот руля (twist / ось рыскания / руль): разворот по горизонтали (Yaw)
    /// • Курок (trigger): форсаж (Boost)
    /// • Ползунок тяги / педали: газ (Throttle) и тормоз (Brake)
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ThrustMasterInput : MonoBehaviour
    {
        public static ThrustMasterInput Instance { get; private set; }

        public ShipFlightController ship;

        [Header("Настройки осей (калибровка)")]
        [Tooltip("Инвертировать тангаж (по умолчанию: вперед = вниз, на себя = вверх)")]
        public bool invertPitch = false;
        [Tooltip("Инвертировать крен (по умолчанию: направо = крен направо)")]
        public bool invertRoll = false;
        [Tooltip("Инвертировать рыскание (по умолчанию: поворот вправо = нос вправо)")]
        public bool invertYaw = false;
        [Tooltip("Мертвая зона осей ручки")]
        [Range(0f, 0.25f)] public float deadzone = 0.04f;
        [Tooltip("Экспоненциальная кривая для плавного прицеливания")]
        [Range(1f, 3f)] public float expo = 1.4f;

        [Header("Чувствительность осей (множители)")]
        [Range(0.2f, 2f)] public float pitchSensitivity = 1.0f;
        [Range(0.2f, 2f)] public float rollSensitivity = 1.0f;
        [Range(0.2f, 2f)] public float yawSensitivity = 1.0f;

        [Header("Тяга и тормоз")]
        [Tooltip("Инвертировать ползунок тяги (если тяга вперед уменьшает газ)")]
        public bool invertThrottleSlider = false;
        [Tooltip("Использовать ось газа по умолчанию 0.5 при отсутствии ползунка")]
        public float fallbackThrottle = 0.5f;

        [Header("Проверка без подключенного устройства")]
        public bool simulate = false;
        [Range(-1f, 1f)] public float simPitch;
        [Range(-1f, 1f)] public float simRoll;
        [Range(-1f, 1f)] public float simYaw;
        [Range(0f, 1f)] public float simThrottle = 0.5f;
        [Range(0f, 1f)] public float simBrake = 0f;
        public bool simBoost;
        public bool simPurge;

        // Публичные свойства для мониторинга, HUD и InputManager
        public static bool IsConnected { get; private set; }
        public bool Active { get; private set; }
        public string DeviceName { get; private set; } = "Не обнаружен";

        public float pitch { get; private set; }
        public float yaw { get; private set; }
        public float roll { get; private set; }
        public float ThrottlePedal { get; private set; }
        public float BrakePedal { get; private set; }
        public bool Boost { get; private set; }
        public bool CoolantPurgePressed { get; private set; }
        public bool RebootPressed { get; private set; }
        public Vector2 MenuAxes { get; private set; }
        public bool HasInput { get; private set; }
        public bool IsPressed(string name) => (name == "BTN_LeftShift" && Boost);

        private float _prevThrottle = -1f;
        private bool _wasMozaConnected;
        private float _nextRedetectTime;

        private InputDevice _targetDevice;
        private AxisControl _xControl;
        private AxisControl _yControl;
        private AxisControl _twistControl;
        private AxisControl _sliderControl;
        private ButtonControl _triggerControl;
        private ButtonControl _button2Control;
        private ButtonControl _button3Control;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ConfigureVRBackgroundInput()
        {
            EnsureBackgroundInputEnabled();
        }

        public static void EnsureBackgroundInputEnabled()
        {
            Application.runInBackground = true;
            if (InputSystem.settings != null &&
                InputSystem.settings.backgroundBehavior != InputSettings.BackgroundBehavior.IgnoreFocus)
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }
        }

        private void Awake()
        {
            Instance = this;
            EnsureBackgroundInputEnabled();
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            DetectDevice();
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InputSystem.onDeviceChange -= OnDeviceChange;
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device != null && device == _targetDevice && change == InputDeviceChange.Disabled)
            {
                EnsureBackgroundInputEnabled();
                InputSystem.EnableDevice(device);
                return;
            }

            if (change == InputDeviceChange.Added ||
                change == InputDeviceChange.Reconnected ||
                change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Enabled ||
                change == InputDeviceChange.Disabled ||
                change == InputDeviceChange.ConfigurationChanged ||
                change == InputDeviceChange.UsageChanged)
            {
                DetectDevice();
            }
        }

        public void DetectDevice()
        {
            EnsureBackgroundInputEnabled();

            _targetDevice = null;
            _xControl = null;
            _yControl = null;
            _twistControl = null;
            _sliderControl = null;
            _triggerControl = null;
            _button2Control = null;
            _button3Control = null;

            // 1. Ищем устройство Thrustmaster среди подключённых (предпочитая Joystick / интерфейс с осями X+Y)
            InputDevice bestTmJoystick = null;
            InputDevice bestTmAxes = null;
            InputDevice bestTmAny = null;
            foreach (var dev in InputSystem.devices)
            {
                if (IsExcludedNonFlightDevice(dev)) continue;
                if (!IsThrustmasterDevice(dev)) continue;

                if (dev is Joystick)
                {
                    bestTmJoystick = dev;
                    break;
                }
                if (bestTmAxes == null && HasStickAxes(dev))
                    bestTmAxes = dev;
                if (bestTmAny == null)
                    bestTmAny = dev;
            }

            _targetDevice = bestTmJoystick ?? bestTmAxes ?? bestTmAny;

            // 2. Если фирменный Thrustmaster не найден, ищем любой другой лётный джойстик
            // (VR-контроллеры, HMD и гоночная периферия MOZA уже отфильтрованы в IsExcludedNonFlightDevice)
            if (_targetDevice == null)
            {
                foreach (var dev in InputSystem.devices)
                {
                    if (IsExcludedNonFlightDevice(dev)) continue;
                    if (dev is Joystick)
                    {
                        _targetDevice = dev;
                        break;
                    }
                }
            }

            if (_targetDevice != null)
            {
                if (!_targetDevice.enabled)
                    InputSystem.EnableDevice(_targetDevice);

                DeviceName = FirstNonEmpty(
                    _targetDevice.description.product,
                    _targetDevice.displayName,
                    _targetDevice.name);
                IsConnected = true;

                // Кэшируем оси X/Y (актуально для Generic HID)
                _xControl = FindControl<AxisControl>(_targetDevice, "x", "stick/x");
                _yControl = FindControl<AxisControl>(_targetDevice, "y", "stick/y");

                // Ищем ось вращения (Twist / Rudder / Z)
                _twistControl = FindControl<AxisControl>(_targetDevice, "twist", "rudder", "rz", "z", "rotation/z");

                // Ищем ползунок тяги (Slider / Throttle)
                _sliderControl = FindControl<AxisControl>(_targetDevice, "slider", "throttle", "slider1");

                // Ищем курок (Trigger)
                _triggerControl = FindControl<ButtonControl>(_targetDevice, "trigger", "button1", "fire");

                // Ищем дополнительные кнопки (кнопка 2, 3)
                _button2Control = FindControl<ButtonControl>(_targetDevice, "button2");
                _button3Control = FindControl<ButtonControl>(_targetDevice, "button3");
            }
            else
            {
                IsConnected = false;
                DeviceName = "Не обнаружен";
            }
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (var v in values)
            {
                if (!string.IsNullOrEmpty(v)) return v;
            }
            return "Не обнаружен";
        }

        private static bool IsExcludedNonFlightDevice(InputDevice dev)
        {
            if (dev == null) return true;
            if (dev is TrackedDevice || dev is Keyboard || dev is Mouse || dev is Pointer ||
                dev is Pen || dev is Touchscreen || dev is Sensor)
                return true;
            if (IsMozaOrNonStickDevice(dev)) return true;

            string[] fields =
            {
                dev.name,
                dev.displayName,
                dev.description.product,
                dev.description.manufacturer
            };
            string[] xrTokens =
            {
                "XR", "OpenXR", "Oculus", "Meta", "Pico", "Vive",
                "Valve", "Index", "WMR", "HMD", "Hand", "Touch"
            };
            foreach (var field in fields)
            {
                if (string.IsNullOrEmpty(field)) continue;
                foreach (var token in xrTokens)
                {
                    if (field.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        private static bool IsThrustmasterDevice(InputDevice dev)
        {
            if (dev == null) return false;
            string[] fields =
            {
                dev.name,
                dev.displayName,
                dev.description.product,
                dev.description.manufacturer
            };
            string[] tmTokens =
            {
                "Thrustmaster", "Guillemot", "T.16000", "T.Flight",
                "T-Flight", "TWCS", "HOTAS", "TCA"
            };
            foreach (var field in fields)
            {
                if (string.IsNullOrEmpty(field)) continue;
                foreach (var token in tmTokens)
                {
                    if (field.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        private static bool HasStickAxes(InputDevice dev)
        {
            if (dev is Joystick) return true;
            return FindControl<AxisControl>(dev, "x", "stick/x") != null &&
                   FindControl<AxisControl>(dev, "y", "stick/y") != null;
        }

        private static bool IsMozaOrNonStickDevice(InputDevice dev)
        {
            if (dev == null) return true;
            string[] fields =
            {
                dev.name,
                dev.displayName,
                dev.description.product,
                dev.description.manufacturer
            };
            string[] blockedTokens =
            {
                "MOZA", "Gudsen", "Wheel", "Pedal", "Shifter", "Handbrake",
                "Racing", "Simagic", "Fanatec", "Logitech G"
            };
            foreach (var field in fields)
            {
                if (string.IsNullOrEmpty(field)) continue;
                foreach (var token in blockedTokens)
                {
                    if (field.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        private static T FindControl<T>(InputDevice dev, params string[] paths) where T : InputControl
        {
            if (dev == null) return null;
            foreach (var p in paths)
            {
                if (string.IsNullOrEmpty(p)) continue;
                try
                {
                    var c = dev.TryGetChildControl<T>(p);
                    if (c != null) return c;
                }
                catch { }

                try
                {
                    if (dev[p] is T typed) return typed;
                }
                catch { }
            }
            return null;
        }

        private void Update()
        {
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();

            bool mozaNow = MOZA.MozaWheelInput.IsConnected;
            if (mozaNow != _wasMozaConnected)
            {
                _wasMozaConnected = mozaNow;
                DetectDevice();
            }

            if (_targetDevice != null)
            {
                if (!_targetDevice.added)
                {
                    DetectDevice();
                }
                else if (!_targetDevice.enabled)
                {
                    EnsureBackgroundInputEnabled();
                    InputSystem.EnableDevice(_targetDevice);
                }
            }
            else if (!simulate && Time.unscaledTime >= _nextRedetectTime)
            {
                _nextRedetectTime = Time.unscaledTime + 1.0f;
                DetectDevice();
            }

            Active = simulate || IsConnected;
            if (!Active)
            {
                Boost = false;
                CoolantPurgePressed = false;
                RebootPressed = false;
                MenuAxes = Vector2.zero;
                HasInput = false;
                return;
            }

            float rawPitch = 0f;
            float rawRoll = 0f;
            float rawYaw = 0f;
            float rawThrottle = fallbackThrottle;
            float rawBrake = 0f;
            bool rawBoost = false;
            bool rawPurge = false;
            bool rawReboot = false;

            if (_targetDevice != null)
            {
                // --- Чтение через Input System ---
                if (_targetDevice is Joystick js)
                {
                    // stick: x = влево/вправо, y = вперед/назад
                    Vector2 stickVal = js.stick.ReadValue();
                    rawRoll = stickVal.x;
                    rawPitch = stickVal.y;

                    if (_triggerControl != null) rawBoost = _triggerControl.isPressed;
                    else if (js.trigger != null) rawBoost = js.trigger.isPressed;
                }
                else
                {
                    // Generic HID
                    if (_xControl != null) rawRoll = _xControl.ReadValue();
                    if (_yControl != null) rawPitch = _yControl.ReadValue();
                    if (_triggerControl != null) rawBoost = _triggerControl.isPressed;
                }

                // Поворот руля / Twist (рыскание)
                if (_twistControl != null)
                {
                    rawYaw = _twistControl.ReadValue();
                }

                // Ползунок тяги
                if (_sliderControl != null)
                {
                    float sVal = _sliderControl.ReadValue(); // обычно от -1 до 1 или от 0 до 1
                    // Приводим к 0..1
                    if (sVal < -0.05f) sVal = (sVal + 1f) * 0.5f;
                    if (invertThrottleSlider) sVal = 1f - sVal;
                    rawThrottle = Mathf.Clamp01(sVal);
                }

                if (_button2Control != null) rawPurge |= _button2Control.wasPressedThisFrame;
                if (_button3Control != null) rawReboot |= _button3Control.wasPressedThisFrame;
            }

            if (simulate)
            {
                rawPitch = simPitch;
                rawRoll = simRoll;
                rawYaw = simYaw;
                rawThrottle = simThrottle;
                rawBrake = simBrake;
                rawBoost = simBoost;
                rawPurge = simPurge;
            }

            // Клавиатура (только если нет InputManager, чтобы клавиши не двигали модельку штурвала)
            bool kbActive = false;
            if (InputManager.Instance == null && Keyboard.current != null)
            {
                var kb = Keyboard.current;
                if (kb.leftShiftKey.isPressed) { rawBoost = true; kbActive = true; }
                if (kb.cKey.wasPressedThisFrame) { rawPurge = true; kbActive = true; }
                if (kb.wKey.isPressed) { rawThrottle = 1f; kbActive = true; }
                if (kb.sKey.isPressed) { rawBrake = 1f; kbActive = true; }
                if (kb.aKey.isPressed) { rawRoll -= 1f; kbActive = true; }
                if (kb.dKey.isPressed) { rawRoll += 1f; kbActive = true; }
                if (kb.upArrowKey.isPressed) { rawPitch += 1f; kbActive = true; }   // нос вниз
                if (kb.downArrowKey.isPressed) { rawPitch -= 1f; kbActive = true; } // нос вверх
                if (kb.leftArrowKey.isPressed || kb.qKey.isPressed) { rawYaw -= 1f; kbActive = true; }
                if (kb.rightArrowKey.isPressed || kb.eKey.isPressed) { rawYaw += 1f; kbActive = true; }
            }

            MenuAxes = new Vector2(rawRoll, rawPitch);

            // --- Обработка мертвой зоны и кривой (Expo) ---
            rawPitch = ApplyDeadzoneAndExpo(rawPitch);
            rawRoll = ApplyDeadzoneAndExpo(rawRoll);
            rawYaw = ApplyDeadzoneAndExpo(rawYaw);

            // --- Направление осей согласно запросу: ---
            // 1) Отклонение на себя -> корабль летит вверх (Pitch < 0)
            //    Отклонение вперед -> корабль летит вниз (Pitch > 0)
            pitch = (invertPitch ? -rawPitch : rawPitch) * pitchSensitivity;

            // 2) Направо -> крен направо (Roll > 0)
            //    Налево -> крен налево (Roll < 0)
            roll = (invertRoll ? -rawRoll : rawRoll) * rollSensitivity;

            // 3) Поворот руля (Twist/Rudder) -> разворот по горизонтали (Yaw)
            yaw = (invertYaw ? -rawYaw : rawYaw) * yawSensitivity;

            // 4) Курок -> форсаж
            Boost = rawBoost;

            ThrottlePedal = Mathf.Clamp01(rawThrottle);
            BrakePedal = Mathf.Clamp01(rawBrake);
            CoolantPurgePressed = rawPurge;
            RebootPressed = rawReboot;

            bool sliderMoved = _sliderControl != null && _prevThrottle >= 0f && Mathf.Abs(ThrottlePedal - _prevThrottle) > 0.015f;
            _prevThrottle = ThrottlePedal;
            HasInput = Mathf.Abs(pitch) > 0.02f || Mathf.Abs(roll) > 0.02f || Mathf.Abs(yaw) > 0.02f || Boost || CoolantPurgePressed || RebootPressed || sliderMoved;

            // Если нет InputManager, передаем в корабль напрямую
            if (!GameMenuManager.IsMenuBlockingFlight && InputManager.Instance == null && ship != null && (IsConnected || simulate || kbActive))
            {
                ship.Boost = Boost;
                ship.SetExternalInput(
                    Mathf.Clamp(pitch, -1f, 1f),
                    Mathf.Clamp(yaw, -1f, 1f),
                    Mathf.Clamp(roll, -1f, 1f),
                    ThrottlePedal,
                    BrakePedal
                );
            }
        }

        private float ApplyDeadzoneAndExpo(float val)
        {
            float abs = Mathf.Abs(val);
            if (abs < deadzone) return 0f;
            float normalized = (abs - deadzone) / (1f - deadzone);
            return Mathf.Sign(val) * Mathf.Pow(normalized, expo);
        }
    }
}
