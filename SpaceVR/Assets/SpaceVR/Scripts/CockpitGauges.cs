using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Стрелочные приборы кабины (GAUGE_Needle_NN над GAUGE_Face_NN). Шкала 0…10 на 270°.
    /// 01 скорость, 02 обороты двигателя, 03 температура, 04 корпус (на приборной доске);
    /// 05 давление, 06 питание (левая стенка); 07 запас рабочего тела (правая стенка).
    /// Старые приборы: стрелки дрожат, при тряске прыгают, одна иногда залипает.
    /// </summary>
    public class CockpitGauges : MonoBehaviour
    {
        public ShipFlightController ship;
        [Tooltip("Угол шкалы от нуля до максимума, град")] public float sweep = 270f;
        [Tooltip("Инерция стрелок, 1/с")] public float response = 4f;

        private class Gauge { public Transform needle; public Quaternion rest; public Vector3 axisLocal; public float value, shown; }
        private readonly Dictionary<int, Gauge> _g = new Dictionary<int, Gauge>();
        private ShipDamage _dmg;
        private ShipMalfunctions _malf;
        private float _temp, _fuel = 0.85f, _stuckUntil;
        private int _stuck = -1;

        private void Start()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) { enabled = false; return; }
            _dmg = ship.GetComponent<ShipDamage>();
            _malf = ship.GetComponent<ShipMalfunctions>();
            for (int i = 1; i <= 12; i++)
            {
                var tag = i.ToString("00");
                var needle = CockpitControlsAnimator.FindDeep(ship.transform, "GAUGE_Needle_" + tag);
                var face = CockpitControlsAnimator.FindDeep(ship.transform, "GAUGE_Face_" + tag);
                if (needle == null || face == null) continue;
                var n = FaceNormal(face);
                var eye = CockpitControlsAnimator.FindDeep(ship.transform, "PILOT_EyePoint");
                if (eye != null && Vector3.Dot(n, eye.position - face.position) < 0) n = -n;
                _g[i] = new Gauge { needle = needle, rest = needle.localRotation, axisLocal = needle.parent.InverseTransformDirection(n) };
            }
        }

        private static Vector3 FaceNormal(Transform face)
        {
            var mf = face.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                var s = Vector3.zero;
                foreach (var nn in mf.sharedMesh.normals) s += nn;
                if (s.sqrMagnitude > 1e-6f) return face.TransformDirection(s.normalized).normalized;
            }
            return face.forward;
        }

        private void Set(int i, float v) { if (_g.TryGetValue(i, out var g)) g.value = Mathf.Clamp01(v); }

        private void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            float power = _malf != null ? _malf.Power : 1f;
            float shake = _malf != null ? _malf.Shake : 0.2f;
            float engine = _malf != null ? _malf.Engine : 1f;
            float hull = _dmg != null ? _dmg.Hull01 : 1f;
            bool fault = _malf != null && _malf.Active != ShipMalfunctions.Fault.None;

            float rpm = (0.15f + 0.75f * ship.Throttle + (ship.Boost ? 0.15f : 0f)) * engine;
            _temp = Mathf.MoveTowards(_temp, 0.3f + 0.45f * ship.Throttle + (ship.Boost ? 0.25f : 0f) + (fault ? 0.15f : 0f), dt * 0.05f);
            _fuel = Mathf.Max(0.05f, _fuel - ship.Throttle * dt * 0.0008f * (ship.Boost ? 3f : 1f));

            Set(1, ship.Speed / Mathf.Max(1f, ship.maxSpeed * 1.25f));
            Set(2, rpm + Mathf.PerlinNoise(t * 3f, 0.5f) * 0.05f);
            Set(3, _temp);
            Set(4, hull);
            Set(5, 0.55f + (Mathf.PerlinNoise(t * 0.3f, 4f) - 0.5f) * 0.3f - (fault ? 0.2f : 0f));
            Set(6, power * 0.8f + 0.1f);
            Set(7, _fuel);

            // залипшая стрелка: иногда одна перестаёт двигаться
            if (_stuck < 0 && Random.value < dt * 0.02f) { _stuck = Random.Range(1, 8); _stuckUntil = t + Random.Range(3f, 8f); }
            if (_stuck >= 0 && t > _stuckUntil) _stuck = -1;

            float k = 1f - Mathf.Exp(-response * dt);
            foreach (var kv in _g)
            {
                var g = kv.Value;
                if (kv.Key != _stuck) g.shown = Mathf.Lerp(g.shown, g.value, k);
                float jitter = (Mathf.PerlinNoise(t * 17f, kv.Key * 3.1f) - 0.5f) * (0.01f + 0.05f * shake);
                float v = power < 0.3f ? 0f : g.shown + jitter;   // без питания стрелки падают в ноль
                float ang = -sweep * 0.5f + sweep * Mathf.Clamp01(v);
                g.needle.localRotation = Quaternion.AngleAxis(ang, g.axisLocal) * g.rest;
            }
        }
    }
}
