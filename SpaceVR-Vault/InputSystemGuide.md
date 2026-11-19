# Руководство по системе ввода SpaceVR

## Обзор архитектуры

SpaceVR поддерживает **три типа устройств** для управления кораблём:

1. **MOZA T.R.U.E. ES** — основной руль (крен, рыскание, лепестки)
2. **Thrustmaster T.16000M/T.12800** — альтернативный руль (ручка, педали, обод)
3. **Клавиатура/геймпад** — для тестов и десктопного режима

---

## Файлы системы ввода

| Файл | Назначение |
|------|-------------|
| `MozaShipInput.cs` | Управление от MOZA руля |
| `ThrustMasterInput.cs` | Управление от Thrustmaster (новый!) |
| `InputManager.cs` | Объединение всех источников ввода |
| `ShipFlightController.SetExternalInput()` | Применяет ввод к кораблю |

---

## Установка: выбор одного из вариантов

### Вариант 1: Только MOZA (исходное состояние)

**Настройка в Inspector InputManager:**
```csharp
useMoza = true;           // ✅ Включить MOZA
useThrustmaster = false;  // ❌ Выключить Thrustmaster
enableSlew = false;       // ❌ Без теста клавиатурой
```

**Действия:**
1. Убедитесь, что `MozaShipInput` добавлен в сцену (через Inspector или `AddComponent`)
2. Запустите игру — управление работает от MOZA

---

### Вариант 2: Только Thrustmaster (альтернатива)

**Настройка в Inspector InputManager:**
```csharp
useMoza = false;          // ❌ Выключить MOZA
useThrustmaster = true;   // ✅ Включить Thrustmaster
enableSlew = false;       // ❌ Без теста клавиатурой
primaryDevicePriority = 2; // Приоритет Thrustmaster
```

**Действия:**
1. Добавьте `ThrustMasterInput` в сцену (через Inspector)
2. Настройте оси в Unity Input System (см. `ThrustmasterSetup.md`)
3. Запустите игру — управление работает от Thrustmaster

---

### Вариант 3: Объединение MOZA + Thrustmaster (рекомендуется для стендов)

**Настройка в Inspector InputManager:**
```csharp
useMoza = true;                       // ✅ MOZA активен
useThrustmaster = true;               // ✅ Thrustmaster активен
primaryDevicePriority = 1;            // Приоритет MOZA для руления
thrustmasterBlend = 0.0f;             // Руление только от MOZA
pedalBlend = 1.0f;                    // Педали суммируются от обоих устройств
enableSlew = false;                   // ❌ Без теста клавиатурой
```

**Преимущества:**
- **Руление:** Только от MOZA (прецизионное управление)
- **Педали:** От обоих устройств (каждый оператор может давить на газ/тормоз независимо)
- **Тангаж:** От ручки Thrustmaster (если MOZA не поддерживает лепестки)

**Сценарий использования:**
- Два оператора в кабине: один управляет рулём, второй — педалями
- Или один оператор использует оба руля для максимального контроля

---

### Вариант 4: Тестирование без рулей (Slew Mode)

**Настройка в Inspector InputManager:**
```csharp
enableSlew = true;   // ✅ Включить тест клавиатурой
```

**Контрольные оси:**
- `Vertical` — тангаж (W/S)
- `Horizontal` — рыскание (A/D)
- `Roll` — крен (не используется по умолчанию)
- `Throttle` — газ (W)
- `Brake` — брус (S)

**Клавиши:**
- **W** — полный газ
- **S** — полный брус
- **A/D** — рыскание влево/вправо
- **WASD + стрелки** — тангаж и рыскание
- **Left Shift** — форсаж

---

## Настройка ThrustmasterInput.cs

### Базовые параметры (в Inspector)

| Параметр | Значение по умолчанию | Описание |
|----------|----------------------|----------|
| `stickDegreesForFull` | 90° | Полный ход ручки для тангажа/рыскания |
| `yawFromStick` | 0.35 | Рыскание от ручки (35% от тангажа) |
| `deadzone` | 0.15 | Мёртвая зона для аналоговых кнопок |
| `expo` | 1.5 | Экспоненциальная нелинейность |
| `accelMul` | 1.0 | Множитель акселератора |
| `brakeMul` | 1.0 | Множитель бруса |

### Объединение с MOZA

Если используете оба руля одновременно:
```csharp
// В InputManager.cs
thrustmasterBlend = 0f;   // Руление только от MOZA (не мешать)
pedalBlend = 1f;          // Педали суммируются
```

---

## Настройка Unity Input System (для Thrustmaster)

### Шаг 1: Добавить оси

`Window → Tools → Unity Input Manager`

