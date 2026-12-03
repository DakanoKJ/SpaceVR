using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Медленное случайное вращение и дрейф астероида. Крупные вращаются медленнее.
    /// </summary>
    public class AsteroidSpin : MonoBehaviour
    {
        [SerializeField] private float maxSpinDegPerSec = 8f;
        [SerializeField] private float maxDriftMetersPerSec = 0.2f;
        [SerializeField] private bool randomizeOnStart = true;

        [SerializeField] private Vector3 spinAxis = Vector3.up;
        [SerializeField] private float spinSpeed = 2f;
        [SerializeField] private Vector3 drift = Vector3.zero;

        private void Start()
        {
            if (!randomizeOnStart) return;

            float size = 1f;
            var r = GetComponentInChildren<Renderer>();
            if (r != null) size = Mathf.Max(1f, r.bounds.size.magnitude);

            spinAxis = Random.onUnitSphere;
            spinSpeed = Random.Range(0.2f, 1f) * maxSpinDegPerSec / Mathf.Sqrt(size);
            drift = Random.insideUnitSphere * maxDriftMetersPerSec / Mathf.Sqrt(size);
        }

        private void Update()
        {
            transform.Rotate(spinAxis, spinSpeed * Time.deltaTime, Space.World);
            transform.position += drift * Time.deltaTime;
        }
    }
}
