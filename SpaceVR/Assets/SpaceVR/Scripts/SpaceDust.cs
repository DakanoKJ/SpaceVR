using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Космическая пыль вокруг пилота: неподвижные в мире частицы в кубе, который «переезжает» вместе с игроком.
    /// Даёт ощущение скорости — без неё в пустом космосе движение не видно.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class SpaceDust : MonoBehaviour
    {
        public Transform follow;
        public int count = 900;
        [Tooltip("Ребро куба с пылью, м")] public float boxSize = 70f;
        public Vector2 particleSize = new Vector2(0.03f, 0.09f);

        private ParticleSystem _ps;
        private ParticleSystem.Particle[] _parts;

        private void Start()
        {
            _ps = GetComponent<ParticleSystem>();
            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.loop = true;
            var em = _ps.emission; em.enabled = false;

            var c = follow != null ? follow.position : transform.position;
            _parts = new ParticleSystem.Particle[count];
            for (int i = 0; i < count; i++)
            {
                _parts[i].position = c + new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * (boxSize * 0.5f);
                _parts[i].startSize = Random.Range(particleSize.x, particleSize.y);
                _parts[i].startColor = new Color(0.75f, 0.85f, 1f, Random.Range(0.25f, 0.8f));
                _parts[i].startLifetime = 1e6f;
                _parts[i].remainingLifetime = 1e6f;
            }
            _ps.Play();
            _ps.SetParticles(_parts, count);
        }

        private void LateUpdate()
        {
            if (follow == null || _parts == null) return;
            var c = follow.position;
            float half = boxSize * 0.5f;
            int n = _ps.GetParticles(_parts);
            for (int i = 0; i < n; i++)
            {
                var p = _parts[i].position - c;
                p.x = Mathf.Repeat(p.x + half, boxSize) - half;
                p.y = Mathf.Repeat(p.y + half, boxSize) - half;
                p.z = Mathf.Repeat(p.z + half, boxSize) - half;
                _parts[i].position = c + p;
                _parts[i].remainingLifetime = 1e6f;
            }
            _ps.SetParticles(_parts, n);
        }
    }
}
