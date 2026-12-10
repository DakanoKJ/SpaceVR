using System;
using UnityEngine;

namespace SpaceVR
{
    public enum HapticEventOrigin
    {
        TemplateBased,
        CustomEditor
    }

    [Serializable]
    public struct HapticMotorFrame
    {
        public int durationMs;
        public int[] motors;
    }

    /// <summary>
    /// Запечённый тактильный ивент для жилета bHaptics TactSuit (40 моторов: 0..19 перед, 20..39 спина).
    /// Редактируется прямо в Инспекторе и не требует интернета или AppId для работы в плеере/сборке.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceVR/Haptics/Haptic Event", fileName = "HapticEvent")]
    public class HapticEventAsset : ScriptableObject
    {
        public string eventKey;
        public string displayName;
        public HapticEventOrigin origin = HapticEventOrigin.CustomEditor;
        public string templateSource = "";
        [Range(0.1f, 1.5f)] public float defaultIntensity = 1f;
        public float defaultAngleX = 0f;
        public float defaultOffsetY = 0f;
        public HapticMotorFrame[] frames;

        internal HapticFeedbackManager.MotorStep[] ToMotorSteps()
        {
            if (frames == null || frames.Length == 0) return null;

            int valid = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i].motors != null && frames[i].motors.Length == HapticFeedbackManager.VestMotorCount)
                    valid++;
            }
            if (valid == 0) return null;

            var result = new HapticFeedbackManager.MotorStep[valid];
            int idx = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i].motors == null || frames[i].motors.Length != HapticFeedbackManager.VestMotorCount)
                    continue;
                result[idx++] = new HapticFeedbackManager.MotorStep
                {
                    Motors = frames[i].motors,
                    DurationMs = Mathf.Max(40, frames[i].durationMs)
                };
            }
            return result;
        }
    }
}
