using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Трасса из светящихся колец впереди корабля. Кольцо засчитывается при пролёте сквозь его плоскость
    /// внутри радиуса. Следующее кольцо — голубое, остальные — тусклые, пройденные — зелёные.
    /// Таймер запускается на первом кольце; после последнего — результат и новая трасса.
    /// </summary>
    public class RingCourse : MonoBehaviour
    {
        public static RingCourse Instance { get; private set; }

        public ShipFlightController ship;
        public int ringCount = 10;
        [Tooltip("Радиус кольца (внутренний проём), м")] public float ringRadius = 20f;
        public float tubeRadius = 0.9f;
        [Tooltip("Расстояние между кольцами, м")] public float spacing = 350f;
        [Tooltip("Первое кольцо на таком расстоянии, м")] public float firstDistance = 250f;
        [Tooltip("Наибольший увод в сторону между соседними кольцами, град")] public float maxTurn = 8f;
        [Tooltip("Наибольший подъём/спуск между соседними кольцами, град")] public float maxPitchTurn = 4f;
        [Tooltip("Предельный наклон трассы к горизонту, град — трасса не ныряет и не уходит в зенит")] public float maxPathPitch = 15f;
        [Tooltip("Убирать астероиды ближе этого к кольцу, м")] public float clearRadius = 45f;
        public int seed = 2026;
        [Tooltip("Отремонтировать корпус за кольцо")] public float repairPerRing = 5f;

        public int Passed { get; private set; }
        public int Total => _rings.Count;
        public bool Running { get; private set; }
        public bool Finished { get; private set; }
        public float ElapsedTime => Running ? Time.time - _startTime : _lastTime;
        public float BestTime { get; private set; } = -1f;
        public Transform NextRing => Passed < _rings.Count ? _rings[Passed].t : null;
        public float NextDistance => NextRing != null && ship != null ? Vector3.Distance(ship.transform.position, NextRing.position) : -1f;

        private class Ring { public Transform t; public Renderer r; public bool done; public float prevSide; public bool hasPrev; }
        private readonly List<Ring> _rings = new List<Ring>();
        private Material _matNext, _matIdle, _matDone;
        private float _startTime, _lastTime;
        private Mesh _mesh;
        private int _round;
        private ShipDamage _damage;

        private void Awake()
        {
            Instance = this;
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            _mesh = BuildTorus(ringRadius + tubeRadius, tubeRadius, 64, 12);
            _matNext = MakeMat(new Color(0.2f, 0.85f, 1f), 6f);
            _matIdle = MakeMat(new Color(0.6f, 0.65f, 0.75f), 0.6f);
            _matDone = MakeMat(new Color(0.25f, 1f, 0.35f), 2.5f);
        }

        private void OnEnable()
        {
            foreach (var r in _rings) if (r.t != null) r.t.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            Running = false;
            Finished = false;
            foreach (var r in _rings) if (r.t != null) r.t.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_damage != null) _damage.OnRespawned -= OnShipRespawned;
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            yield return null;   // поле астероидов успевает расставиться
            if (ship == null) yield break;
            _damage = ship.GetComponent<ShipDamage>();
            if (_damage != null) _damage.OnRespawned += OnShipRespawned;
            Build(ship.transform.position, ship.ForwardWorld);
        }

        private void OnShipRespawned()
        {
            if (isActiveAndEnabled && ship != null)
                Build(ship.transform.position, ship.ForwardWorld);
        }

        public void Build(Vector3 from, Vector3 dir)
        {
            foreach (var r in _rings) if (r.t != null) Destroy(r.t.gameObject);
            _rings.Clear();
            Passed = 0; Running = false; Finished = false;
            var rnd = new System.Random(seed + _round++);
            var up = Vector3.up;
            dir = dir.normalized;
            var p = from + dir * firstDistance;
            for (int i = 0; i < ringCount; i++)
            {
                var go = new GameObject($"Ring_{i + 1:00}");
                go.transform.SetParent(transform, true);
                go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir, up));
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rings.Add(new Ring { t = go.transform, r = mr });
                ClearAsteroids(p);

                // следующее кольцо: плавный поворот трассы, без нырков
                float yaw = ((float)rnd.NextDouble() * 2f - 1f) * maxTurn;
                float pitch = ((float)rnd.NextDouble() * 2f - 1f) * maxPitchTurn;
                var right = Vector3.Cross(up, dir).normalized;
                float slope = Mathf.Asin(Mathf.Clamp(Vector3.Dot(dir, up), -1f, 1f)) * Mathf.Rad2Deg;   // наклон трассы к горизонту
                pitch = Mathf.Clamp(pitch, -maxPathPitch - slope, maxPathPitch - slope);
                dir = (Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, right) * dir).normalized;
                p += dir * spacing;
            }
            Paint();
        }

        private void ClearAsteroids(Vector3 p)
        {
            var field = FindAnyObjectByType<AsteroidField>();
            if (field == null) return;
            foreach (Transform a in field.transform)
            {
                var d = a.position - p;
                float need = clearRadius + a.lossyScale.magnitude * 3f;
                if (d.sqrMagnitude < need * need)
                    a.position = p + (d.sqrMagnitude > 1f ? d.normalized : Random.onUnitSphere) * need;
            }
        }

        private void Update()
        {
            if (ship == null || Passed >= _rings.Count) return;
            var ring = _rings[Passed];
            var t = ring.t;
            var local = t.InverseTransformPoint(ship.transform.position);
            float side = local.z;
            if (ring.hasPrev && ring.prevSide < 0f && side >= 0f)
            {
                // пересекли плоскость кольца — внутри ли проёма?
                if (new Vector2(local.x, local.y).magnitude <= ringRadius) Pass();
            }
            ring.prevSide = side; ring.hasPrev = true;
        }

        private void Pass()
        {
            var ring = _rings[Passed];
            ring.done = true;
            if (Passed == 0) { Running = true; _startTime = Time.time; }
            Passed++;
            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayRing();
            HapticFeedbackManager.PlayRingPass(0.8f);
            if (PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.AddImpulse(1.5f, 0f);
            var dmg = ship.GetComponent<ShipDamage>();
            if (dmg != null) dmg.Repair(repairPerRing);
            if (Passed >= _rings.Count)
            {
                _lastTime = Time.time - _startTime;
                Running = false; Finished = true;
                if (BestTime < 0f || _lastTime < BestTime) BestTime = _lastTime;
                if (GameMenuManager.Instance != null)
                {
                    GameMenuManager.Instance.ShowDebriefing(
                        true,
                        _lastTime,
                        100f,
                        dmg != null ? dmg.Hull01 * 100f : 100f,
                        ship.MaxSpeedNow,
                        null,
                        Passed,
                        Total);
                }
                else
                {
                    StartCoroutine(NextRound());
                }
            }
            Paint();
        }

        private IEnumerator NextRound()
        {
            yield return new WaitForSeconds(5f);
            if (ship != null) Build(ship.transform.position, ship.ForwardWorld);
        }

        private void Paint()
        {
            for (int i = 0; i < _rings.Count; i++)
                _rings[i].r.sharedMaterial = _rings[i].done ? _matDone : i == Passed ? _matNext : _matIdle;
        }

        private static Material MakeMat(Color c, float emission)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.SetColor("_BaseColor", c * 0.2f);
            m.SetColor("_Color", c * 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
            m.SetFloat("_Smoothness", 0.6f);
            m.SetFloat("_Metallic", 0.8f);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Тор в плоскости XY (проём смотрит вдоль Z).</summary>
        private static Mesh BuildTorus(float R, float r, int seg, int side)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= side; j++)
                {
                    float b = j * Mathf.PI * 2f / side;
                    var nn = c * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    v.Add(c * R + nn * r); n.Add(nn);
                }
            }
            int w = side + 1;
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    int a0 = i * w + j, a1 = (i + 1) * w + j;
                    tri.Add(a0); tri.Add(a1); tri.Add(a0 + 1);
                    tri.Add(a1); tri.Add(a1 + 1); tri.Add(a0 + 1);
                }
            var m = new Mesh { name = "Ring" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
