using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>
    /// Ссылки на запечённые элементы префаба космической станции «Орион-7».
    /// </summary>
    public class StationView : MonoBehaviour
    {
        public Transform hangarEntrance;
        public Transform landingPad;
        public Transform rotatingRing;
        public LineRenderer tractorBeamLine;
        public LineRenderer tractorBeamCore;
        public ParticleSystem tractorParticles;
        public GameObject waypointRoot;
        public Text waypointText;
        public Light greenFlashLight;
        public List<Renderer> guidanceRenderers = new List<Renderer>();
        public List<Light> strobeLights = new List<Light>();
        public List<Collider> stationColliders = new List<Collider>();
    }
}
