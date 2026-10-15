using System;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Плавающий ноль: когда корабль улетает далеко, весь мир сдвигается обратно к (0,0,0).
    /// Без этого на больших расстояниях из-за точности float начинается дрожание картинки.
    /// </summary>
    public class FloatingOrigin : MonoBehaviour
    {
        public Transform target;
        [Tooltip("Расстояние от нуля, после которого мир сдвигается, м")] public float threshold = 2000f;

        public static event Action<Vector3> Shifted;

        private void LateUpdate()
        {
            if (target == null) return;
            var p = target.position;
            if (p.sqrMagnitude < threshold * threshold) return;
            var delta = -p;

            foreach (var go in gameObject.scene.GetRootGameObjects())
                go.transform.position += delta;

            var buf = new ParticleSystem.Particle[256];
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
                if (buf.Length < ps.main.maxParticles) buf = new ParticleSystem.Particle[ps.main.maxParticles];
                int n = ps.GetParticles(buf);
                for (int i = 0; i < n; i++) buf[i].position += delta;
                ps.SetParticles(buf, n);
            }
            Physics.SyncTransforms();
            Shifted?.Invoke(delta);
        }
    }
}
