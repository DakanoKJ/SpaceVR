using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Бесконечное астероидное поле: фиксированный пул астероидов вокруг игрока.
    /// Оптимизировано для VR: централизованное вращение только ближних астероидов (< 550 м),
    /// отключение теней на мелких обломках и постепенная перестановка дальних.
    /// </summary>
    public class AsteroidField : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public GameObject prefab;
            public int count = 10;
            public Vector2 scaleRange = new Vector2(0.7f, 1.4f);
        }

        public Transform player;
        public Entry[] entries;
        [Tooltip("Ближе этого к игроку при появлении не ставим, м")] public float innerRadius = 120f;
        [Tooltip("Радиус поля, м")] public float outerRadius = 1500f;
        [Tooltip("Дальше этого — переставляем, м")] public float recycleRadius = 1800f;
        [Range(0f, 1f), Tooltip("Насколько переставленные астероиды смещаются вперёд по курсу")] public float aheadBias = 0.6f;
        public int seed = 12345;
        [Tooltip("Сколько астероидов проверять за кадр")] public int checksPerFrame = 25;
        [Tooltip("Дистанция, ближе которой астероиды вращаются, м")] public float spinDistance = 550f;

        private struct AsteroidItem
        {
            public Transform t;
            public Vector3 spinAxis;
            public float spinSpeed;
        }

        private readonly List<AsteroidItem> _items = new List<AsteroidItem>();
        private Rigidbody _playerRb;
        private int _cursor;

        private void Start()
        {
            if (player == null) { Debug.LogWarning("[AsteroidField] Не задан player"); enabled = false; return; }
            _playerRb = player.GetComponentInParent<Rigidbody>();
            var state = Random.state;
            Random.InitState(seed);
            foreach (var e in entries)
            {
                if (e == null || e.prefab == null) continue;
                for (int i = 0; i < e.count; i++)
                {
                    var go = Instantiate(e.prefab, RandomPosition(false), Random.rotation, transform);
                    go.transform.localScale *= Random.Range(e.scaleRange.x, e.scaleRange.y);
                    if (go.GetComponent<Rigidbody>() == null)
                    {
                        var rb = go.AddComponent<Rigidbody>();
                        rb.isKinematic = true;   // движущимся коллайдерам нужен кинематический Rigidbody
                    }

                    // Отключаем отдельный MonoBehaviour.Update на каждом камне и тени на мелких камнях
                    var spin = go.GetComponent<AsteroidSpin>();
                    if (spin != null) spin.enabled = false;

                    float size = 2f;
                    var rend = go.GetComponentInChildren<Renderer>();
                    if (rend != null)
                    {
                        size = Mathf.Max(1f, rend.bounds.size.magnitude);
                        if (size < 18f)
                        {
                            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                    }

                    _items.Add(new AsteroidItem
                    {
                        t = go.transform,
                        spinAxis = Random.onUnitSphere,
                        spinSpeed = Random.Range(0.2f, 1f) * 8f / Mathf.Sqrt(size)
                    });
                }
            }
            Random.state = state;
        }

        private void Update()
        {
            int count = _items.Count;
            if (count == 0) return;

            Vector3 pPos = player.position;
            float r2 = recycleRadius * recycleRadius;
            float spinR2 = spinDistance * spinDistance;
            float dt = Time.deltaTime;

            // 1. Вращаем только ближние астероиды (не нагружаем PhysX на дальних в 1.5 км)
            for (int i = 0; i < count; i++)
            {
                var item = _items[i];
                if ((item.t.position - pPos).sqrMagnitude < spinR2)
                {
                    item.t.Rotate(item.spinAxis, item.spinSpeed * dt, Space.World);
                }
            }

            // 2. Постепенная перестановка улетевших астероидов вперёд по курсу
            for (int k = 0; k < checksPerFrame; k++)
            {
                _cursor = (_cursor + 1) % count;
                var t = _items[_cursor].t;
                if ((t.position - pPos).sqrMagnitude > r2)
                {
                    t.position = RandomPosition(true);
                    t.rotation = Random.rotation;
                }
            }
        }

        private Vector3 RandomPosition(bool respawn)
        {
            var dir = Random.onUnitSphere;
            float r;
            if (respawn)
            {
                if (_playerRb != null && _playerRb.linearVelocity.sqrMagnitude > 1f)
                    dir = Vector3.Slerp(dir, _playerRb.linearVelocity.normalized, aheadBias).normalized;
                r = Random.Range(outerRadius * 0.85f, outerRadius);
            }
            else
            {
                float a = innerRadius * innerRadius * innerRadius, b = outerRadius * outerRadius * outerRadius;
                r = Mathf.Pow(Mathf.Lerp(a, b, Random.value), 1f / 3f);
            }
            return player.position + dir * r;
        }
    }
}
