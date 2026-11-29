using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpaceVR
{
    /// <summary>
    /// Коллимированный голографический маркер курса на лобовом стекле:
    /// - Перекрестие носа корабля (Boresight)
    /// - Вектор реальной траектории полёта (Prograde)
    /// - Маркер цели (станция или следующее кольцо) с дистанцией и угловым указателем при уходе за кадр
    /// Проецируется на дистанции ~18 м в направлении взгляда, чтобы в VR не двоилось в глазах.
    /// </summary>
    public class HolographicCourseHUD : MonoBehaviour
    {
        public ShipFlightController ship;
        public float projectionDistance = 18f;
        [Tooltip("Обновлений текстовых подписей в секунду")]
        public float textUpdateRate = 15f;
        public Color holoCyan = new Color(0.22f, 0.92f, 1.00f, 0.78f);
        public Color holoGreen = new Color(0.20f, 0.95f, 0.56f, 0.88f);
        public Color holoAmber = new Color(1.00f, 0.72f, 0.16f, 0.85f);

        private const float CanvasSize = 1200f;
        private const float HalfSpanTan = 0.45f; // ~24 deg полуугол окна
        private const float PixelsPerUnitTan = (CanvasSize * 0.5f) / HalfSpanTan;

        private Rigidbody _rb;
        private Transform _eye;
        private RectTransform _root;
        private CanvasGroup _cg;
        private Sprite _whiteSprite;
        private TMP_FontAsset _tmpFont;
        private float _nextTextUpdate;

        private RectTransform _horizonGroup;
        private RectTransform _progradeRt;
        private CanvasGroup _progradeCg;

        private RectTransform _targetBoxRt;
        private Image[] _targetCorners;
        private TextMeshProUGUI _targetLabel;

        private RectTransform _edgeArrowRt;
        private Image _edgeArrowImg;
        private TextMeshProUGUI _edgeLabel;

        private void Start()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship == null) { enabled = false; return; }

            _rb = ship.GetComponent<Rigidbody>();
            _eye = CockpitControlsAnimator.FindDeep(ship.transform, "PILOT_EyePoint");
            _tmpFont = CockpitHUD.GetTMPFont();

            BuildSprite();
            BuildCanvas();
        }

        private void BuildSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private void BuildCanvas()
        {
            var go = new GameObject("HUD_CanopyHolo", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _root = (RectTransform)go.transform;
            _root.SetParent(ship.transform, false);

            var eyeLocal = _eye != null ? ship.transform.InverseTransformPoint(_eye.position) : new Vector3(0f, 1.2f, 0f);
            var fwdLocal = ship.transform.InverseTransformDirection(ship.ForwardWorld);
            var upLocal = ship.transform.InverseTransformDirection(ship.UpWorld);

            _root.localPosition = eyeLocal + fwdLocal * projectionDistance;
            _root.localRotation = Quaternion.LookRotation(fwdLocal, upLocal);

            // Масштаб так, чтобы на расстоянии 18 м ширина 1200 px покрывала ~2*HalfSpanTan*18 м
            float worldSpan = projectionDistance * HalfSpanTan * 2f;
            float scale = worldSpan / CanvasSize;
            _root.localScale = Vector3.one * scale;
            _root.sizeDelta = new Vector2(CanvasSize, CanvasSize);

            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;

            _cg = go.GetComponent<CanvasGroup>();
            _cg.blocksRaycasts = false;
            _cg.interactable = false;

            // 1. Перекрестие носа (Boresight)
            var bore = CreateEmpty(_root, "Boresight", Vector2.zero, new Vector2(80f, 80f));
            AddBar(bore, new Vector2(-18f, 0f), new Vector2(14f, 2.5f), holoCyan);
            AddBar(bore, new Vector2(18f, 0f), new Vector2(14f, 2.5f), holoCyan);
            AddBar(bore, new Vector2(0f, 18f), new Vector2(2.5f, 14f), holoCyan);
            AddBar(bore, new Vector2(0f, -18f), new Vector2(2.5f, 14f), holoCyan);
            AddBar(bore, Vector2.zero, new Vector2(4f, 4f), holoCyan);

            // 2. Боковые риски горизонта
            _horizonGroup = CreateEmpty(_root, "Horizon", Vector2.zero, new Vector2(400f, 200f));
            var hCol = new Color(holoCyan.r, holoCyan.g, holoCyan.b, 0.35f);
            AddBar(_horizonGroup, new Vector2(-145f, 0f), new Vector2(56f, 2.5f), hCol);
            AddBar(_horizonGroup, new Vector2(145f, 0f), new Vector2(56f, 2.5f), hCol);
            AddBar(_horizonGroup, new Vector2(-118f, -10f), new Vector2(2.5f, 16f), hCol);
            AddBar(_horizonGroup, new Vector2(118f, -10f), new Vector2(2.5f, 16f), hCol);

            // 3. Вектор скорости (Prograde)
            _progradeRt = CreateEmpty(_root, "Prograde", Vector2.zero, new Vector2(64f, 64f));
            _progradeCg = _progradeRt.gameObject.AddComponent<CanvasGroup>();
            var pCol = new Color(0.85f, 0.97f, 1f, 0.72f);
            AddBar(_progradeRt, new Vector2(0f, 13f), new Vector2(26f, 2.5f), pCol);
            AddBar(_progradeRt, new Vector2(0f, -13f), new Vector2(26f, 2.5f), pCol);
            AddBar(_progradeRt, new Vector2(-13f, 0f), new Vector2(2.5f, 26f), pCol);
            AddBar(_progradeRt, new Vector2(13f, 0f), new Vector2(2.5f, 26f), pCol);
            AddBar(_progradeRt, new Vector2(-24f, 0f), new Vector2(16f, 2.5f), pCol);
            AddBar(_progradeRt, new Vector2(24f, 0f), new Vector2(16f, 2.5f), pCol);
            AddBar(_progradeRt, new Vector2(0f, 22f), new Vector2(2.5f, 14f), pCol);

            // 4. Рамка цели на курсе
            _targetBoxRt = CreateEmpty(_root, "TargetBracket", Vector2.zero, new Vector2(100f, 100f));
            _targetCorners = new Image[8];
            float r = 34f, len = 18f, th = 3.5f;
            _targetCorners[0] = AddBar(_targetBoxRt, new Vector2(-r + len * 0.5f, r), new Vector2(len, th), holoAmber);
            _targetCorners[1] = AddBar(_targetBoxRt, new Vector2(-r, r - len * 0.5f), new Vector2(th, len), holoAmber);
            _targetCorners[2] = AddBar(_targetBoxRt, new Vector2(r - len * 0.5f, r), new Vector2(len, th), holoAmber);
            _targetCorners[3] = AddBar(_targetBoxRt, new Vector2(r, r - len * 0.5f), new Vector2(th, len), holoAmber);
            _targetCorners[4] = AddBar(_targetBoxRt, new Vector2(-r + len * 0.5f, -r), new Vector2(len, th), holoAmber);
            _targetCorners[5] = AddBar(_targetBoxRt, new Vector2(-r, -r + len * 0.5f), new Vector2(th, len), holoAmber);
            _targetCorners[6] = AddBar(_targetBoxRt, new Vector2(r - len * 0.5f, -r), new Vector2(len, th), holoAmber);
            _targetCorners[7] = AddBar(_targetBoxRt, new Vector2(r, -r + len * 0.5f), new Vector2(th, len), holoAmber);

            _targetLabel = AddLabel(_targetBoxRt, new Vector2(0f, -58f), new Vector2(280f, 34f), 22, holoAmber, TextAnchor.UpperCenter);

            // 5. Краевой указатель при уходе цели за пределы окна
            _edgeArrowRt = CreateEmpty(_root, "EdgeArrow", Vector2.zero, new Vector2(60f, 60f));
            var arrowPivot = CreateEmpty(_edgeArrowRt, "ArrowShape", Vector2.zero, new Vector2(36f, 36f));
            _edgeArrowImg = AddBar(arrowPivot, Vector2.zero, new Vector2(22f, 22f), holoAmber);
            _edgeArrowImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _edgeLabel = AddLabel(_edgeArrowRt, new Vector2(0f, -34f), new Vector2(220f, 30f), 20, holoAmber, TextAnchor.UpperCenter);
        }

        private void LateUpdate()
        {
            if (ship == null || _root == null) return;

            var m = ShipMalfunctions.Instance;
            float power = m != null ? m.Power : 1f;
            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            bool docked = rdm != null && rdm.State == ReactorDeliveryMission.MissionState.Docked;
            _cg.alpha = docked ? 0f : (power > 0.35f ? Mathf.Clamp01(0.4f + power * 0.6f) : 0.05f);
            if (_cg.alpha <= 0.01f) return;

            bool updateText = Time.unscaledTime >= _nextTextUpdate;
            if (updateText)
                _nextTextUpdate = Time.unscaledTime + 1f / Mathf.Max(1f, textUpdateRate);

            // Горизонт
            if (_horizonGroup != null)
            {
                float bank = Vector3.SignedAngle(ship.UpWorld, Vector3.up, ship.ForwardWorld);
                _horizonGroup.localRotation = Quaternion.Euler(0f, 0f, -bank);
            }

            // Вектор скорости (Prograde)
            if (_progradeRt != null && _rb != null)
            {
                Vector3 vel = _rb.linearVelocity;
                float spd = vel.magnitude;
                _progradeCg.alpha = Mathf.InverseLerp(2f, 12f, spd);
                if (spd > 2f)
                {
                    Vector3 dir = vel / spd;
                    float vx = Vector3.Dot(dir, ship.RightWorld);
                    float vy = Vector3.Dot(dir, ship.UpWorld);
                    float vz = Vector3.Dot(dir, ship.ForwardWorld);
                    if (vz > 0.1f)
                    {
                        Vector2 pos = new Vector2(vx / vz, vy / vz) * PixelsPerUnitTan;
                        pos = Vector2.ClampMagnitude(pos, CanvasSize * 0.44f);
                        _progradeRt.anchoredPosition = pos;
                    }
                    else
                    {
                        _progradeCg.alpha = 0f;
                    }
                }
            }

            // Цель: Станция или Кольцо
            Transform target = null;
            string prefix = null;
            if (rdm != null && rdm.HangarEntrance != null)
            {
                target = rdm.HangarEntrance;
                if (updateText) prefix = "СТАНЦИЯ";
            }
            else if (RingCourse.Instance != null && RingCourse.Instance.NextRing != null)
            {
                target = RingCourse.Instance.NextRing;
                if (updateText) prefix = $"КОЛЬЦО {RingCourse.Instance.Passed + 1}";
            }

            if (target == null)
            {
                _targetBoxRt.gameObject.SetActive(false);
                _edgeArrowRt.gameObject.SetActive(false);
                return;
            }

            Vector3 eyePos = _eye != null ? _eye.position : ship.transform.position;
            Vector3 d = target.position - eyePos;
            float dist = d.magnitude;
            float tx = Vector3.Dot(d, ship.RightWorld);
            float ty = Vector3.Dot(d, ship.UpWorld);
            float tz = Vector3.Dot(d, ship.ForwardWorld);

            bool inFront = tz > 0.5f;
            float ux = inFront ? tx / tz : 0f;
            float uy = inFront ? ty / tz : 0f;
            bool insideHud = inFront && Mathf.Abs(ux) < HalfSpanTan * 0.92f && Mathf.Abs(uy) < HalfSpanTan * 0.92f;

            if (insideHud)
            {
                _targetBoxRt.gameObject.SetActive(true);
                _edgeArrowRt.gameObject.SetActive(false);

                _targetBoxRt.anchoredPosition = new Vector2(ux, uy) * PixelsPerUnitTan;
                bool aligned = Mathf.Abs(ux) < 0.08f && Mathf.Abs(uy) < 0.08f;
                Color c = aligned ? holoGreen : holoAmber;

                for (int i = 0; i < _targetCorners.Length; i++) _targetCorners[i].color = c;
                _targetLabel.color = c;
                if (updateText) _targetLabel.text = $"{prefix} · {dist:0} м";
            }
            else
            {
                _targetBoxRt.gameObject.SetActive(false);
                _edgeArrowRt.gameObject.SetActive(true);

                Vector2 dir2D = new Vector2(tx, ty);
                if (dir2D.sqrMagnitude < 1e-4f) dir2D = Vector2.up;
                dir2D.Normalize();

                float edgeRadius = CanvasSize * 0.36f;
                _edgeArrowRt.anchoredPosition = dir2D * edgeRadius;
                float angle = Mathf.Atan2(dir2D.y, dir2D.x) * Mathf.Rad2Deg;
                _edgeArrowImg.rectTransform.parent.localRotation = Quaternion.Euler(0f, 0f, angle);
                if (updateText) _edgeLabel.text = $"{prefix}\n{dist:0} м";
            }
        }

        private RectTransform CreateEmpty(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private Image AddBar(RectTransform parent, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI AddLabel(RectTransform parent, Vector2 pos, Vector2 size, int fontSize, Color col, TextAnchor align)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<TextMeshProUGUI>();
            if (_tmpFont != null) t.font = _tmpFont;
            t.fontSize = fontSize;
            t.fontStyle = FontStyles.Bold;
            t.color = col;
            t.alignment = align == TextAnchor.UpperCenter ? TextAlignmentOptions.Top : TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