Добавьте следующие оси для Thrustmaster:
```
ThrustmasterWheelSteering   // Рыскание от поворота руля
ThrustmasterStickY          // Тангаж от ручки (вверх/вниз)
ThrustmasterGas             // Акселератор (0–1)
ThrustmasterBrake           // Брус (0–1, инвертированный)
ThrustmasterButtonA         // Кнопка A на ободе
ThrustmasterBoost           // Форсаж (Left Shift или кнопка F5)
```

### Шаг 2: Назначить кнопки

Для полного функционала используйте [Thrustmaster Flight Utility](https://www.thrustmaster.com/it/en/products/flightsim-stick-t-16000m):
1. Установите драйверы Thrustmaster
2. Выполните калибровку ручки
3. Назначьте кнопки обода (A, D, F5 и т.д.)

---

## События и callbacks

### InputManager.ActiveDevice

Текущий приоритетный источник ввода:
- `"MOZA"` — MOZA руль активен
- `"THRUSTMASTER"` — Thrustmaster активен
- `"KEYBOARD"` — клавиатура
- `"SLEW"` — тестовый режим

**Пример использования в UI:**
```csharp
string device = InputManager.GetCurrentDevice();
Debug.Log($"Управление: {device}");
```

---

## Типичные сценарии настройки

### Сценарий 1: Один оператор, один руль (MOZA)

```csharp
useMoza = true;
useThrustmaster = false;
enableSlew = false;
```

### Сценарий 2: Два оператора, два руля (MOZA + Thrustmaster)

```csharp
useMoza = true;
useThrustmaster = true;
primaryDevicePriority = 1;   // MOZA управляет кораблём
thrustmasterBlend = 0f;      // Руление только от MOZA
pedalBlend = 1f;             // Педали суммируются
```

### Сценарий 3: Только Thrustmaster (нет MOZA)

```csharp
useMoza = false;
useThrustmaster = true;
enableSlew = false;
primaryDevicePriority = 2;
```

### Сценарий 4: Тестирование без рулей

```csharp
enableSlew = true;
// Рули не нужны — управление через WASD
```

---

## Решение проблем

### Проблема: Оба руля мешают друг другу

**Решение:**
```csharp
thrustmasterBlend = 0f;   // Руление только от MOZA
pedalBlend = 1f;          // Педали суммируются
```

### Проблема: Thrustmaster "дергается"

**Решение:**
```csharp
// В ThrustMasterInput.cs
deadzone = 0.25f;         // Увеличить мёртвую зону
```

### Проблема: Тангаж от ручки слишком резкий

**Решение:**
```csharp
pitchRamp = 1.5f;         // Замедлить нарастание тангажа
```

### Проблема: Рыскание от руля слишком сильное

**Решение:**
```csharp
yawFromStick = 0.2f;      // Уменьшить влияние на рыскание
```

---

## Чеклист настройки

- [ ] `MozaShipInput` добавлен в сцену (если используется MOZA)
- [ ] `ThrustMasterInput` добавлен в сцену (если используется Thrustmaster)
- [ ] Оси настроены в Unity Input Manager (для Thrustmaster)
- [ ] `InputManager` настроен (выбран приоритетный источник)
- [ ] Проверено руление от активного устройства
- [ ] Проверены педали (акселератор, брус)
- [ ] Проверены кнопки обода/лепестков
- [ ] Тестирование без рулей (Slew Mode) пройдено

---

## Дополнительные ресурсы

- [`ThrustmasterSetup.md`](<SpaceVR-Vault/ThrustmasterSetup.md>) — детальный гайд по Thrustmaster
- [`PlatformMotionCue.md`](<SpaceVR-Vault/PlatformMotionCue.md>) — настройка платформы 4DOF
- [`ShipMalfunctions.md`](<SpaceVR-Vault/ShipMalfunctions.md>) — неисправности корабля

---

## Изменения в системе неисправностей корабля ⚠️

- **Случайные поломки отключены по умолчанию** (`randomFaults = false`) — комфорт для тестов
- Для включения случайных поломок: `ShipMalfunctions.Instance.randomFaults = true`
- Постоянные эффекты (увод, вибрация) работают всегда

## Примечания

1. **Thrustmaster Stick** — ручка даёт тангаж и рыскание одновременно (отличается от MOZA, где руль только рыскание)
2. **Объединение педалей** — полезно для стендов с двумя рулями (каждый оператор управляет своими педалями)
3. **Форсаж (Boost)** — по умолчанию Left Shift или кнопка F5 на ободе Thrustmaster
4. **Шифтер** — если подключен, передаёт Gear в `ThrustMasterInput.Gear` (0–6, 7 — задняя)
