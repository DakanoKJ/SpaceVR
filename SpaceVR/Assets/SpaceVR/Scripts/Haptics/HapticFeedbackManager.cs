using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Управление тактильным жилетом bHaptics TactSuit (10 игровых ивентов: 4 на базе шаблонов + 6 созданы вручную).
    /// Поддерживает:
    /// 1) Официальные ивенты из bHaptics Developer Portal (PlayParam с durationRatio = 1f, angleX, offsetY);
    /// 2) Автоматический прямой режим по 40 моторам (BhapticsLibrary.PlayMotors), работающий сразу с bHaptics Player
    ///    и его Haptic Visualizer даже без AppId/ApiKey и без физического жилета;
    /// 3) Запечённые паттерны из HapticEventLibrary и встроенный визуализатор (HapticVestVisualizer, клавиша F9).
    /// </summary>
    public static partial class HapticFeedbackManager
    {
        // --- 10 основных ивентов жилета ---
        public const string CollisionImpactEvent = "collision_impact";
        public const string BoostIgnitionEvent = "boost_ignition";
        public const string ReactorOverheatEvent = "reactor_overheat";
        public const string CoolantPurgeEvent = "coolant_purge";
        public const string TractorBeamDockingEvent = "tractor_beam_docking";
        public const string DockingTouchdownEvent = "docking_touchdown";
        public const string ShipDestroyedEvent = "ship_destroyed";
        public const string DataCollectedEvent = "data_collected";
        public const string HardBrakeEvent = "hard_brake";
        public const string RingPassEvent = "ring_pass";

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
        public static HapticEventLibrary Library { get; private set; }

        public static void SetLibrary(HapticEventLibrary library)
        {
            if (library != null) Library = library;
        }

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
        private static bool _localInitialized;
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

        /// <summary>8. Скачивание фрагмента данных с маяка завершено (восходящая волна по груди и спине).</summary>
        public static void PlayDataCollected(float intensity = 0.85f)
        {
            TriggerEvent(DataCollectedEvent, intensity, 0f, 0f, BuildDataCollectedPattern());
        }

        /// <summary>9. Резкое торможение реверсными дюзами (давление ремней безопасности по груди и плечам).</summary>
        public static void PlayHardBrake(float intensity = 0.85f)
        {
            TriggerEvent(HardBrakeEvent, intensity, 0f, 0.1f, BuildHardBrakePattern());
        }

        /// <summary>10. Пролёт сквозь энергетическое кольцо или материализация кабины (быстрая круговая волна).</summary>
        public static void PlayRingPass(float intensity = 0.8f)
        {
            TriggerEvent(RingPassEvent, intensity, 0f, 0f, BuildRingPassPattern());
        }

        // =========================================================================
        // ИНИЦИАЛИЗАЦИЯ И ОТПРАВКА В SDK2
        // =========================================================================

        public static void EnsureInitialized()
        {
            if (Library == null)
                Library = Resources.Load<HapticEventLibrary>("SpaceVR/HapticEventLibrary");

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
            TryLocalInitialize();
        }

        private static void TryLocalInitialize()
        {
            if (_localInitialized || !PlayerAvailable || PortalConfigured || _initMethod == null) return;
            try
            {
                _initMethod.Invoke(null, new object[] { "SpaceVR_Local", "SpaceVR_Local", "{}", false });
                _localInitialized = true;
            }
            catch { }
        }

        public static void RefreshConnectionStatus()
        {
            if (!_sdkChecked) EnsureInitialized();
            if (_isAvailableMethod != null)
            {
                try { PlayerAvailable = (bool)_isAvailableMethod.Invoke(null, new object[] { false }); }
                catch { PlayerAvailable = false; }
            }
            TryLocalInitialize();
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

            if (Library != null)
            {
                var asset = Library.Find(eventId);
                if (asset != null)
                {
                    intensity *= asset.defaultIntensity;
                    if (!string.Equals(eventId, CollisionImpactEvent, StringComparison.OrdinalIgnoreCase))
                    {
                        var assetSteps = asset.ToMotorSteps();
                        if (assetSteps != null && assetSteps.Length > 0)
                            pattern = assetSteps;
                    }
                }
            }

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
    }
}
