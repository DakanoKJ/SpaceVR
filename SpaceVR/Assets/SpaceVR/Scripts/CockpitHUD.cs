using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpaceVR
{
    /// <summary>
    /// Показания на экранах кабины (SCR_Main, SCR_Left, SCR_Right, SCR_Console).
    /// Футуристичный MFD-интерфейс в мировом пространстве (VR Single Pass Instanced).
    /// </summary>
    public class CockpitHUD : MonoBehaviour
    {
        public ShipFlightController ship;
        public Text main, left, right, console;
        [Tooltip("Обновлений в секунду")] public float rate = 15f;
        public Color color = new Color(0.22f, 0.91f, 1.00f);     // неоново-голубой (Cyan)
        public Color warn = new Color(1.00f, 0.70f, 0.14f);      // янтарный (Amber)
        public Color danger = new Color(1.00f, 0.23f, 0.30f);    // критический красный

        private static readonly Color BgGlass = new Color(0.015f, 0.038f, 0.068f, 0.88f);
        private static readonly Color BgPanel = new Color(0.03f, 0.08f, 0.14f, 0.78f);
        private static readonly Color TrackDark = new Color(0.06f, 0.13f, 0.21f, 0.90f);
        private static readonly Color TextLight = new Color(0.92f, 0.97f, 1.00f, 1f);
        private static readonly Color TextDim = new Color(0.48f, 0.68f, 0.82f, 1f);
        private static readonly Color GoodGreen = new Color(0.18f, 0.91f, 0.54f, 1f);

        private ShipDamage _dmg;
        private float _next;
        private static TMP_FontAsset _cachedTmpFont;
        private TMP_FontAsset _tmpFont;
        private Sprite _whiteSprite;

        private const float PxPerM = 5000f;   // 1 px = 0,2 мм — текст чёткий в шлеме

        // --- Элементы улучшенных MFD ---
        private CanvasGroup _cgMain, _cgLeft, _cgRight, _cgConsole;

        // SCR_Main
        private TextMeshProUGUI _mainHeaderStatus, _mainSpeedVal, _mainNavText, _mainFaultBanner;
        private TextMeshProUGUI _mainThrustPct, _mainReactorPct;
        private Image _mainStatusBadge, _mainThrustFill, _mainReactorFill, _mainHorizonLine, _mainNavDotImg;
        private RectTransform _mainHorizonRt, _mainNavDotRt;

        // SCR_Left
        private TextMeshProUGUI _leftHullVal, _leftTempVal, _leftCoolantVal, _leftAssistVal, _leftHitBanner;
        private Image _leftHullFill, _leftTempFill, _leftAssistFill;

        // SCR_Right
        private TextMeshProUGUI _rightDeviceVal, _rightAxesVal, _rightSeatVal, _rightSeatStatus;
        private Image _rightDeviceBadge, _rightStickDot;
        private RectTransform _rightStickDotRt;
        private float _rightPadRadius;

        // SCR_Console
        private TextMeshProUGUI _consoleHeader, _consoleMissionVal, _consoleTimerVal, _consoleSubVal;
        private Image _consoleCoolantFill;

        public static TMP_FontAsset GetTMPFont()
        {
            if (_cachedTmpFont != null) return _cachedTmpFont;
            Font osFont = Resources.Load<Font>("SpaceVR/Fonts/LiberationSans");
            if (osFont == null)
            {
                try
                {
                    osFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans", "DejaVu Sans" }, 64);
                }
                catch { }
            }
            if (osFont == null) osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (osFont != null) _cachedTmpFont = TMP_FontAsset.CreateFontAsset(osFont);
            return _cachedTmpFont;
        }

        private void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship == null) { enabled = false; return; }
            if (main == null && left == null && right == null && console == null) Build(ship.transform);
            _dmg = ship.GetComponent<ShipDamage>();
        }

        private void Start()
        {
            _tmpFont = GetTMPFont();
            EnsureSprite();

            if (main != null) BuildMainMFD(main);
            if (left != null) BuildLeftMFD(left);
            if (right != null) BuildRightMFD(right);
            if (console != null) BuildConsoleMFD(console);

            if (ship.GetComponent<HolographicCourseHUD>() == null)
                ship.gameObject.AddComponent<HolographicCourseHUD>();

            if (ship.GetComponent<CockpitEffects>() == null)
                ship.gameObject.AddComponent<CockpitEffects>();

            if (FindAnyObjectByType<DistantPlanet>() == null)
            {
                var pGo = new GameObject("DistantPlanet");
                pGo.AddComponent<DistantPlanet>();
            }
        }

        private void EnsureSprite()
        {
            if (_whiteSprite != null) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        // ---------- создание базовых канвасов (для сборщика сцены) ----------

        public void Build(Transform shipRoot)
        {
            var eye = CockpitControlsAnimator.FindDeep(shipRoot, "PILOT_EyePoint");
            var eyePos = eye != null ? eye.position : shipRoot.position + Vector3.up * 1.2f;
            var up = Application.isPlaying && ship != null ? ship.UpWorld : Vector3.up;
            main = MakeScreen(shipRoot, "SCR_Main", eyePos, up, TextAnchor.MiddleCenter);
            left = MakeScreen(shipRoot, "SCR_Left", eyePos, up, TextAnchor.MiddleLeft);
            right = MakeScreen(shipRoot, "SCR_Right", eyePos, up, TextAnchor.MiddleLeft);
            var wheel = CockpitControlsAnimator.FindDeep(shipRoot, "CTRL_Wheel");
            var fwd = Application.isPlaying && ship != null ? ship.ForwardWorld
                    : wheel != null ? Vector3.ProjectOnPlane(wheel.position - eyePos, Vector3.up).normalized : Vector3.forward;
            console = MakeScreen(shipRoot, "SCR_Console", eyePos, fwd, TextAnchor.MiddleLeft);
        }

        private Text MakeScreen(Transform root, string name, Vector3 eye, Vector3 up, TextAnchor anchor)
        {
            var scr = CockpitControlsAnimator.FindDeep(root, name);
            var r = scr != null ? scr.GetComponent<Renderer>() : null;
            if (r == null) { Debug.LogWarning("[HUD] нет экрана " + name); return null; }
            var old = CockpitControlsAnimator.FindDeep(root, "HUD_" + name);
            if (old != null) { if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject); }

            FitScreen(r, eye, up, out var center, out var rot, out var size);
            var go = new GameObject("HUD_" + name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetPositionAndRotation(center + rot * Vector3.back * 0.002f, rot);
            rt.localScale = Vector3.one / PxPerM;
            rt.SetParent(root, true);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            rt.sizeDelta = size * PxPerM * 0.9f;

            var tgo = new GameObject("Text", typeof(RectTransform));
            var trt = (RectTransform)tgo.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tgo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.alignment = anchor;
            t.color = color;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = Mathf.RoundToInt(size.y * PxPerM * 0.3f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = name;
            return t;
        }

        public static void FitScreen(Renderer r, Vector3 eye, Vector3 up, out Vector3 center, out Quaternion rot, out Vector2 size)
        {
            var b = r.bounds;
            Vector3 n = (eye - b.center).normalized;
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            var front = new List<Vector3>();
            if (mesh != null && (mesh.isReadable || !Application.isPlaying))
            {
                var v = mesh.vertices; var tri = mesh.triangles;
                var tr = r.transform;
                Vector3 acc = Vector3.zero;
                var faces = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 nn)>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    var a = tr.TransformPoint(v[tri[i]]); var bb = tr.TransformPoint(v[tri[i + 1]]); var c = tr.TransformPoint(v[tri[i + 2]]);
                    var cr = Vector3.Cross(bb - a, c - a);
                    if (cr.sqrMagnitude < 1e-12f) continue;
                    var fc = (a + bb + c) / 3f;
                    if (Vector3.Dot(cr, eye - fc) <= 0f) continue;
                    faces.Add((a, bb, c, cr));
                    acc += cr;
                }
                if (acc.sqrMagnitude > 1e-12f)
                {
                    var main = acc.normalized;
                    foreach (var f in faces)
                        if (Vector3.Dot(f.nn.normalized, main) > 0.95f) { front.Add(f.a); front.Add(f.b); front.Add(f.c); }
                    n = main;
                }
            }
            var fwd = -n;
            var u = Mathf.Abs(Vector3.Dot(up.normalized, n)) < 0.6f ? Vector3.ProjectOnPlane(up, fwd) : Vector3.ProjectOnPlane(b.center - eye, fwd);
            if (u.sqrMagnitude < 1e-4f) u = Vector3.ProjectOnPlane(Vector3.forward, fwd);
            rot = Quaternion.LookRotation(fwd, u.normalized);
            if (front.Count == 0)
            {
                center = b.center + n * Vector3.Dot(b.extents, new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)));
                size = new Vector2(0.2f, 0.12f);
                return;
            }
            var inv = Quaternion.Inverse(rot);
            Vector3 mn = Vector3.one * float.MaxValue, mx = Vector3.one * float.MinValue;
            foreach (var p in front) { var l = inv * p; mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l); }
            var lc = (mn + mx) * 0.5f; lc.z = mn.z;
            center = rot * lc;
            size = new Vector2(mx.x - mn.x, mx.y - mn.y);
        }

        // ---------- построение MFD панелей ----------

        private RectTransform PrepareCanvas(Text legacyText, out CanvasGroup cg)
        {
            legacyText.enabled = false;
            var canvasRt = (RectTransform)legacyText.canvas.transform;

            cg = canvasRt.GetComponent<CanvasGroup>();
            if (cg == null) cg = canvasRt.gameObject.AddComponent<CanvasGroup>();

            var old = canvasRt.Find("MFD_Root");
            if (old != null) Destroy(old.gameObject);

            var rootGo = new GameObject("MFD_Root", typeof(RectTransform));
            var root = (RectTransform)rootGo.transform;
            root.SetParent(canvasRt, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            // Стеклянная подложка + рамка
            var bg = AddImg(root, "BG", BgGlass);
            Stretch(bg.rectTransform, 0, 0, 0, 0);

            AddBorder(root, color, 4f);
            AddCorners(root, color, 26f, 6f);
            return root;
        }

        private void BuildMainMFD(Text legacy)
        {
            var root = PrepareCanvas(legacy, out _cgMain);
            float w = root.rect.width > 10f ? root.rect.width : 1530f;
            float h = root.rect.height > 10f ? root.rect.height : 900f;

            // Шапка
            var header = AddPanel(root, "Header", new Vector2(0.02f, 0.85f), new Vector2(0.98f, 0.96f), BgPanel);
            AddText(header, "Title", "ORION-7 // FLIGHT TELEMETRY", Mathf.RoundToInt(h * 0.042f), TextDim, TextAnchor.MiddleLeft,
                new Vector2(0.02f, 0f), new Vector2(0.65f, 1f), FontStyle.Bold);

            _mainStatusBadge = AddPanel(header, "StatusBadge", new Vector2(0.72f, 0.16f), new Vector2(0.985f, 0.84f), new Color(color.r, color.g, color.b, 0.22f)).GetComponent<Image>();
            _mainHeaderStatus = AddText(_mainStatusBadge.rectTransform, "StatusTxt", "NOMINAL", Mathf.RoundToInt(h * 0.038f), color, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, FontStyle.Bold);

            // Баннер неисправностей (поверх или под шапкой)
            _mainFaultBanner = AddText(root, "FaultBanner", "", Mathf.RoundToInt(h * 0.045f), danger, TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.84f), FontStyle.Bold);

            // Левый блок: Скорость + Навигация
            var speedPanel = AddPanel(root, "SpeedPanel", new Vector2(0.02f, 0.28f), new Vector2(0.56f, 0.76f), BgPanel);
            AddBorder(speedPanel, new Color(color.r, color.g, color.b, 0.35f), 2f);
            AddText(speedPanel, "SpdLbl", "СКОРОСТЬ", Mathf.RoundToInt(h * 0.036f), TextDim, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.76f), new Vector2(0.50f, 0.95f), FontStyle.Bold);
            _mainSpeedVal = AddText(speedPanel, "SpdVal", "000", Mathf.RoundToInt(h * 0.22f), TextLight, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.28f), new Vector2(0.72f, 0.86f), FontStyle.Bold);
            AddText(speedPanel, "SpdUnit", "М/С", Mathf.RoundToInt(h * 0.055f), color, TextAnchor.LowerLeft,
                new Vector2(0.70f, 0.34f), new Vector2(0.96f, 0.56f), FontStyle.Bold);

            _mainNavText = AddText(speedPanel, "NavText", "СТАНЦИЯ ● 0 м", Mathf.RoundToInt(h * 0.048f), color, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.26f), FontStyle.Bold);

            // Правый блок: Авиагоризонт / Прицел курса
            var attPanel = AddPanel(root, "AttPanel", new Vector2(0.58f, 0.28f), new Vector2(0.98f, 0.76f), BgPanel);
            AddBorder(attPanel, new Color(color.r, color.g, color.b, 0.35f), 2f);
            attPanel.gameObject.AddComponent<RectMask2D>();
            AddText(attPanel, "AttLbl", "АВИАГОРИЗОНТ", Mathf.RoundToInt(h * 0.032f), TextDim, TextAnchor.UpperCenter,
                new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.96f), FontStyle.Bold);

            // Линия горизонта
            _mainHorizonLine = AddImg(attPanel, "Horizon", new Color(color.r, color.g, color.b, 0.75f));
            _mainHorizonRt = _mainHorizonLine.rectTransform;
            _mainHorizonRt.anchorMin = _mainHorizonRt.anchorMax = new Vector2(0.5f, 0.48f);
            _mainHorizonRt.sizeDelta = new Vector2(w * 0.34f, 4f);

            // Центральное перекрестие
            var chH = AddImg(attPanel, "ChH", new Color(1f, 1f, 1f, 0.35f));
            chH.rectTransform.anchorMin = chH.rectTransform.anchorMax = new Vector2(0.5f, 0.48f);
            chH.rectTransform.sizeDelta = new Vector2(36f, 2f);
            var chV = AddImg(attPanel, "ChV", new Color(1f, 1f, 1f, 0.35f));
            chV.rectTransform.anchorMin = chV.rectTransform.anchorMax = new Vector2(0.5f, 0.48f);
            chV.rectTransform.sizeDelta = new Vector2(2f, 36f);

            // Маркер цели на авиагоризонте
            var navDot = AddImg(attPanel, "TargetDot", warn);
            _mainNavDotImg = navDot;
            _mainNavDotRt = navDot.rectTransform;
            _mainNavDotRt.anchorMin = _mainNavDotRt.anchorMax = new Vector2(0.5f, 0.48f);
            _mainNavDotRt.sizeDelta = new Vector2(18f, 18f);

            // Нижний блок: 2 шкалы (Тяга и Стабильность реактора)
            BuildBar(root, "ThrustBar", "ТЯГА", new Vector2(0.02f, 0.145f), new Vector2(0.98f, 0.255f),
                Mathf.RoundToInt(h * 0.042f), color, out _mainThrustFill, out _mainThrustPct);
            BuildBar(root, "ReactorBar", "РЕАКТОР", new Vector2(0.02f, 0.03f), new Vector2(0.98f, 0.135f),
                Mathf.RoundToInt(h * 0.042f), GoodGreen, out _mainReactorFill, out _mainReactorPct);
        }

        private void BuildLeftMFD(Text legacy)
        {
            var root = PrepareCanvas(legacy, out _cgLeft);
            float h = root.rect.height > 10f ? root.rect.height : 797f;

            var header = AddPanel(root, "Header", new Vector2(0.03f, 0.85f), new Vector2(0.97f, 0.96f), BgPanel);
            AddText(header, "Title", "SYS // INTEGRITY", Mathf.RoundToInt(h * 0.046f), color, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 1f), FontStyle.Bold);

            _leftHitBanner = AddText(header, "HitBanner", "", Mathf.RoundToInt(h * 0.042f), danger, TextAnchor.MiddleRight,
                new Vector2(0.45f, 0f), new Vector2(0.96f, 1f), FontStyle.Bold);

            BuildBar(root, "HullBar", "КОРПУС", new Vector2(0.03f, 0.62f), new Vector2(0.97f, 0.81f),
                Mathf.RoundToInt(h * 0.052f), GoodGreen, out _leftHullFill, out _leftHullVal);

            BuildBar(root, "TempBar", "ЯДРО", new Vector2(0.03f, 0.39f), new Vector2(0.97f, 0.58f),
                Mathf.RoundToInt(h * 0.052f), warn, out _leftTempFill, out _leftTempVal);

            BuildBar(root, "AssistBar", "СТАБ.", new Vector2(0.03f, 0.16f), new Vector2(0.97f, 0.35f),
                Mathf.RoundToInt(h * 0.052f), color, out _leftAssistFill, out _leftAssistVal);

            var footer = AddPanel(root, "CoolantPanel", new Vector2(0.03f, 0.035f), new Vector2(0.97f, 0.135f), BgPanel);
            _leftCoolantVal = AddText(footer, "CoolantTxt", "ОХЛАДИТЕЛЬ: ГОТОВ", Mathf.RoundToInt(h * 0.042f), GoodGreen, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, FontStyle.Bold);
        }

        private void BuildRightMFD(Text legacy)
        {
            var root = PrepareCanvas(legacy, out _cgRight);
            float w = root.rect.width > 10f ? root.rect.width : 1045f;
            float h = root.rect.height > 10f ? root.rect.height : 797f;

            var header = AddPanel(root, "Header", new Vector2(0.03f, 0.85f), new Vector2(0.97f, 0.96f), BgPanel);
            AddText(header, "Title", "CTRL // TELEMETRY", Mathf.RoundToInt(h * 0.046f), color, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0f), new Vector2(0.60f, 1f), FontStyle.Bold);

            _rightDeviceBadge = AddPanel(header, "DevBadge", new Vector2(0.56f, 0.14f), new Vector2(0.97f, 0.86f), new Color(color.r, color.g, color.b, 0.20f)).GetComponent<Image>();
            _rightDeviceVal = AddText(_rightDeviceBadge.rectTransform, "DevTxt", "KEYBOARD", Mathf.RoundToInt(h * 0.038f), color, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, FontStyle.Bold);

            // Левая часть: данные осей + кресло
            var infoPanel = AddPanel(root, "InfoPanel", new Vector2(0.03f, 0.04f), new Vector2(0.54f, 0.81f), BgPanel);
            AddBorder(infoPanel, new Color(color.r, color.g, color.b, 0.30f), 2f);

            AddText(infoPanel, "AxesLbl", "УПРАВЛЕНИЕ", Mathf.RoundToInt(h * 0.042f), TextDim, TextAnchor.UpperLeft,
                new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.96f), FontStyle.Bold);
            _rightAxesVal = AddText(infoPanel, "AxesVal", "ТАНГ  0.0\nКРЕН  0.0\nРЫСК  0.0", Mathf.RoundToInt(h * 0.048f), TextLight, TextAnchor.UpperLeft,
                new Vector2(0.06f, 0.48f), new Vector2(0.94f, 0.82f), FontStyle.Bold);

            AddText(infoPanel, "SeatLbl", "4DOF ПЛАТФОРМА", Mathf.RoundToInt(h * 0.038f), TextDim, TextAnchor.UpperLeft,
                new Vector2(0.06f, 0.32f), new Vector2(0.94f, 0.44f), FontStyle.Bold);
            _rightSeatVal = AddText(infoPanel, "SeatVal", "Т: 0°  К: 0°", Mathf.RoundToInt(h * 0.044f), TextLight, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.31f), FontStyle.Bold);
            _rightSeatStatus = AddText(infoPanel, "SeatStatus", "OFFLINE", Mathf.RoundToInt(h * 0.040f), GoodGreen, TextAnchor.LowerLeft,
                new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.14f), FontStyle.Bold);

            // Правая часть: живой 2D индикатор положения штурвала / руля
            var padPanel = AddPanel(root, "StickPad", new Vector2(0.57f, 0.04f), new Vector2(0.97f, 0.81f), BgPanel);
            AddBorder(padPanel, new Color(color.r, color.g, color.b, 0.45f), 2f);
            AddText(padPanel, "PadLbl", "ВЕКТОР ТЯГИ / СТИК", Mathf.RoundToInt(h * 0.032f), TextDim, TextAnchor.UpperCenter,
                new Vector2(0.04f, 0.86f), new Vector2(0.96f, 0.96f), FontStyle.Bold);

            var padArea = AddPanel(padPanel, "PadArea", new Vector2(0.08f, 0.10f), new Vector2(0.92f, 0.82f), new Color(0.01f, 0.025f, 0.045f, 0.9f));
            AddBorder(padArea, new Color(color.r, color.g, color.b, 0.25f), 2f);

            var axisH = AddImg(padArea, "AxisH", new Color(color.r, color.g, color.b, 0.25f));
            axisH.rectTransform.anchorMin = new Vector2(0.05f, 0.5f); axisH.rectTransform.anchorMax = new Vector2(0.95f, 0.5f);
            axisH.rectTransform.sizeDelta = new Vector2(0f, 2f);

            var axisV = AddImg(padArea, "AxisV", new Color(color.r, color.g, color.b, 0.25f));
            axisV.rectTransform.anchorMin = new Vector2(0.5f, 0.05f); axisV.rectTransform.anchorMax = new Vector2(0.5f, 0.95f);
            axisV.rectTransform.sizeDelta = new Vector2(2f, 0f);

            _rightStickDot = AddImg(padArea, "StickDot", color);
            _rightStickDotRt = _rightStickDot.rectTransform;
            _rightStickDotRt.anchorMin = _rightStickDotRt.anchorMax = new Vector2(0.5f, 0.5f);
            _rightStickDotRt.sizeDelta = new Vector2(24f, 24f);
            _rightPadRadius = Mathf.Min(w * 0.30f, h * 0.24f);
        }

        private void BuildConsoleMFD(Text legacy)
        {
            var root = PrepareCanvas(legacy, out _cgConsole);
            float h = root.rect.height > 10f ? root.rect.height : 585f;

            var header = AddPanel(root, "Header", new Vector2(0.04f, 0.85f), new Vector2(0.96f, 0.96f), BgPanel);
            _consoleHeader = AddText(header, "Title", "MISSION // LOG", Mathf.RoundToInt(h * 0.046f), color, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, FontStyle.Bold);

            var missionBox = AddPanel(root, "MissionBox", new Vector2(0.04f, 0.55f), new Vector2(0.96f, 0.82f), BgPanel);
            AddBorder(missionBox, new Color(color.r, color.g, color.b, 0.30f), 2f);
            _consoleMissionVal = AddText(missionBox, "MissionTxt", "ДОСТАВКА", Mathf.RoundToInt(h * 0.052f), TextLight, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), FontStyle.Bold);

            var timerBox = AddPanel(root, "TimerBox", new Vector2(0.04f, 0.31f), new Vector2(0.96f, 0.52f), BgPanel);
            AddText(timerBox, "TimerLbl", "ВРЕМЯ ПОЛЁТА", Mathf.RoundToInt(h * 0.036f), TextDim, TextAnchor.UpperCenter,
                new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.94f), FontStyle.Bold);
            _consoleTimerVal = AddText(timerBox, "TimerVal", "0:00.0", Mathf.RoundToInt(h * 0.088f), color, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.64f), FontStyle.Bold);

            BuildBar(root, "CoolantBar", "ОХЛАДИТЕЛЬ", new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.28f),
                Mathf.RoundToInt(h * 0.042f), GoodGreen, out _consoleCoolantFill, out _consoleSubVal);
        }

        // ---------- UI хелперы ----------

        private RectTransform AddPanel(RectTransform parent, string name, Vector2 min, Vector2 max, Color col)
        {
            var img = AddImg(parent, name, col);
            var rt = img.rectTransform;
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private Image AddImg(RectTransform parent, string name, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI AddText(RectTransform parent, string name, string txt, int size, Color col, TextAnchor align, Vector2 min, Vector2 max, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.GetComponent<TextMeshProUGUI>();
            if (_tmpFont != null) t.font = _tmpFont;
            t.text = txt;
            t.fontSize = Mathf.Max(10, size);
            t.color = col;
            t.alignment = align switch
            {
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                TextAnchor.UpperCenter => TextAlignmentOptions.Top,
                TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
                TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
                TextAnchor.MiddleCenter => TextAlignmentOptions.Center,
                TextAnchor.MiddleRight => TextAlignmentOptions.Right,
                TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
                TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
                TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
                _ => TextAlignmentOptions.Center
            };
            t.fontStyle = style == FontStyle.Bold ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }

        private void BuildBar(RectTransform parent, string name, string label, Vector2 min, Vector2 max, int fontSize, Color fillCol, out Image fillImg, out TextMeshProUGUI valText)
        {
            var box = AddPanel(parent, name, min, max, BgPanel);
            AddBorder(box, new Color(color.r, color.g, color.b, 0.25f), 2f);

            AddText(box, "Lbl", label, fontSize, TextDim, TextAnchor.MiddleLeft,
                new Vector2(0.03f, 0.50f), new Vector2(0.55f, 0.94f), FontStyle.Bold);
            valText = AddText(box, "Val", "0%", fontSize, TextLight, TextAnchor.MiddleRight,
                new Vector2(0.45f, 0.50f), new Vector2(0.97f, 0.94f), FontStyle.Bold);

            var track = AddPanel(box, "Track", new Vector2(0.03f, 0.12f), new Vector2(0.97f, 0.42f), TrackDark);
            fillImg = AddImg(track, "Fill", fillCol);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0.5f;
            Stretch(fillImg.rectTransform, 0, 0, 0, 0);
        }

        private Image AddBorder(RectTransform parent, Color col, float thickness)
        {
            var top = AddImg(parent, "BorderT", col);
            top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = new Vector2(1, 1);
            top.rectTransform.offsetMin = new Vector2(0, -thickness); top.rectTransform.offsetMax = Vector2.zero;

            var bot = AddImg(parent, "BorderB", col);
            bot.rectTransform.anchorMin = new Vector2(0, 0); bot.rectTransform.anchorMax = new Vector2(1, 0);
            bot.rectTransform.offsetMin = Vector2.zero; bot.rectTransform.offsetMax = new Vector2(0, thickness);

            var lft = AddImg(parent, "BorderL", col);
            lft.rectTransform.anchorMin = new Vector2(0, 0); lft.rectTransform.anchorMax = new Vector2(0, 1);
            lft.rectTransform.offsetMin = Vector2.zero; lft.rectTransform.offsetMax = new Vector2(thickness, 0);

            var rgt = AddImg(parent, "BorderR", col);
            rgt.rectTransform.anchorMin = new Vector2(1, 0); rgt.rectTransform.anchorMax = new Vector2(1, 1);
            rgt.rectTransform.offsetMin = new Vector2(-thickness, 0); rgt.rectTransform.offsetMax = Vector2.zero;

            return top;
        }

        private void AddCorners(RectTransform parent, Color col, float len, float thick)
        {
            void Corner(Vector2 a, Vector2 sx, Vector2 sy)
            {
                var h = AddImg(parent, "C_H", col);
                h.rectTransform.anchorMin = h.rectTransform.anchorMax = a;
                h.rectTransform.pivot = new Vector2(a.x, a.y);
                h.rectTransform.sizeDelta = new Vector2(len, thick);
                h.rectTransform.anchoredPosition = Vector2.zero;

                var v = AddImg(parent, "C_V", col);
                v.rectTransform.anchorMin = v.rectTransform.anchorMax = a;
                v.rectTransform.pivot = new Vector2(a.x, a.y);
                v.rectTransform.sizeDelta = new Vector2(thick, len);
                v.rectTransform.anchoredPosition = Vector2.zero;
            }
            Corner(new Vector2(0, 1), Vector2.right, Vector2.down);
            Corner(new Vector2(1, 1), Vector2.left, Vector2.down);
            Corner(new Vector2(0, 0), Vector2.right, Vector2.up);
            Corner(new Vector2(1, 0), Vector2.left, Vector2.up);
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        // ---------- обновление ----------

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f / Mathf.Max(1f, rate);

            bool dead = _dmg != null && _dmg.Destroyed;
            var m = ShipMalfunctions.Instance;
            float power = m != null ? m.Power : 1f;
            if (_dmg != null && Time.time - _dmg.LastHitTime < 0.25f)
            {
                power *= Random.Range(0.25f, 0.9f); // лёгкий глитч-скачок питания экранов при ударе
            }

            ApplyPower(_cgMain, power);
            ApplyPower(_cgLeft, power);
            ApplyPower(_cgRight, power);
            ApplyPower(_cgConsole, power);

            UpdateMain(dead, m);
            UpdateLeft();
            UpdateRight();
            UpdateConsole();
        }

        private static void ApplyPower(CanvasGroup cg, float p)
        {
            if (cg == null) return;
            cg.alpha = p > 0.35f ? Mathf.Clamp01(0.35f + p * 0.65f) : 0.08f;
        }

        private void UpdateMain(bool dead, ShipMalfunctions m)
        {
            if (_mainSpeedVal == null) return;

            _mainSpeedVal.text = dead ? "---" : $"{ship.Speed:000}";
            _mainSpeedVal.color = dead ? danger : (ship.Boost ? warn : TextLight);

            // Статус шапки
            if (dead)
            {
                _mainHeaderStatus.text = "CRITICAL";
                _mainHeaderStatus.color = danger;
                _mainStatusBadge.color = new Color(danger.r, danger.g, danger.b, 0.25f);
                _mainFaultBanner.text = "КОРАБЛЬ РАЗРУШЕН — ВОССТАНОВЛЕНИЕ...";
            }
            else if (m != null && m.Rebooting)
            {
                _mainHeaderStatus.text = "REBOOT";
                _mainHeaderStatus.color = warn;
                _mainStatusBadge.color = new Color(warn.r, warn.g, warn.b, 0.25f);
                _mainFaultBanner.text = $"ПЕРЕЗАПУСК СИСТЕМ {Mathf.RoundToInt(m.RebootProgress * 100f)}%";
                _mainFaultBanner.color = warn;
            }
            else if (m != null && m.Active != ShipMalfunctions.Fault.None)
            {
                bool blink = Mathf.Repeat(Time.unscaledTime, 0.7f) < 0.4f;
                _mainHeaderStatus.text = "ALERT";
                _mainHeaderStatus.color = danger;
                _mainStatusBadge.color = new Color(danger.r, danger.g, danger.b, 0.25f);
                _mainFaultBanner.text = blink ? $"▲ {ShipMalfunctions.Name(m.Active)} [R / ENTER]" : "";
                _mainFaultBanner.color = danger;
            }
            else if (ship.Boost)
            {
                _mainHeaderStatus.text = "BOOST";
                _mainHeaderStatus.color = warn;
                _mainStatusBadge.color = new Color(warn.r, warn.g, warn.b, 0.25f);
                _mainFaultBanner.text = "";
            }
            else
            {
                _mainHeaderStatus.text = "NOMINAL";
                _mainHeaderStatus.color = GoodGreen;
                _mainStatusBadge.color = new Color(GoodGreen.r, GoodGreen.g, GoodGreen.b, 0.18f);
                _mainFaultBanner.text = (m != null && Time.time - m.MessageTime < 2.5f) ? m.Message : "";
                _mainFaultBanner.color = warn;
            }

            // Тяга
            float thr = Mathf.Clamp01(ship.Throttle);
            _mainThrustFill.fillAmount = thr;
            _mainThrustFill.color = ship.Boost ? warn : color;
            _mainThrustPct.text = ship.Boost ? $"{Mathf.RoundToInt(thr * 100f)}% BOOST" : $"{Mathf.RoundToInt(thr * 100f)}%";

            // Реактор и Навигация
            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            if (rdm != null)
            {
                float stab01 = Mathf.Clamp01(rdm.ReactorStability / 100f);
                var sc = rdm.ReactorStability > 60f ? GoodGreen : rdm.ReactorStability > 30f ? warn : danger;
                _mainReactorFill.fillAmount = stab01;
                _mainReactorFill.color = sc;
                _mainReactorPct.text = $"{rdm.ReactorStability:0}%";
                _mainReactorPct.color = sc;

                if (rdm.HangarEntrance != null)
                {
                    var d = rdm.HangarEntrance.position - ship.transform.position;
                    float x = Vector3.Dot(d, ship.RightWorld), y = Vector3.Dot(d, ship.UpWorld), z = Vector3.Dot(d, ship.ForwardWorld);
                    bool aligned = z > 0 && Mathf.Abs(x) < z * 0.15f && Mathf.Abs(y) < z * 0.15f;
                    string arrow = aligned ? "●" : Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "►" : "◄") : (y > 0 ? "▲" : "▼");
                    bool approach = rdm.State == ReactorDeliveryMission.MissionState.Approach && rdm.DistanceToStation <= rdm.approachDistance;
                    if (approach)
                    {
                        string metric = !rdm.DockingSpeedOk ? $"{ship.Speed:0}/{rdm.maxDockingSpeed:0} М/С"
                            : !rdm.DockingCourseOk ? $"{rdm.DockingAngleError:0}°"
                            : !rdm.DockingOffsetOk ? $"{rdm.DockingLateralOffset:0} М"
                            : $"{ship.Speed:0} М/С";
                        _mainNavText.text = $"{rdm.ApproachHint}  {metric}";
                        _mainNavText.color = rdm.DockingCaptureAllowed ? GoodGreen : warn;
                    }
                    else
                    {
                        _mainNavText.text = $"СТАНЦИЯ  {arrow}  {rdm.DistanceToStation:0} м";
                        _mainNavText.color = aligned ? GoodGreen : color;
                    }

                    if (_mainNavDotRt != null)
                    {
                        float nx = Mathf.Clamp(x / Mathf.Max(1f, Mathf.Abs(z)), -1f, 1f);
                        float ny = Mathf.Clamp(y / Mathf.Max(1f, Mathf.Abs(z)), -1f, 1f);
                        _mainNavDotRt.anchoredPosition = new Vector2(nx * 140f, ny * 90f);
                        _mainNavDotImg.color = aligned ? GoodGreen : (z < 0 ? danger : warn);
                    }
                }
            }
            else
            {
                _mainReactorFill.fillAmount = 1f;
                _mainReactorPct.text = "100%";
                var rc = RingCourse.Instance;
                if (rc != null && rc.NextRing != null)
                {
                    var d = rc.NextRing.position - ship.transform.position;
                    float x = Vector3.Dot(d, ship.RightWorld), y = Vector3.Dot(d, ship.UpWorld), z = Vector3.Dot(d, ship.ForwardWorld);
                    string arrow = z > 0 && Mathf.Abs(x) < z * 0.15f && Mathf.Abs(y) < z * 0.15f ? "●"
                        : Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "►" : "◄") : (y > 0 ? "▲" : "▼");
                    _mainNavText.text = $"КОЛЬЦО {rc.Passed + 1}  {arrow}  {d.magnitude:0} м";
                }
            }

            // Авиагоризонт (реагирует на крен и тангаж корабля)
            if (_mainHorizonRt != null)
            {
                float bank = Vector3.SignedAngle(ship.UpWorld, Vector3.up, ship.ForwardWorld);
                float pitchAngle = Mathf.Asin(Mathf.Clamp(ship.ForwardWorld.y, -1f, 1f)) * Mathf.Rad2Deg;
                _mainHorizonRt.localRotation = Quaternion.Euler(0f, 0f, -bank);
                _mainHorizonRt.anchoredPosition = new Vector2(0f, Mathf.Clamp(-pitchAngle * 2.2f, -90f, 90f));
            }
        }

        private void UpdateLeft()
        {
            if (_leftHullVal == null) return;

            if (_dmg != null)
            {
                var hc = _dmg.Hull01 > 0.6f ? GoodGreen : _dmg.Hull01 > 0.3f ? warn : danger;
                _leftHullFill.fillAmount = _dmg.Hull01;
                _leftHullFill.color = hc;
                _leftHullVal.text = $"{_dmg.Hull:0}%";
                _leftHullVal.color = hc;

                bool hit = Time.time - _dmg.LastHitTime < 1.5f;
                _leftHitBanner.text = hit ? $"УДАР -{_dmg.LastHit:0}" : "";
            }

            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            if (rdm != null)
            {
                float t01 = Mathf.Clamp01((rdm.CoreTemperature - 200f) / 800f);
                var tc = t01 < 0.55f ? color : t01 < 0.8f ? warn : danger;
                _leftTempFill.fillAmount = t01;
                _leftTempFill.color = tc;
                _leftTempVal.text = $"{rdm.CoreTemperature:0}°C";
                _leftTempVal.color = tc;

                _leftCoolantVal.text = rdm.PurgeReady ? "ОХЛАДИТЕЛЬ: ГОТОВ [C / P / BTN2]" : $"ОХЛАЖДЕНИЕ: {rdm.PurgeCooldownLeft:0} с";
                _leftCoolantVal.color = rdm.PurgeReady ? GoodGreen : TextDim;
            }
            else
            {
                _leftTempFill.fillAmount = 0.25f;
                _leftTempVal.text = "NOMINAL";
                _leftCoolantVal.text = "СИСТЕМЫ В НОРМЕ";
            }

            _leftAssistFill.fillAmount = Mathf.Clamp01(ship.flightAssist / 3f);
            _leftAssistVal.text = $"{ship.flightAssist:0.0}";
        }

        private void UpdateRight()
        {
            if (_rightDeviceVal == null) return;

            string dev = InputManager.GetCurrentDevice();
            _rightDeviceVal.text = dev;
            var dc = dev == "THRUSTMASTER" ? GoodGreen : (dev == "MOZA" ? color : warn);
            _rightDeviceVal.color = dc;
            _rightDeviceBadge.color = new Color(dc.r, dc.g, dc.b, 0.18f);

            _rightAxesVal.text = $"ТАНГ  {ship.Pitch:+0.00;-0.00; 0.00}\nКРЕН  {ship.Roll:+0.00;-0.00; 0.00}\nРЫСК  {ship.Yaw:+0.00;-0.00; 0.00}";

            if (_rightStickDotRt != null)
            {
                // X = крен, Y = -тангаж (вперед = вверх на индикаторе)
                _rightStickDotRt.anchoredPosition = new Vector2(ship.Roll * _rightPadRadius, ship.Pitch * _rightPadRadius);
                _rightStickDot.color = ship.Boost ? warn : dc;
            }

            var pm = PlatformMotionCue.Instance;
            if (pm != null)
            {
                _rightSeatVal.text = $"Т: {pm.Pitch:+0;-0;0}°   К: {pm.Roll:+0;-0;0}°";
                _rightSeatStatus.text = pm.emergencyStop ? "АВАРИЙНЫЙ СТОП" : pm.Status;
                _rightSeatStatus.color = pm.emergencyStop ? danger : GoodGreen;
            }
            else
            {
                _rightSeatVal.text = "Т: 0°   К: 0°";
                _rightSeatStatus.text = "SIMULATION";
                _rightSeatStatus.color = TextDim;
            }
        }

        private void UpdateConsole()
        {
            if (_consoleMissionVal == null) return;

            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            if (rdm != null)
            {
                _consoleHeader.text = "MISSION // REACTOR";
                _consoleMissionVal.text = rdm.MissionStatusText;
                _consoleTimerVal.text = Fmt(rdm.ElapsedTime);
                if (rdm.PurgeReady)
                {
                    _consoleCoolantFill.fillAmount = 1f;
                    _consoleCoolantFill.color = GoodGreen;
                    _consoleSubVal.text = "ГОТОВ [C]";
                    _consoleSubVal.color = GoodGreen;
                }
                else
                {
                    _consoleCoolantFill.fillAmount = Mathf.Clamp01(1f - rdm.PurgeCooldownLeft / Mathf.Max(0.1f, rdm.purgeCooldown));
                    _consoleCoolantFill.color = warn;
                    _consoleSubVal.text = $"{rdm.PurgeCooldownLeft:0} с";
                    _consoleSubVal.color = warn;
                }
                return;
            }

            var rc = RingCourse.Instance;
            if (rc != null)
            {
                _consoleHeader.text = "COURSE // RINGS";
                _consoleMissionVal.text = rc.Finished ? "ФИНИШ!" : $"КОЛЬЦА {rc.Passed}/{rc.Total}";
                _consoleTimerVal.text = Fmt(rc.ElapsedTime);
                _consoleCoolantFill.fillAmount = rc.Total > 0 ? (float)rc.Passed / rc.Total : 0f;
                _consoleCoolantFill.color = color;
                _consoleSubVal.text = rc.BestTime > 0 ? $"ЛУЧШ. {Fmt(rc.BestTime)}" : "---";
            }
        }

        private static string Fmt(float t) => t <= 0 ? "--:--" : $"{(int)(t / 60):0}:{t % 60:00.0}";
    }
}
