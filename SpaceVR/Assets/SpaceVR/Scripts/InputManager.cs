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
    [DefaultExecutionOrder(-100)]
    public class InputManager : MonoBehaviour
    {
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
        [Tooltip("Использовать Thrustmaster как основной (если primaryDevicePriority = 2)")]
        public bool useThrustmaster = false;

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
            // Автоматический поиск компонентов
            if (mozaInput == null) mozaInput = FindObjectOfType<MozaShipInput>();
            if (thrustmasterInput == null) thrustmasterInput = FindObjectOfType<ThrustMasterInput>();
            if (_ship == null) _ship = FindObjectOfType<ShipFlightController>();
        }

        private void Update()
        {
            _prevPressed.Clear();
            foreach (var b in _pressed) _prevPressed.Add(b);
            _pressed.Clear();

            float pitch = 0f, yaw = 0f, roll = 0f;
            float throttle = 0f, brake = 0f;
            bool boost = false;

            // --- Определение приоритетного устройства ---
            if (enableSlew)
            {
                ActiveDevice = "SLEW";
                pitch = Input.GetAxis("Vertical");
                yaw = Input.GetAxis("Horizontal");
                roll = Input.GetAxis("Roll");
                throttle = Input.GetAxis("Throttle");
                brake = Input.GetAxis("Brake");
                boost = Input.GetKey(KeyCode.LeftShift);
            }
            else if (useMoza && mozaInput != null)
            {
                ActiveDevice = "MOZA";
                pitch = mozaInput.pitch;
                yaw = mozaInput.yaw;
                roll = mozaInput.roll;
                throttle = mozaInput.ThrottlePedal;
                brake = mozaInput.BrakePedal;
                boost = mozaInput.Boost;

                // Кнопки MOZA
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
            else if (useThrustmaster && thrustmasterInput != null)
            {
                ActiveDevice = "THRUSTMASTER";
                pitch = thrustmasterInput.pitch;
                yaw = thrustmasterInput.yaw;
                roll = thrustmasterInput.roll;
                throttle = thrustmasterInput.ThrottlePedal;
                brake = thrustmasterInput.BrakePedal;
                boost = thrustmasterInput.Boost;

                // Кнопки Thrustmaster
                Add("BTN_Accelerator", thrustmasterInput.IsPressed("BTN_Accelerator"));
                Add("BTN_Decelerator", thrustmasterInput.IsPressed("BTN_Decelerator"));
                Add("BTN_LeftShift", thrustmasterInput.IsPressed("BTN_LeftShift"));
            }
            else if (Keyboard.current != null)
            {
                ActiveDevice = "KEYBOARD";
                boost = Keyboard.current.leftShiftKey.isPressed;
                if (Keyboard.current.wKey.isPressed) pitch += 1f;
                if (Keyboard.current.sKey.isPressed) pitch -= 1f;
                if (Keyboard.current.aKey.isPressed) yaw -= 1f;
                if (Keyboard.current.dKey.isPressed) yaw += 1f;
                if (Keyboard.current.qKey.isPressed || Keyboard.current.leftArrowKey.isPressed) roll -= 1f;
                if (Keyboard.current.eKey.isPressed || Keyboard.current.rightArrowKey.isPressed) roll += 1f;
                throttle = Keyboard.current.wKey.isPressed ? 1f : 0f;
                brake = Keyboard.current.sKey.isPressed ? 1f : 0f;

                Add("W", Keyboard.current.wKey.isPressed);
                Add("S", Keyboard.current.sKey.isPressed);
                Add("A", Keyboard.current.aKey.isPressed);
                Add("D", Keyboard.current.dKey.isPressed);
            }

            // --- Объединение педалей от двух устройств ---
            if (useMoza && useThrustmaster && thrustmasterInput != null)
            {
                float blendedAccel = Mathf.Lerp(throttle, thrustmasterInput.ThrottlePedal, pedalBlend);
                float blendedBrake = Mathf.Lerp(brake, thrustmasterInput.BrakePedal, pedalBlend);
                throttle = blendedAccel;
                brake = blendedBrake;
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

        public static string GetCurrentDevice() => FindObjectOfType<InputManager>()?.ActiveDevice ?? "KEYBOARD";
    }
}