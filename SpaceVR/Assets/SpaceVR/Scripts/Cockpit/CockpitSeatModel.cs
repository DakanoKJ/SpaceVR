using System.IO.MemoryMappedFiles;
using _4DOF;
using TMPro;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Голограмма кресла на лобовом стекле: читает телеметрию X-DOF из общей памяти
    /// и повторяет наклоны платформы. Работает без физического кресла.
    /// </summary>
    public sealed class CockpitSeatModel : MonoBehaviour
    {
        [Tooltip("Показывать 3D-голограмму кресла в кабине (отладочный режим)")]
        public bool showHologram = false;

        private const int ChannelCount = 6;
        private Transform _seatPivot;
        private TextMeshPro _label;
        private Material _labelOverlayMat;
        private MemoryMappedFile _memory;
        private MemoryMappedViewAccessor _accessor;
        private float _nextConnectAttempt;
        private float _nextRead;
        private float _nextLabel;
        private float _pitch;
        private float _roll;

        public float MemoryPitch => _pitch;
        public float MemoryRoll => _roll;
        public bool IsReading => _accessor != null;

        private void Start()
        {
            var existing = transform.Find("PilotSeat_Holo");
            if (!showHologram)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                Connect();
                return;
            }
            if (existing != null) return;
            BuildHologram();
            Connect();
        }

        private void BuildHologram()
        {
            var ship = GetComponent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();

            var root = new GameObject("PilotSeat_Holo").transform;
            root.SetParent(transform, false);

            Vector3 anchor = transform.position;
            Quaternion rotation = transform.rotation;
            if (ship != null)
            {
                Vector3 eye = ship.eyePoint != null ? ship.eyePoint.position : transform.position + Vector3.up * 1.2f;
                // Справа и ниже линии взгляда, чтобы не перекрывать курс и цель.
                anchor = eye + ship.ForwardWorld * 1.15f + ship.RightWorld * 0.46f + ship.UpWorld * 0.02f;
                rotation = Quaternion.LookRotation(ship.ForwardWorld, ship.UpWorld) * Quaternion.Euler(0f, -25f, 0f);
            }
            root.position = anchor;
            root.rotation = rotation;
            root.localScale = Vector3.one * 0.0012f;

            _seatPivot = new GameObject("SeatMotionPivot").transform;
            _seatPivot.SetParent(root, false);

            var holo = MakeHoloMaterial(new Color(0.22f, 0.92f, 1.0f, 0.30f));
            var frame = MakeHoloMaterial(new Color(0.20f, 0.95f, 0.56f, 0.42f));

            Cube(_seatPivot, "SeatBase", new Vector3(0f, 0.08f, 0f), new Vector3(0.72f, 0.14f, 0.76f), holo);
            Cube(_seatPivot, "SeatBack", new Vector3(0f, 0.58f, 0.30f), new Vector3(0.72f, 0.90f, 0.12f), holo,
                Quaternion.Euler(-10f, 0f, 0f));
            Cube(_seatPivot, "Headrest", new Vector3(0f, 1.08f, 0.36f), new Vector3(0.48f, 0.22f, 0.14f), frame,
                Quaternion.Euler(-10f, 0f, 0f));
            Cube(_seatPivot, "LeftSideBolster", new Vector3(-0.38f, 0.30f, -0.05f), new Vector3(0.08f, 0.45f, 0.55f), frame);
            Cube(_seatPivot, "RightSideBolster", new Vector3(0.38f, 0.30f, -0.05f), new Vector3(0.08f, 0.45f, 0.55f), frame);

            Cube(root, "HoloBaseRing", new Vector3(0f, -0.02f, 0f), new Vector3(1.0f, 0.03f, 1.0f), frame);

            var labelGo = new GameObject("HoloReadout", typeof(TextMeshPro));
            labelGo.transform.SetParent(root, false);
            labelGo.transform.localPosition = new Vector3(0f, -0.30f, 0f);
            labelGo.transform.localRotation = Quaternion.identity;
            labelGo.transform.localScale = Vector3.one * 0.35f;
            _label = labelGo.GetComponent<TextMeshPro>();
            _label.font = CockpitHUD.GetTMPFont();
            if (_label.font != null && _label.font.material != null)
            {
                _labelOverlayMat = new Material(_label.font.material) { name = "MAT_SeatHolo_TMP" };
                _labelOverlayMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                _labelOverlayMat.renderQueue = 3945;
                _label.fontSharedMaterial = _labelOverlayMat;
            }
            _label.fontSize = 12f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = new Color(0.22f, 0.92f, 1.0f, 0.9f);
            _label.enableWordWrapping = false;
            _label.text = "КРЕСЛО  0.0° / 0.0°";
            var mr = labelGo.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void Connect()
        {
            try
            {
                _memory = MemoryMappedFile.OpenExisting(MotionTelemetrySender.MapName);
                _accessor = _memory.CreateViewAccessor(0, sizeof(double) * ChannelCount);
            }
            catch
            {
                CloseReader();
            }
        }

        private void LateUpdate()
        {
            if (_accessor == null)
            {
                if (Time.unscaledTime >= _nextConnectAttempt)
                {
                    _nextConnectAttempt = Time.unscaledTime + 1f;
                    Connect();
                }
            }
            else if (Time.unscaledTime >= _nextRead)
            {
                _nextRead = Time.unscaledTime + 0.02f;
                try
                {
                    _pitch = Mathf.Clamp((float)_accessor.ReadDouble(0), -45f, 45f);
                    _roll = Mathf.Clamp((float)_accessor.ReadDouble(sizeof(double)), -45f, 45f);
                }
                catch
                {
                    CloseReader();
                }
            }

            if (_seatPivot != null)
            {
                var target = Quaternion.Euler(_pitch, 0f, _roll);
                _seatPivot.localRotation = Quaternion.Lerp(_seatPivot.localRotation, target,
                    1f - Mathf.Exp(-20f * Time.deltaTime));
            }

            if (_label != null && Time.unscaledTime >= _nextLabel)
            {
                _nextLabel = Time.unscaledTime + 0.1f;
                _label.text = IsReading
                    ? $"КРЕСЛО  {_pitch:+0.0;-0.0}° / {_roll:+0.0;-0.0}°"
                    : "КРЕСЛО  нет данных";
            }
        }

        private void CloseReader()
        {
            _accessor?.Dispose();
            _memory?.Dispose();
            _accessor = null;
            _memory = null;
        }

        private void OnDestroy()
        {
            CloseReader();
            if (_labelOverlayMat != null) Destroy(_labelOverlayMat);
        }

        private static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 scale,
            Material material, Quaternion rotation = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rotation == default ? Quaternion.identity : rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static Material MakeHoloMaterial(Color color)
        {
            // Particles/Unlit уже используется в проекте и гарантированно попадает в билд.
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f); // Additive
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3940;
            return material;
        }
    }
}
