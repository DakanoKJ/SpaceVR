using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Бесконечное астероидное поле: фиксированный пул астероидов вокруг игрока.
    /// Улетевшие дальше recycleRadius переставляются вперёд по курсу.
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

        private readonly List<Transform> _items = new List<Transform>();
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
                    _items.Add(go.transform);
                }
            }
            Random.state = state;
        }

        private void Update()
        {
            if (_items.Count == 0) return;
            float r2 = recycleRadius * recycleRadius;
            for (int k = 0; k < checksPerFrame; k++)
            {
                _cursor = (_cursor + 1) % _items.Count;
                var t = _items[_cursor];
                if ((t.position - player.position).sqrMagnitude > r2)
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
                // равномерно по объёму шарового слоя
                float a = innerRadius * innerRadius * innerRadius, b = outerRadius * outerRadius * outerRadius;
                r = Mathf.Pow(Mathf.Lerp(a, b, Random.value), 1f / 3f);
            }
            return player.position + dir * r;
        }
    }
}
