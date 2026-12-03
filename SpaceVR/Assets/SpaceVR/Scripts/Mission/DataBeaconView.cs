using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>
    /// Ссылки на запечённые элементы префаба маяка данных.
    /// </summary>
    public class DataBeaconView : MonoBehaviour
    {
        public Transform scannerRing;
        public Transform waypoint;
        public Text waypointText;
        public Light beaconLight;
        public List<Renderer> statusRenderers = new List<Renderer>();
    }
}
