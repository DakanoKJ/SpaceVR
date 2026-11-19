# Thrustmaster T.16000M/T.12800 — Настройка для SpaceVR

## Введение

Thrustmaster T.16000M и T.12800 — профессиональные рули с ручкой (stick), аналоговыми педалями и ободом с кнопками. В SpaceVR можно использовать его **вместе с MOZA** или как альтернативу.

---

## Шаг 1: Установка драйверов

### Вариант А: Thrustmaster Flight Utility (рекомендуется)
1. Скачайте [Thrustmaster Flight Utility](https://www.thrustmaster.com/it/en/products/flightsim-stick-t-16000m)
2. Установите и выполните калибровку ручки
3. Проверьте работу в игровом режиме

### Вариант Б: Unity Input System (прямое чтение)
Для прямого чтения через `Input.GetAxis` без SDK:
1. В Unity: `Window → Tools → Unity Input Manager`
2. Добавьте оси:
   ```
   ThrustmasterWheelSteering   // Рыскание от поворота руля
   ThrustmasterStickY          // Тангаж от ручки (вверх/вниз)
   ThrustmasterGas             // Акселератор (0–1)
   ThrustmasterBrake           // Брус (0–1, инвертированный)
   ThrustmasterButtonA         // Кнопка A на ободе
   ThrustmasterBoost           // Форсаж (Left Shift)
   ```
3. Сохраните и перезапустите Unity

> ⚠️ Для полного функционала (шифтер, энкодеры) используйте официальное ПО Thrustmaster.

---

## Шаг 2: Создание Input Axis в Unity

Откройте `Edit → Project Settings → Project Settings` и добавьте оси для Thrustmaster:

```csharp
// В файле Input Actions.inputactions или через Unity Input Manager

"ThrustmasterWheelSteering": {
    "type": "Axis",
    "name": "Руль (рыскание)"
}
"ThrustmasterStickY": {
    "type": "Axis",
    "name": "Ручка (тангаж)"
}
"ThrustmasterGas": {
    "type": "Axis",
    "name": "Акселератор"
}
"ThrustmasterBrake": {
    "type": "Axis",
    "name": "Брус"
}
```

---

## Шаг 3: Настройка ThrustMasterInput.cs

### Базовые параметры (в Inspector)

| Параметр | Значение | Описание |
|----------|----------|----------|
| `stickDegreesForFull` | 90° | Полный ход ручки для тангажа/рыскания |
| `yawFromStick` | 0.35 | Рыскание от ручки (35% от тангажа) |
| `deadzone` | 0.15 | Мёртвая зона для аналоговых кнопок |
| `expo` | 1.5 | Экспоненциальная нелинейность |
| `accelMul` | 1.0 | Множитель акселератора |
| `brakeMul` | 1.0 | Множитель бруса |
| `pitchRamp` | 3.0/с | Скорость нарастания тангажа от ручки |

### Кнопки обода руля (по умолчанию)

- **F5** — форсаж (Boost)
- **A** — кнопка A на ободе (`BTN_Accelerator`)
- **D** — кнопка D на ободе (`BTN_Decelerator`)
- **W/S** — аналоговые кнопки обода

> Кнопки назначаются через Thrustmaster Flight Utility или драйверы.

---

## Шаг 4: Интеграция с MOZA (опционально)

### Вариант А: Только Thrustmaster (MOZA выключен)

Установите в `InputManager.cs`:
```csharp
useMoza = false;       // Отключаем MOZA
useThrustmaster = true; // Включаем Thrustmaster
primaryDevicePriority = 2;
```

### Вариант Б: Объединение двух устройств

**Рекомендуемая настройка:**
```csharp
useMoza = true;                    // MOZA активен
useThrustmaster = true;            // Thrustmaster активен
primaryDevicePriority = 1;         // Приоритет MOZA
thrustmasterBlend = 0.0f;          // Не мешать рулению от MOZA
pedalBlend = 1.0f;                 // Суммируем педали обоих устройств
```

**Почему это полезно:**
- **Руление:** Только от MOZA (прецизионное управление)
- **Педали:** От обоих устройств (акселератор + брус с двух рулей)
- **Тангаж:** От ручки Thrustmaster (если MOZA не поддерживает лепестки)

---

## Шаг 5: Настройка в Inspector ShipFlightController

### Параметры тяги

| Параметр | Значение | Описание |
|----------|----------|----------|
| `maxThrust` | 25 м/с² | Ускорение при полном газе |
| `brakeDecel` | 35 м/с² | Замедление при полном тормозе |
| `strafeThrust` | 10 м/с² | Боковое смещение |
| `flightAssist` | 0.8 | Помощь в полёте (следование за носом) |

### Повороты

| Параметр | Значение | Описание |
|----------|----------|----------|
| `pitchRate` | 45°/с | Скорость тангажа |
| `yawRate` | 30°/с | Скорость рыскания |
| `rollRate` | 70°/с | Скорость крена |

---

## Шаг 6: Тестирование

### Проверка без руля (Slew Mode)

Включите в `InputManager.cs`:
```csharp
enableSlew = true;  // Для тестов через WASD
```

Контрольные оси для Unity Input System:
- `Vertical` — тангаж
- `Horizontal` — рыскание
- `Roll` — крен (не используется по умолчанию)
- `Throttle` — газ
- `Brake` — брус

### Проверка с Thrustmaster

1. Подключите руль и включите ПК
2. Запустите Unity в режиме Play
3. Проверьте:
   - Ручка управляет тангажом (нос вверх/вниз)
   - Поворот руля даёт рыскание
   - Акселератор и брус работают как педали

---

## Шаг 7: Калибровка под ваш стенд

### Рекомендуемые значения для T.16000M

```csharp
// В ThrustMasterInput.cs
stickDegreesForFull = 90f;       // Полный ход ручки (измерьте!)
yawFromStick = 0.35f;            // Рыскание от ручки (можно снизить до 0.2)
deadzone = 0.15f;                // Мёртвая зона (увеличьте, если есть дрифт)
pitchRamp = 3f;                  // Скорость нарастания тангажа

// Объединение с MOZA
thrustmasterBlend = 0f;          // Не мешать рулению MOZA
pedalBlend = 1f;                 // Суммируем педали
```

### Настройка под T.12800 (компактный)

- `stickDegreesForFull` — возможно меньше (60–75°)
- `yawFromStick` — снизить до 0.2–0.25 (меньше рычага)
- Проверить `deadzone` (может потребоваться больше из-за меньшего хода)

---

## Шаг 8: Интеграция с платформой 4DOF

ThrustmasterInput автоматически передаёт данные в `PlatformMotionCue`:

| Канал | Значение |
|-------|----------|
| Pitch | Тангаж от ручки |
| Roll | Крен от MOZA (если активен) |
| Surge | Ускорение по Z (измеряется ShipFlightController) |
| Sway | Ускорение по X (измеряется ShipFlightController) |
| Heave | Ускорение по Y (измеряется ShipFlightController) |

---

## Чеклист настройки

- [ ] Драйверы Thrustmaster установлены и руль откалиброван
- [ ] Оси добавлены в Unity Input System (если не используется SDK)
- [ ] `ThrustMasterInput.cs` добавлен в сцену (через Inspector или `AddComponent`)
- [ ] Настроен `InputManager` (выбран приоритетный источник)
- [ ] Проверено руление от Thrustmaster (тангаж, рыскание)
- [ ] Проверены педали (акселератор, брус)
- [ ] Проверено объединение с MOZA (если используется)
- [ ] Тестирование без руля (Slew Mode) пройдено

---

## Примечания

1. **Thrustmaster Stick** — ручка даёт тангаж и рыскание одновременно. Это отличается от MOZA, где руль только рыскание, а лепестки — тангаж.

2. **Объединение педалей** — полезно для стендов с двумя рулями. Каждый оператор может давить на акселератор/брус независимо.

3. **Форсаж (Boost)** — по умолчанию Left Shift или кнопка F5 на ободе Thrustmaster.

4. **Шифтер** — если подключен, передаёт Gear в `ThrustMasterInput.Gear` (0–6, 7 — задняя).

---

## Типичные проблемы и решения

### Проблема: Ручка "дергается" при движении
**Решение:** Увеличить `deadzone` до 0.2–0.3

### Проблема: Тангаж от ручки слишком резкий
**Решение:** Уменьшить `pitchRamp` до 1.5–2.0

### Проблема: Рыскание от руля слишком сильное
**Решение:** Уменьшить `yawFromStick` до 0.2–0.25

### Проблема: MOZA и Thrustmaster конфликтуют
**Решение:** Установить `thrustmasterBlend = 0f`, чтобы руление было только от одного устройства

---

## Дополнительные ресурсы

- [Thrustmaster Flight Simulator Software](https://www.thrustmaster.com/it/en/products/flightsim-stick-t-16000m)
- [Unity Input System — Thrustmaster](https://docs.unity3d.com/Packages/input-system@latest)
