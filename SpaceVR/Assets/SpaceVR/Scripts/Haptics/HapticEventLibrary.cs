using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Реестр всех тактильных ивентов жилета bHaptics TactSuit в проекте SpaceVR.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceVR/Haptics/Haptic Event Library", fileName = "HapticEventLibrary")]
    public class HapticEventLibrary : ScriptableObject
    {
        public List<HapticEventAsset> events = new List<HapticEventAsset>();

        public HapticEventAsset Find(string eventKey)
        {
            if (string.IsNullOrEmpty(eventKey) || events == null) return null;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e != null && string.Equals(e.eventKey, eventKey, StringComparison.OrdinalIgnoreCase))
                    return e;
            }
            return null;
        }
    }
}
