using System;
using System.Reflection;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Небольшая обёртка над bHaptics SDK2. Игровая логика не зависит от установленного плагина:
    /// без пакета Bhaptics и подключённого устройства методы безопасно ничего не делают.
    /// В bHaptics Portal нужно создать события с ключами ниже.
    /// </summary>
    public static class HapticFeedbackManager
    {
        public const string CollisionFrontEvent = "CollisionFront";
        public const string CollisionBackEvent = "CollisionBack";
        public const string CollisionLeftEvent = "CollisionLeft";
        public const string CollisionRightEvent = "CollisionRight";
        public const string ReactorOverheatEvent = "ReactorOverheat";
        public const string EngineSurgeEvent = "EngineSurge";
        public const string CoolantPurgeEvent = "CoolantPurge";
        public const string TractorBeamDockingEvent = "TractorBeamDocking";

        public static bool Enabled = true;

        private static MethodInfo _playParam;
        private static bool _warningShown;

        // 1. Столкновения. direction — направление от центра корабля к точке контакта
        // в локальных осях: x вправо, y вверх, z вперёд.
        public static void PlayCollision(Vector3 direction)
        {
            if (Mathf.Abs(direction.x) > Mathf.Abs(direction.z))
                Play(direction.x < 0f ? CollisionLeftEvent : CollisionRightEvent, 1f, 0.18f);
            else
                Play(direction.z < 0f ? CollisionBackEvent : CollisionFrontEvent, 1f, 0.18f);
        }

        public static void PlayCollisionFront() => Play(CollisionFrontEvent, 1f, 0.18f);
        public static void PlayCollisionBack() => Play(CollisionBackEvent, 1f, 0.18f);
        public static void PlayCollisionLeft() => Play(CollisionLeftEvent, 1f, 0.18f);
        public static void PlayCollisionRight() => Play(CollisionRightEvent, 1f, 0.18f);

        // 2. Перегрев реактора.
        public static void PlayReactorOverheat() => Play(ReactorOverheatEvent, 1f, 0.55f);

        // 3. Помпаж двигателя.
        public static void PlayEngineSurge() => Play(EngineSurgeEvent, 1f, 0.22f);

        // 4. Аварийная продувка хладагента.
        public static void PlayCoolantPurge() => Play(CoolantPurgeEvent, 1f, 0.25f);

        // 5. Захват тракторным лучом и стыковка.
        public static void PlayTractorBeamDocking() => Play(TractorBeamDockingEvent, 1f, 0.45f);

        private static void Play(string eventId, float intensity, float duration)
        {
            if (!Enabled || string.IsNullOrEmpty(eventId)) return;

            if (_playParam == null) _playParam = FindPlayParam();
            if (_playParam == null) return; // Плагин bHaptics не импортирован.

            try
            {
                // Bhaptics.SDK2.BhapticsLibrary.PlayParam(
                // eventId, intensity, duration, angleX, offsetY, requestId)
                _playParam.Invoke(null, new object[] { eventId, intensity, duration, 0f, 0f, -1 });
            }
            catch (Exception e)
            {
                if (_warningShown) return;
                _warningShown = true;
                Debug.LogWarning("SpaceVR: не удалось запустить тактильный эффект bHaptics: " + e.Message);
            }
        }

        private static MethodInfo FindPlayParam()
        {
            // Прямой compile-time reference не нужен: проект собирается и без пакета bHaptics.
            // Когда плагин импортирован, используется официальный BhapticsLibrary.PlayParam.
            var parameterTypes = new[]
            {
                typeof(string), typeof(float), typeof(float), typeof(float), typeof(float), typeof(int)
            };

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = null;
                try { type = assembly.GetType("Bhaptics.SDK2.BhapticsLibrary", false); }
                catch { /* Не мешаем игре из-за необязательного плагина. */ }

                if (type == null) continue;
                return type.GetMethod("PlayParam", BindingFlags.Public | BindingFlags.Static, null, parameterTypes, null);
            }

            return null;
        }
    }
}
