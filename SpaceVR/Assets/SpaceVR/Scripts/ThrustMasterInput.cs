using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Руль Thrustmaster T.16000M/T.12800 → корабль.
    /// Руль — крен и рыскание, газ/тормоз — педали акселератора/бруса, тангаж — ручка (stick).
    /// Кнопки: F5 — форсаж, A/S/D/W — аналоговые кнопки на ободе руля.
    /// Без руля ничего не делает — работает клавиатура. Поле simulate — проверка без руля.
    /// Отдача руля не нужна: база Thrustmaster держит центрирование сама.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ThrustMasterInput : MonoBehaviour
    {
        public ShipFlightController ship;

        [Header("Руль")]
        [Tooltip("Поворот ручки (в градусах), дающий полный тангаж/рыскание. Для симуляции и HUD")]
        public float stickDegreesForFull = 90f;
        [Range(0f, 1f)] public float yawFromStick = 0.35f;   // Рыскание от ручки (часть от тангажа)
        [Range(0f, 1f)] public float deadzone = 0.15f;       // Мёртвая зона для аналоговых кнопок
        [Range(1f, 3f)] public float expo = 1.5f;            // Экспоненциальная нелинейность

        [Header("Педали")]
        [Tooltip("Множитель акселератора (0 — выжат до упора)")]
        public float accelMul = 1f;
        [Tooltip("Множитель педали бруса (0 — выжат до упора)")]
        public float brakeMul = 1f;

        [Header("Тангаж от ручки")]
        [Tooltip("Скорость нарастания тангажа от ручки, 1/с")]
        public float pitchRamp = 3f;
        public bool clutchPitchesUp = true;

        [Header("Проверка без руля")]
        public bool simulate;
        [Range(-1f, 1f)] public float simSteering;
        [Range(0f, 1f)] public float simThrottle, simBrake, simClutch;
        [Range(0, 7)] public int simGear;
        public List<string> simButtons = new List<string>();

        /// <summary>Руль (или симуляция) сейчас управляет кораблём.</summary>
        public bool Active { get; private set; }
        /// <summary>Положение ручки −1…1 (полный ход — из Pit House).</summary>
        public float Steering { get; private set; }
        /// <summary>Угол ручки от центра, град.</summary>
        public float StickAngleDegrees { get; private set; }
        public float ThrottlePedal { get; private set; }
        public float BrakePedal { get; private set; }
        public float ClutchPedal { get; private set; }
        /// <summary>Передача шифтера: 0 — нейтраль, 1–6, 7 — задняя.</summary>
        public int Gear { get; private set; }

        private readonly HashSet<string> _pressed = new HashSet<string>();
        private readonly HashSet<string> _prevPressed = new HashSet<string>();
        public bool IsPressed(string name) => _pressed.Contains(name);
        // Совместимость с InputManager
        public float pitch => Steering;
        public float yaw => Steering * yawFromStick;
        public float roll => Steering * yawFromStick;
        public bool Boost => IsPressed("BTN_LeftShift");
        private bool Down(string name) => _pressed.Contains(name) && !_prevPressed.Contains(name);
        private float _pitch;

        private void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
        }

        private void Update()
        {
            _prevPressed.Clear();
            foreach (var b in _pressed) _prevPressed.Add(b);
            _pressed.Clear();

            bool device = ThrustMasterInput.IsConnected;
            Active = simulate || device;
            if (!Active || ship == null) return;

            if (device && !simulate)
            {
                // Чтение через Unity Input System (если настроено) или DirectInput
                // Для Thrustmaster T.16000M обычно используется пак Thrustmaster SDK
                // или прямое чтение через Input.GetAxis/Input.GetAxisRaw

                // Ручка (stick): x — рыскание/тангаж, y — тангаж (вверх/вниз)
                var stick = new Vector2(
                    Input.GetAxis("ThrustmasterWheelSteering"),  // Рыскание от поворота руля
                    Input.GetAxis("ThrustmasterStickY")           // Тангаж от ручки
                );

                Steering = stick.y;                               // Используем Y ручки для тангажа
                StickAngleDegrees = stick.y * stickDegreesForFull;

                // Педали акселератора и бруса (аналоговые)
                float rawAccel = Input.GetAxis("ThrustmasterGas");
                float rawBrake = Input.GetAxis("ThrustmasterBrake");
                ThrottlePedal = Mathf.Clamp01(rawAccel * accelMul);
                BrakePedal = Mathf.Clamp01(-rawBrake * brakeMul);

                // Кнопки обода руля (если поддерживаются)
                Add("BTN_Accelerator", Input.GetButton("ThrustmasterButtonA"));
                Add("BTN_Decelerator", Input.GetButton("ThrustmasterButtonD"));
                Add("BTN_LeftShift", Input.GetButtonDown("ThrustmasterBoost"));

                // Шифтер (если подключен)
                int gear = Mathf.RoundToInt(Input.GetAxisRaw("ThrustmasterGear"));   // Обычно 0–6, -1 — задняя
                Gear = gear == -1 ? 7 : Mathf.Clamp(gear, 0, 6);

                // Клавиатура форсажа
                Add("BTN_LeftShift", Input.GetKey(KeyCode.LeftShift));
            }
            else
            {
                Steering = simSteering; ThrottlePedal = simThrottle; BrakePedal = simBrake; ClutchPedal = simClutch; Gear = simGear;
                StickAngleDegrees = simSteering * stickDegreesForFull;
                foreach (var b in simButtons) _pressed.Add(b);
            }

            // Тангаж: правая часть ручки — нос вверх (Pitch < 0)
            float pitchTarget = 0f;
            if (IsPressed("BTN_LeftShift") || Input.GetAxis("ThrustmasterStickY") > 0.5f) pitchTarget -= 1f;
            if (Input.GetAxis("ThrustmasterStickY") < -0.5f) pitchTarget += 1f;
            _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(pitchTarget, -1f, 1f), pitchRamp * Time.deltaTime);
            float pitch = _pitch - (clutchPitchesUp ? ClutchPedal : 0f);

            ship.Boost = IsPressed("BTN_LeftShift") || Input.GetKey(KeyCode.LeftShift);
            ship.SetExternalInput(Mathf.Clamp(pitch, -1f, 1f), yawFromStick * pitch, yawFromStick * pitch, ThrottlePedal, BrakePedal);
        }

        private void Add(string name, bool on) { if (on) _pressed.Add(name); }

        public static bool IsConnected => false; // Реализуется через Thrustmaster SDK или Input System
    }
}