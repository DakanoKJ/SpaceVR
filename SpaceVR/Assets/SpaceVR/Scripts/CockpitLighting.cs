using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Свет в кабине старого корабля: тёплый плафон над головой, лампы у боковых консолей, подсветка ног.
    /// Одна лампа неисправна и иногда мигает. При поломке или низкой прочности — красный вращающийся маяк.
    /// Сбой питания гасит и мигает всем светом (маяк — от аварийной батареи).
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class CockpitLighting : MonoBehaviour
    {
        public ShipFlightController ship;
        [Range(0f, 3f)] public float brightness = 1f;
        public Color warm = new Color(0.85f, 0.90f, 0.96f);   // холодный белый плафон
        public Color amber = new Color(0.32f, 0.72f, 0.92f);  // приборная циан-подсветка от МФД
        public Color boostGlow = new Color(1.0f, 0.62f, 0.18f);
        public Color alarm = new Color(1f, 0.08f, 0.04f);
        [Tooltip("Тени от плафона (дороже)")] public bool overheadShadows = true;

        private class Lamp { public Light l; public float baseI; public Color baseC; public bool faulty; public bool dynamicTint; }
        private readonly List<Lamp> _lamps = new List<Lamp>();
        private Light _beacon;
        private Transform _beaconPivot;
        private ShipMalfunctions _malf;
        private ShipDamage _dmg;
        private float _faultyUntil, _faultyNext, _beaconI, _boostBlend;

        private void Start()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) { enabled = false; return; }
            _malf = ship.GetComponent<ShipMalfunctions>();
            _dmg = ship.GetComponent<ShipDamage>();
            var eyeT = CockpitControlsAnimator.FindDeep(ship.transform, "PILOT_EyePoint");
            var E = eyeT != null ? eyeT.position : ship.transform.position + Vector3.up * 1.2f;
            var F = ship.ForwardWorld; var U = ship.UpWorld; var R = ship.RightWorld;

            // Мягкий космический отсвет туманности, чтобы металл и станция не проваливались в глухой чёрный
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.055f, 0.075f, 0.125f);
            DynamicGI.UpdateEnvironment();

            var dome = Add("Lamp Overhead", LightType.Spot, E + U * 0.42f + F * 0.12f, -U * 0.75f + F * 0.65f, warm, 0.70f, 3.2f, 110f, overheadShadows, false);
            Add("Lamp Console L", LightType.Point, E - R * 0.5f - U * 0.56f + F * 0.38f, Vector3.zero, amber, 0.24f, 0.95f, 0, false, true);
            var right = Add("Lamp Console R", LightType.Point, E + R * 0.5f - U * 0.56f + F * 0.38f, Vector3.zero, amber, 0.24f, 0.95f, 0, false, true);
            Add("Lamp Footwell", LightType.Point, E - U * 0.95f + F * 0.75f, Vector3.zero, amber, 0.24f, 1.1f, 0, false, true);
            Add("Lamp Dash", LightType.Point, E - U * 0.18f + F * 0.48f, Vector3.zero, amber, 0.22f, 0.95f, 0, false, true);
            right.faulty = true;   // эта лампа барахлит

            _beaconPivot = new GameObject("Beacon Pivot").transform;
            _beaconPivot.SetParent(ship.transform, false);
            _beaconPivot.position = E + U * 0.38f - F * 0.25f;
            _beaconPivot.rotation = Quaternion.LookRotation(F, U);
            var bgo = new GameObject("Lamp Alarm Beacon");
            bgo.transform.SetParent(_beaconPivot, false);
            bgo.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            _beacon = bgo.AddComponent<Light>();
            _beacon.type = LightType.Spot;
            _beacon.color = alarm;
            _beacon.range = 3.5f;
            _beacon.spotAngle = 70f;
            _beacon.intensity = 0f;
            _beacon.shadows = LightShadows.None;
            _ = dome;
        }

        private Lamp Add(string name, LightType type, Vector3 pos, Vector3 dir, Color c, float intensity, float range, float angle, bool shadows, bool dynamicTint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(ship.transform, false);
            go.transform.position = pos;
            if (dir.sqrMagnitude > 0f) go.transform.rotation = Quaternion.LookRotation(dir.normalized, ship.ForwardWorld);
            var l = go.AddComponent<Light>();
            l.type = type; l.color = c; l.range = range; l.intensity = intensity * brightness;
            if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.4f; }
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows) { l.shadowStrength = 0.75f; l.shadowNearPlane = 0.05f; }
            l.renderMode = (!dynamicTint || shadows) ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
            var lamp = new Lamp { l = l, baseI = intensity, baseC = c, dynamicTint = dynamicTint };
            _lamps.Add(lamp);
            return lamp;
        }

        private void Update()
        {
            float t = Time.time;
            float power = _malf != null ? _malf.Power : 1f;
            bool dead = _dmg != null && _dmg.Destroyed;
            bool fault = _malf != null && (_malf.Active != ShipMalfunctions.Fault.None || _malf.Rebooting);
            bool low = _dmg != null && _dmg.Hull01 < 0.3f;

            _boostBlend = Mathf.MoveTowards(_boostBlend, ship.Boost ? 1f : 0f, Time.deltaTime * 4f);

            // неисправная лампа: иногда пара секунд мерцания
            if (t >= _faultyNext) { _faultyUntil = t + Random.Range(0.6f, 2.5f); _faultyNext = t + Random.Range(6f, 18f); }
            bool flick = t < _faultyUntil;

            foreach (var lamp in _lamps)
            {
                float k = power;
                if (lamp.faulty && flick) k *= Random.value < 0.35f ? 0.05f : Random.Range(0.6f, 1f);
                if (dead) k *= 0.1f;
                // при тревоге основной свет приглушён, чтобы маяк был заметен
                if (fault || low || dead) k *= 0.55f;
                if (lamp.dynamicTint)
                {
                    k *= Mathf.Lerp(1f, 1.35f, _boostBlend);
                    lamp.l.color = Color.Lerp(lamp.baseC, boostGlow, _boostBlend * 0.75f);
                }
                lamp.l.intensity = lamp.baseI * brightness * k;
            }

            float target = fault || low || dead ? 2.6f : 0f;
            _beaconI = Mathf.MoveTowards(_beaconI, target, Time.deltaTime * 6f);
            if (_beacon != null)
            {
                _beacon.intensity = _beaconI * brightness;
                _beaconPivot.Rotate(ship.UpWorld, 300f * Time.deltaTime, Space.World);
            }
        }
    }
}
