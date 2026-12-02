using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Управление тактильным жилетом bHaptics TactSuit (7 игровых ивентов).
    /// Поддерживает:
    /// 1) Официальные ивенты из bHaptics Developer Portal (PlayParam с durationRatio = 1f, angleX, offsetY);
    /// 2) Автоматический прямой режим по 40 моторам (BhapticsLibrary.PlayMotors), работающий сразу с bHaptics Player
    ///    и его Haptic Visualizer даже без AppId/ApiKey и без физического жилета;
    /// 3) Встроенный визуализатор и лог событий (HapticVestVisualizer, клавиша F9).
    /// </summary>
    public static class HapticFeedbackManager
    {
        // --- 7 основных ивентов жилета ---
        public const string CollisionImpactEvent = "collision_impact";
        public const string BoostIgnitionEvent = "boost_ignition";
        public const string ReactorOverheatEvent = "reactor_overheat";
        public const string CoolantPurgeEvent = "coolant_purge";
        public const string TractorBeamDockingEvent = "tractor_beam_docking";
        public const string DockingTouchdownEvent = "docking_touchdown";
        public const string ShipDestroyedEvent = "ship_destroyed";

        // Обратная совместимость со старыми именами констант
        public const string CollisionFrontEvent = CollisionImpactEvent;
        public const string CollisionBackEvent = CollisionImpactEvent;
        public const string CollisionLeftEvent = CollisionImpactEvent;
        public const string CollisionRightEvent = CollisionImpactEvent;
        public const string EngineSurgeEvent = BoostIgnitionEvent;

        public const int VestMotorCount = 40; // 0..19 Front (4x5), 20..39 Back (4x5)

        public static bool Enabled = true;
        public static float MasterIntensity = 1.0f;
        public static bool LogEventsToConsole = false;

        // --- Данные для визуализатора / тестирования без жилета ---
        public static readonly float[] CurrentMotors = new float[VestMotorCount];
        public static string LastEventName { get; private set; } = "—";
        public static float LastEventTime { get; private set; } = -100f;
        public static float LastAngleX { get; private set; }
        public static float LastIntensity { get; private set; }
        public static bool PlayerAvailable { get; private set; }
        public static int ConnectedDeviceCount { get; private set; }
        public static bool PortalConfigured { get; private set; }
        public static readonly List<string> EventHistory = new List<string>(16);

        public static event Action<string, float, float> OnEventPlayed;

        internal struct MotorStep
        {
            public int[] Motors;
            public int DurationMs;
        }

        private static bool _sdkChecked;
        private static MethodInfo _playParam;
        private static MethodInfo _playMotors;
        private static MethodInfo _isAvailableMethod;
        private static MethodInfo _initMethod;
        private static MethodInfo _getDevicesMethod;
        private static HashSet<string> _portalEventKeys;
        private static bool _warningShown;
        private static HapticVestVisualizer _runner;

        // =========================================================================
        // 7 ПУБЛИЧНЫХ МЕТОДОВ ИВЕНТОВ
        // =========================================================================

        /// <summary>1. Столкновение. direction — вектор от центра корабля к точке удара (x вправо, y вверх, z вперёд).</summary>
        public static void PlayCollision(Vector3 direction, float deltaV = 8f)
        {
            float intensity = Mathf.Clamp(deltaV / 10f, 0.35f, 1.0f);
            float angleX = DirectionToAngleX(direction);
            float offsetY = Mathf.Clamp(direction.y * 0.5f, -0.5f, 0.5f);
            TriggerEvent(CollisionImpactEvent, intensity, angleX, offsetY, BuildCollisionPattern(direction));
        }

        public static void PlayCollisionFront(float intensity = 1f) => PlayCollision(Vector3.forward, intensity * 10f);
        public static void PlayCollisionBack(float intensity = 1f) => PlayCollision(Vector3.back, intensity * 10f);
        public static void PlayCollisionLeft(float intensity = 1f) => PlayCollision(Vector3.left, intensity * 10f);
        public static void PlayCollisionRight(float intensity = 1f) => PlayCollision(Vector3.right, intensity * 10f);

        /// <summary>2. Включение форсажа (вдавливание в кресло по спине + рокот по груди).</summary>
        public static void PlayBoostIgnition(float intensity = 1f)
        {
            TriggerEvent(BoostIgnitionEvent, intensity, 180f, 0f, BuildBoostPattern());
        }

        public static void PlayEngineSurge() => PlayBoostIgnition(0.85f);

        /// <summary>3. Перегрев реактора (тревожный двойной пульс в груди и между лопатками).</summary>
        public static void PlayReactorOverheat(float intensity = 1f)
        {
            TriggerEvent(ReactorOverheatEvent, intensity, 0f, 0f, BuildOverheatPattern());
        }

        /// <summary>4. Аварийная продувка хладагента (волна сверху вниз по груди и спине).</summary>
        public static void PlayCoolantPurge(float intensity = 1f)
        {
            TriggerEvent(CoolantPurgeEvent, intensity, 0f, 0f, BuildCoolantPattern());
        }

        /// <summary>5. Захват втягивающим лучом станции (спиральная волна снизу вверх).</summary>
        public static void PlayTractorBeamDocking(float intensity = 1f)
        {
            TriggerEvent(TractorBeamDockingEvent, intensity, 0f, 0f, BuildTractorPattern());
        }

        /// <summary>6. Касание посадочной палубы или пролёт сквозь кольцо.</summary>
        public static void PlayDockingTouchdown(float intensity = 1f)
        {
            TriggerEvent(DockingTouchdownEvent, intensity, 0f, -0.25f, BuildTouchdownPattern());
        }

        /// <summary>7. Критическое разрушение / взрыв корпуса корабля.</summary>
        public static void PlayShipDestroyed(float intensity = 1f)
        {
            TriggerEvent(ShipDestroyedEvent, intensity, 0f, 0f, BuildDestroyedPattern());
        }

        // =========================================================================
        // ИНИЦИАЛИЗАЦИЯ И ОТПРАВКА В SDK2
        // =========================================================================

        public static void EnsureInitialized()
        {
            if (_sdkChecked) return;
            _sdkChecked = true;

            Type libType = null;
            Type settingsType = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (libType == null)
                {
                    try { libType = asm.GetType("Bhaptics.SDK2.BhapticsLibrary", false); } catch { }
                }
                if (settingsType == null)
                {
                    try { settingsType = asm.GetType("Bhaptics.SDK2.BhapticsSettings", false); } catch { }
                }
                if (libType != null && settingsType != null) break;
            }

            if (libType == null) return;

            _playParam = libType.GetMethod("PlayParam", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int) }, null);
            _playMotors = libType.GetMethod("PlayMotors", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(int), typeof(int[]), typeof(int) }, null);
            _isAvailableMethod = libType.GetMethod("IsBhapticsAvailable", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(bool) }, null);
            _initMethod = libType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(string), typeof(string), typeof(bool) }, null);
            _getDevicesMethod = libType.GetMethod("GetDevices", BindingFlags.Public | BindingFlags.Static, null,
                Type.EmptyTypes, null);

            // Проверяем, привязан ли портал в BhapticsSettings
            _portalEventKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (settingsType != null)
            {
                try
                {
                    var instProp = settingsType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                    var settings = instProp?.GetValue(null);
                    if (settings != null)
                    {
                        var appId = settingsType.GetProperty("AppId")?.GetValue(settings) as string;
                        PortalConfigured = !string.IsNullOrEmpty(appId);

                        var eventData = settingsType.GetProperty("EventData")?.GetValue(settings) as IEnumerable;
                        if (eventData != null)
                        {
                            foreach (var item in eventData)
                            {
                                var key = item?.GetType().GetField("key")?.GetValue(item) as string;
                                if (!string.IsNullOrEmpty(key)) _portalEventKeys.Add(key);
                            }
                        }
                    }
                }
                catch { }
            }

            RefreshConnectionStatus();

            // Если bHaptics Player установлен, но AppId не задан (BhapticsSDK2 пропустил init),
            // выполняем локальную инициализацию, чтобы PlayMotors сразу работал с Haptic Visualizer и жилетом.
            if (PlayerAvailable && !PortalConfigured && _initMethod != null)
            {
                try
                {
                    _initMethod.Invoke(null, new object[] { "SpaceVR_Local", "SpaceVR_Local", "{}", false });
                }
                catch { }
            }
        }

        public static void RefreshConnectionStatus()
        {
            if (!_sdkChecked) EnsureInitialized();
            if (_isAvailableMethod != null)
            {
                try { PlayerAvailable = (bool)_isAvailableMethod.Invoke(null, new object[] { false }); }
                catch { PlayerAvailable = false; }
            }
            if (PlayerAvailable && _getDevicesMethod != null)
            {
                try
                {
                    var list = _getDevicesMethod.Invoke(null, null) as ICollection;
                    ConnectedDeviceCount = list != null ? list.Count : 0;
                }
                catch { ConnectedDeviceCount = 0; }
            }
            else
            {
                ConnectedDeviceCount = 0;
            }
        }

        internal static void RegisterRunner(HapticVestVisualizer runner) => _runner = runner;

        private static void TriggerEvent(string eventId, float intensity, float angleX, float offsetY, MotorStep[] pattern)
        {
            if (!Enabled || string.IsNullOrEmpty(eventId)) return;
            EnsureInitialized();

            float finalIntensity = Mathf.Clamp(intensity * MasterIntensity, 0.05f, 1.5f);
            LastEventName = eventId;
            LastEventTime = Time.unscaledTime;
            LastAngleX = angleX;
            LastIntensity = finalIntensity;

            string logEntry = $"[{Time.unscaledTime:0.0}s] {eventId} (int={finalIntensity:0.00}, ang={angleX:0}°)";
            EventHistory.Insert(0, logEntry);
            if (EventHistory.Count > 10) EventHistory.RemoveAt(EventHistory.Count - 1);

            if (LogEventsToConsole) Debug.Log("[SpaceVR Haptics] " + logEntry);
            OnEventPlayed?.Invoke(eventId, finalIntensity, angleX);

            // 1. Если событие задеплоено в bHaptics Portal — запускаем официальным PlayParam (duration = 1.0f как множитель длительности)
            bool playedViaPortal = false;
            if (PortalConfigured && _portalEventKeys != null && _portalEventKeys.Contains(eventId) && _playParam != null && PlayerAvailable)
            {
                try
                {
                    int reqId = (int)_playParam.Invoke(null, new object[] { eventId, finalIntensity, 1.0f, angleX, offsetY, -1 });
                    playedViaPortal = reqId >= 0;
                }
                catch (Exception e)
                {
                    WarnOnce(e);
                }
            }

            // 2. Воспроизводим 40-моторный паттерн для встроенного визуализатора и для bHaptics Player (если портал не проиграл)
            bool sendDirectMotors = !playedViaPortal && PlayerAvailable && _playMotors != null;
            if (_runner != null && _runner.isActiveAndEnabled)
            {
                _runner.PlayPattern(pattern, finalIntensity, sendDirectMotors);
            }
            else if (pattern != null && pattern.Length > 0)
            {
                SendMotorsFrame(pattern[0].Motors, pattern[0].DurationMs, finalIntensity, sendDirectMotors);
            }
        }

        internal static void SendMotorsFrame(int[] rawMotors, int durationMs, float intensityMul, bool sendToSdk)
        {
            if (rawMotors == null || rawMotors.Length != VestMotorCount) return;

            var scaled = new int[VestMotorCount];
            for (int i = 0; i < VestMotorCount; i++)
            {
                int v = Mathf.Clamp(Mathf.RoundToInt(rawMotors[i] * intensityMul), 0, 100);
                scaled[i] = v;
                if (v > CurrentMotors[i]) CurrentMotors[i] = v;
            }

            if (sendToSdk && _playMotors != null)
            {
                try
                {
                    // PositionType.Vest == 0
                    _playMotors.Invoke(null, new object[] { 0, scaled, Mathf.Max(100, durationMs) });
                }
                catch (Exception e)
                {
                    WarnOnce(e);
                }
            }
        }

        private static void WarnOnce(Exception e)
        {
            if (_warningShown) return;
            _warningShown = true;
            Debug.LogWarning("SpaceVR: ошибка отправки сигнала bHaptics: " + e.Message);
        }

        private static float DirectionToAngleX(Vector3 dir)
        {
            // x вправо, z вперёд -> bHaptics angleX против часовой (0=перед, 90=лево, 180=спина, 270=право)
            if (dir.x * dir.x + dir.z * dir.z < 1e-4f) return 0f;
            float deg = Mathf.Atan2(-dir.x, dir.z) * Mathf.Rad2Deg;
            return (deg + 360f) % 360f;
        }

        // =========================================================================
        // ГЕНЕРАТОРЫ 40-МОТОРНЫХ ПАТТЕРНОВ ДЛЯ 7 ИВЕНТОВ
        // Front: индексы 0..19 (row 0..4 * 4 + col 0..3)
        // Back:  индексы 20..39 (20 + row 0..4 * 4 + col 0..3)
        // =========================================================================

        private static void SetMotor(int[] m, bool back, int row, int col, int val)
        {
            if (row < 0 || row > 4 || col < 0 || col > 3) return;
            int idx = (back ? 20 : 0) + row * 4 + col;
            if (val > m[idx]) m[idx] = Mathf.Clamp(val, 0, 100);
        }

        private static void SetRow(int[] m, bool front, bool back, int row, int val)
        {
            for (int c = 0; c < 4; c++)
            {
                if (front) SetMotor(m, false, row, c, val);
                if (back) SetMotor(m, true, row, c, val);
            }
        }

        private static MotorStep[] BuildCollisionPattern(Vector3 dir)
        {
            int centerRow = Mathf.Clamp(Mathf.RoundToInt(2f - dir.y * 2f), 0, 4);
            bool sideHit = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
            bool backHit = !sideHit && dir.z < 0f;
            bool leftHit = sideHit && dir.x < 0f;

            var f1 = new int[VestMotorCount];
            var f2 = new int[VestMotorCount];
            var f3 = new int[VestMotorCount];

            if (sideHit)
            {
                int colF = leftHit ? 0 : 3;
                int colB = leftHit ? 3 : 0; // на спине лево/право зеркально относительно вида со спины
                int colF2 = leftHit ? 1 : 2;
                int colB2 = leftHit ? 2 : 1;
                for (int r = centerRow - 1; r <= centerRow + 1; r++)
                {
                    SetMotor(f1, false, r, colF, 100);
                    SetMotor(f1, true, r, colB, 100);
                    SetMotor(f2, false, r, colF2, 65);
                    SetMotor(f2, true, r, colB2, 65);
                }
                for (int r = 0; r < 5; r++)
                {
                    SetMotor(f3, false, r, colF, 28);
                    SetMotor(f3, true, r, colB, 28);
                }
            }
            else
            {
                for (int r = centerRow - 1; r <= centerRow + 1; r++)
                    for (int c = 1; c <= 2; c++)
                        SetMotor(f1, backHit, r, c, 100);

                for (int r = centerRow - 2; r <= centerRow + 2; r++)
                    for (int c = 0; c < 4; c++)
                        SetMotor(f2, backHit, r, c, 60);

                for (int r = 0; r < 5; r++)
                {
                    SetMotor(f3, backHit, r, 0, 25);
                    SetMotor(f3, backHit, r, 3, 25);
                }
            }

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 110 },
                new MotorStep { Motors = f2, DurationMs = 110 },
                new MotorStep { Motors = f3, DurationMs = 110 }
            };
        }

        private static MotorStep[] BuildBoostPattern()
        {
            var f1 = new int[VestMotorCount];
            SetRow(f1, false, true, 4, 95);
            SetRow(f1, false, true, 3, 85);

            var f2 = new int[VestMotorCount];
            SetRow(f2, false, true, 2, 95);
            SetRow(f2, false, true, 1, 90);
            SetMotor(f2, false, 2, 1, 35); SetMotor(f2, false, 2, 2, 35);

            var f3 = new int[VestMotorCount];
            SetRow(f3, false, true, 0, 85);
            SetRow(f3, false, true, 1, 70);
            SetRow(f3, true, false, 3, 40);

            var f4 = new int[VestMotorCount];
            for (int r = 0; r < 5; r++) SetRow(f4, false, true, r, 28);

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 120 },
                new MotorStep { Motors = f2, DurationMs = 140 },
                new MotorStep { Motors = f3, DurationMs = 150 },
                new MotorStep { Motors = f4, DurationMs = 150 }
            };
        }

        private static MotorStep[] BuildOverheatPattern()
        {
            var f1 = new int[VestMotorCount];
            SetMotor(f1, false, 1, 1, 95); SetMotor(f1, false, 1, 2, 95);
            SetMotor(f1, false, 2, 1, 95); SetMotor(f1, false, 2, 2, 95);
            SetMotor(f1, true, 1, 1, 55); SetMotor(f1, true, 1, 2, 55);

            var f2 = new int[VestMotorCount];
            SetMotor(f2, false, 2, 1, 15); SetMotor(f2, false, 2, 2, 15);

            var f3 = new int[VestMotorCount];
            for (int r = 1; r <= 3; r++)
                for (int c = 0; c < 4; c++)
                    SetMotor(f3, false, r, c, (c == 1 || c == 2) ? 100 : 60);
            SetMotor(f3, true, 1, 1, 65); SetMotor(f3, true, 1, 2, 65);
            SetMotor(f3, true, 2, 1, 65); SetMotor(f3, true, 2, 2, 65);

            var f4 = new int[VestMotorCount];
            SetMotor(f4, false, 1, 1, 25); SetMotor(f4, false, 1, 2, 25);
            SetMotor(f4, false, 2, 1, 25); SetMotor(f4, false, 2, 2, 25);

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 120 },
                new MotorStep { Motors = f2, DurationMs = 110 },
                new MotorStep { Motors = f3, DurationMs = 160 },
                new MotorStep { Motors = f4, DurationMs = 180 }
            };
        }

        private static MotorStep[] BuildCoolantPattern()
        {
            var steps = new MotorStep[5];
            for (int r = 0; r < 5; r++)
            {
                var frame = new int[VestMotorCount];
                SetRow(frame, true, true, r, 85);
                if (r > 0) SetRow(frame, true, true, r - 1, 38);
                steps[r] = new MotorStep { Motors = frame, DurationMs = 120 };
            }
            return steps;
        }

        private static MotorStep[] BuildTractorPattern()
        {
            var steps = new MotorStep[6];
            for (int s = 0; s < 5; s++)
            {
                int r = 4 - s;
                var frame = new int[VestMotorCount];
                int cA = s % 4;
                int cB = (s + 1) % 4;
                SetRow(frame, true, true, r, 45);
                SetMotor(frame, false, r, cA, 90);
                SetMotor(frame, false, r, cB, 90);
                SetMotor(frame, true, r, 3 - cA, 90);
                SetMotor(frame, true, r, 3 - cB, 90);
                steps[s] = new MotorStep { Motors = frame, DurationMs = 140 };
            }
            var endFrame = new int[VestMotorCount];
            SetRow(endFrame, true, true, 0, 55);
            SetMotor(endFrame, false, 1, 0, 45); SetMotor(endFrame, false, 1, 3, 45);
            SetMotor(endFrame, true, 1, 0, 45); SetMotor(endFrame, true, 1, 3, 45);
            steps[5] = new MotorStep { Motors = endFrame, DurationMs = 180 };
            return steps;
        }

        private static MotorStep[] BuildTouchdownPattern()
        {
            var f1 = new int[VestMotorCount];
            SetRow(f1, true, true, 4, 90);
            SetRow(f1, true, true, 3, 75);

            var f2 = new int[VestMotorCount];
            SetRow(f2, true, true, 2, 48);

            var f3 = new int[VestMotorCount];
            for (int r = 2; r <= 4; r++)
            {
                SetMotor(f3, false, r, 0, 30); SetMotor(f3, false, r, 3, 30);
                SetMotor(f3, true, r, 0, 30); SetMotor(f3, true, r, 3, 30);
            }

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 110 },
                new MotorStep { Motors = f2, DurationMs = 110 },
                new MotorStep { Motors = f3, DurationMs = 120 }
            };
        }

        private static MotorStep[] BuildDestroyedPattern()
        {
            var f1 = new int[VestMotorCount];
            for (int r = 1; r <= 3; r++)
                for (int c = 1; c <= 2; c++)
                {
                    SetMotor(f1, false, r, c, 100);
                    SetMotor(f1, true, r, c, 100);
                }

            var f2 = new int[VestMotorCount];
            for (int i = 0; i < VestMotorCount; i++) f2[i] = 100;

            var f3 = new int[VestMotorCount];
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 4; c++)
                {
                    bool edge = r == 0 || r == 4 || c == 0 || c == 3;
                    SetMotor(f3, false, r, c, edge ? 85 : 40);
                    SetMotor(f3, true, r, c, edge ? 85 : 40);
                }

            var f4 = new int[VestMotorCount];
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 4; c++)
                    if ((r + c) % 2 == 0)
                    {
                        SetMotor(f4, false, r, c, 55);
                        SetMotor(f4, true, r, c, 55);
                    }

            var f5 = new int[VestMotorCount];
            for (int i = 0; i < VestMotorCount; i++) f5[i] = 22;

            return new[]
            {
                new MotorStep { Motors = f1, DurationMs = 140 },
                new MotorStep { Motors = f2, DurationMs = 180 },
                new MotorStep { Motors = f3, DurationMs = 200 },
                new MotorStep { Motors = f4, DurationMs = 200 },
                new MotorStep { Motors = f5, DurationMs = 220 }
            };
        }
    }
}
