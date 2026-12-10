using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceVR
{
    /// <summary>
    /// Управляющий класс для объединения ввода от нескольких устройств:
    /// — MOZA руль (основное)
    /// — Thrustmaster T.16000M/T.12800 (альтернатива или дополнение)
    /// — Клавиатура/геймпад (для тестов)
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance { get; private set; }
        [Header("Приоритет устройств")]
        [Tooltip("1 = MOZA руль, 2 = Thrustmaster, 3 = Клавиатура/геймпад")]
        public int primaryDevicePriority = 1;
        [Tooltip("4 = Slew (для тестов)")]
        public bool enableSlew = false;

        [Header("MOZA руль")]
        public MozaShipInput mozaInput;
        [Tooltip("Использовать MOZA как основной")]
        public bool useMoza = true;

        [Header("Thrustmaster руль")]
        public ThrustMasterInput thrustmasterInput;
        [Tooltip("Использовать Thrustmaster при подключении (включая одновременную работу с MOZA)")]
        public bool useThrustmaster = true;

        [Header("Настройки объединения")]
        [Tooltip("Множитель ввода от Thrustmaster (0–1, если MOZA активен)")]
        [Range(0f, 1f)] public float thrustmasterBlend = 0f;
        [Tooltip("Приоритет педалей: 0 = только акселератор/брус, 1 = оба устройства суммируются)")]
        [Range(0f, 1f)] public float pedalBlend = 1f;

        /// <summary>Текущий приоритетный источник ввода.</summary>
        public string ActiveDevice { get; private set; } = "MOZA";

        private ShipFlightController _ship;
        private readonly HashSet<string> _pressed = new HashSet<string>();
        private readonly HashSet<string> _prevPressed = new HashSet<string>();

        private void Awake()
        {
            Instance = this;
            // Автоматический поиск компонентов
            if (mozaInput == null) mozaInput = FindAnyObjectByType<MozaShipInput>();
            if (thrustmasterInput == null) thrustmasterInput = FindAnyObjectByType<ThrustMasterInput>();
            if (_ship == null) _ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            _prevPressed.Clear();
            foreach (var b in _pressed) _prevPressed.Add(b);
            _pressed.Clear();

            float pitch = 0f, yaw = 0f, roll = 0f;
            float throttle = 0f, brake = 0f;
            bool boost = false;

            var kb = Keyboard.current;
            bool kbFlightActive = kb != null && (
                kb.wKey.isPressed || kb.sKey.isPressed ||
                kb.aKey.isPressed || kb.dKey.isPressed ||
                kb.qKey.isPressed || kb.eKey.isPressed ||
                kb.upArrowKey.isPressed || kb.downArrowKey.isPressed ||
                kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed
            );
            bool kbBoost = kb != null && kb.leftShiftKey.isPressed;

            bool tmReady = thrustmasterInput != null && thrustmasterInput.Active;
            bool mozaReady = mozaInput != null && mozaInput.Active;
            bool tmAllowed = tmReady;
            bool tmStickActive = tmAllowed && (
                Mathf.Abs(thrustmasterInput.pitch) > 0.04f ||
                Mathf.Abs(thrustmasterInput.roll) > 0.04f ||
                Mathf.Abs(thrustmasterInput.yaw) > 0.04f ||
                thrustmasterInput.Boost);
            bool mozaWheelActive = mozaReady && (
                Mathf.Abs(mozaInput.yaw) > 0.05f ||
                Mathf.Abs(mozaInput.pitch) > 0.05f ||
                mozaInput.Boost);
            bool mozaPedalsActive = mozaReady && (
                mozaInput.ThrottlePedal > 0.04f ||
                mozaInput.BrakePedal > 0.04f);

            // --- Определение приоритетного устройства ---
            if (enableSlew && kb != null)
            {
                ActiveDevice = "SLEW";
                if (kb.upArrowKey.isPressed) pitch += 1f;
                if (kb.downArrowKey.isPressed) pitch -= 1f;
                if (kb.aKey.isPressed) roll -= 1f;
                if (kb.dKey.isPressed) roll += 1f;
                if (kb.leftArrowKey.isPressed || kb.qKey.isPressed) yaw -= 1f;
                if (kb.rightArrowKey.isPressed || kb.eKey.isPressed) yaw += 1f;
                throttle = kb.wKey.isPressed ? 1f : 0f;
                brake = kb.sKey.isPressed ? 1f : 0f;
                boost = kbBoost;
            }
            else
            {
                // Автоматическое переключение: активный штурвал Thrustmaster не блокируется подключённым MOZA
                if (tmStickActive)
                    ActiveDevice = "THRUSTMASTER";
                else if (mozaWheelActive || mozaPedalsActive)
                    ActiveDevice = "MOZA";
                else if (tmAllowed && thrustmasterInput.HasInput)
                    ActiveDevice = "THRUSTMASTER";
                else if (kbFlightActive)
                    ActiveDevice = "KEYBOARD";
                else
                    SelectFallbackDevice();

                if (ActiveDevice == "THRUSTMASTER" && tmAllowed)
                {
                    pitch = thrustmasterInput.pitch;
                    yaw = thrustmasterInput.yaw;
                    roll = thrustmasterInput.roll;
                    throttle = thrustmasterInput.ThrottlePedal;
                    brake = thrustmasterInput.BrakePedal;
                    boost = thrustmasterInput.Boost || kbBoost;

                    // Если подключены педали/кнопка форсажа MOZA, они работают совместно со штурвалом Thrustmaster
                    if (mozaReady)
                    {
                        if (mozaInput.ThrottlePedal > 0.04f) throttle = mozaInput.ThrottlePedal;
                        if (mozaInput.BrakePedal > 0.04f) brake = Mathf.Max(brake, mozaInput.BrakePedal);
                        if (mozaInput.Boost) boost = true;
                    }

                    Add("BTN_Accelerator", thrustmasterInput.IsPressed("BTN_Accelerator"));
                    Add("BTN_Decelerator", thrustmasterInput.IsPressed("BTN_Decelerator"));
                    Add("BTN_LeftShift", boost);
                }
                else if (ActiveDevice == "MOZA" && mozaReady)
                {
                    pitch = mozaInput.pitch;
                    yaw = mozaInput.yaw;
                    roll = mozaInput.roll;
                    throttle = mozaInput.ThrottlePedal;
                    brake = mozaInput.BrakePedal;
                    boost = mozaInput.Boost || kbBoost;

                    Add("BTN_South", mozaInput.IsPressed("BTN_South"));
                    Add("BTN_North", mozaInput.IsPressed("BTN_North"));
                    Add("BTN_East", mozaInput.IsPressed("BTN_East"));
                    Add("BTN_West", mozaInput.IsPressed("BTN_West"));
                    Add("BTN_LeftShift", mozaInput.IsPressed("BTN_LeftShift"));
                    Add("BTN_RightShift", mozaInput.IsPressed("BTN_RightShift"));
                    Add("BTN_Return", mozaInput.IsPressed("BTN_Return"));
                    Add("BTN_Share", mozaInput.IsPressed("BTN_Share"));
                    Add("BTN_Options", mozaInput.IsPressed("BTN_Options"));
                    Add("BTN_Home", mozaInput.IsPressed("BTN_Home"));
                }
                else if (kb != null)
                {
                    ActiveDevice = "KEYBOARD";
                    boost = kbBoost;
                    if (kb.upArrowKey.isPressed) pitch += 1f;
                    if (kb.downArrowKey.isPressed) pitch -= 1f;
                    if (kb.leftArrowKey.isPressed || kb.qKey.isPressed) yaw -= 1f;
                    if (kb.rightArrowKey.isPressed || kb.eKey.isPressed) yaw += 1f;
                    if (kb.aKey.isPressed) roll -= 1f;
                    if (kb.dKey.isPressed) roll += 1f;
                    throttle = kb.wKey.isPressed ? 1f : 0f;
                    brake = kb.sKey.isPressed ? 1f : 0f;

                    Add("W", throttle > 0f);
                    Add("S", brake > 0f);
                    Add("A", roll < 0f);
                    Add("D", roll > 0f);
                    Add("BTN_LeftShift", boost);
                }
            }

            // Форсаж при отпущенном тормозе выводит двигатели на полную тягу и не сбрасывает газ
            if (boost && brake < 0.1f)
            {
                throttle = Mathf.Max(throttle, 1f);
            }

            void SelectFallbackDevice()
            {
                bool currentStillConnected =
                    (ActiveDevice == "THRUSTMASTER" && tmAllowed) ||
                    (ActiveDevice == "MOZA" && mozaReady);

                if (!currentStillConnected)
                {
                    if (primaryDevicePriority == 1 && useMoza && mozaReady) ActiveDevice = "MOZA";
                    else if (useThrustmaster && tmAllowed) ActiveDevice = "THRUSTMASTER";
                    else if (useMoza && mozaReady) ActiveDevice = "MOZA";
                    else if (tmAllowed) ActiveDevice = "THRUSTMASTER";
                    else ActiveDevice = "KEYBOARD";
                }
            }

            if (GameMenuManager.IsMenuBlockingFlight)
            {
                if (_ship != null)
                {
                    _ship.Boost = false;
                    _ship.SetExternalInput(0f, 0f, 0f, 0f, 0f);
                }
                return;
            }

            // --- Применение к кораблю ---
            if (_ship != null)
            {
                _ship.Boost = boost;
                _ship.SetExternalInput(
                    Mathf.Clamp(pitch, -1f, 1f),
                    Mathf.Clamp(yaw, -1f, 1f),
                    Mathf.Clamp(roll, -1f, 1f),
                    throttle,
                    brake
                );

                // Передача событий кнопок для UI/гаджетов
                if (boost) OnBoost();
            }

            void Add(string name, bool on) { if (on) _pressed.Add(name); }
            void OnBoost() { /* Можно передавать события форсажа в UI */ }
        }

        public static string GetCurrentDevice() => Instance != null ? Instance.ActiveDevice : (FindAnyObjectByType<InputManager>()?.ActiveDevice ?? "KEYBOARD");
    }
}