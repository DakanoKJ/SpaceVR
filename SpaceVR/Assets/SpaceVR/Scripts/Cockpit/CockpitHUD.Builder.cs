using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpaceVR
{
    public partial class CockpitHUD
    {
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
            var canvas = legacyText.GetComponentInParent<Canvas>(true);
            var canvasRt = canvas != null
                ? (RectTransform)canvas.transform
                : (RectTransform)legacyText.transform.parent;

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
            AddText(header, "Title", "ORION-7 // PFD", Mathf.RoundToInt(h * 0.044f), TextDim, TextAnchor.MiddleLeft,
                new Vector2(0.02f, 0f), new Vector2(0.65f, 1f), FontStyle.Bold);

            _mainStatusBadge = AddPanel(header, "StatusBadge", new Vector2(0.70f, 0.16f), new Vector2(0.985f, 0.84f), new Color(color.r, color.g, color.b, 0.22f)).GetComponent<Image>();
            _mainHeaderStatus = AddText(_mainStatusBadge.rectTransform, "StatusTxt", "NOMINAL", Mathf.RoundToInt(h * 0.038f), color, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, FontStyle.Bold);

            // Баннер неисправностей (поверх или под шапкой)
            _mainFaultBanner = AddText(root, "FaultBanner", "", Mathf.RoundToInt(h * 0.045f), danger, TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.84f), FontStyle.Bold);

            // Левый блок: Скорость + Навигация + Пипы маяков
            var speedPanel = AddPanel(root, "SpeedPanel", new Vector2(0.02f, 0.28f), new Vector2(0.56f, 0.76f), BgPanel);
            AddBorder(speedPanel, new Color(color.r, color.g, color.b, 0.35f), 2f);
            AddText(speedPanel, "SpdLbl", "СКОРОСТЬ", Mathf.RoundToInt(h * 0.036f), TextDim, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.76f), new Vector2(0.45f, 0.95f), FontStyle.Bold);
            _mainSpeedLimit = AddText(speedPanel, "SpdLim", "MAX 120", Mathf.RoundToInt(h * 0.032f), TextDim, TextAnchor.UpperRight,
                new Vector2(0.45f, 0.76f), new Vector2(0.96f, 0.95f), FontStyle.Bold);

            _mainBeaconPips = new Image[5];
            for (int i = 0; i < _mainBeaconPips.Length; i++)
            {
                float xMin = 0.68f + i * 0.058f;
                var pip = AddImg(speedPanel, $"BeaconPip_{i}", TrackDark);
                var prt = pip.rectTransform;
                prt.anchorMin = new Vector2(xMin, 0.62f);
                prt.anchorMax = new Vector2(xMin + 0.045f, 0.72f);
                prt.offsetMin = prt.offsetMax = Vector2.zero;
                _mainBeaconPips[i] = pip;
            }

            _mainSpeedVal = AddText(speedPanel, "SpdVal", "000", Mathf.RoundToInt(h * 0.22f), TextLight, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.28f), new Vector2(0.70f, 0.84f), FontStyle.Bold);
            AddText(speedPanel, "SpdUnit", "М/С", Mathf.RoundToInt(h * 0.052f), color, TextAnchor.LowerLeft,
                new Vector2(0.70f, 0.32f), new Vector2(0.96f, 0.54f), FontStyle.Bold);

            _mainNavText = AddText(speedPanel, "NavText", "СТАНЦИЯ ● 0 м", Mathf.RoundToInt(h * 0.046f), color, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.26f), FontStyle.Bold);

            // Правый блок: Авиагоризонт / Прицел курса
            var attPanel = AddPanel(root, "AttPanel", new Vector2(0.58f, 0.28f), new Vector2(0.98f, 0.76f), BgPanel);
            AddBorder(attPanel, new Color(color.r, color.g, color.b, 0.35f), 2f);
            attPanel.gameObject.AddComponent<RectMask2D>();
            AddText(attPanel, "AttLbl", "АВИАГОРИЗОНТ", Mathf.RoundToInt(h * 0.032f), TextDim, TextAnchor.UpperCenter,
                new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.96f), FontStyle.Bold);

            // Внутренняя рамка ориентира вокруг перекрестия
            var retBox = AddPanel(attPanel, "ReticleBox", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            retBox.anchorMin = retBox.anchorMax = new Vector2(0.5f, 0.48f);
            retBox.sizeDelta = new Vector2(78f, 78f);
            AddBorder(retBox, new Color(color.r, color.g, color.b, 0.30f), 2f);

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

            _consoleBarTitle = BuildBar(root, "CoolantBar", "ОХЛАДИТЕЛЬ", new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.28f),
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

        private TextMeshProUGUI BuildBar(RectTransform parent, string name, string label, Vector2 min, Vector2 max, int fontSize, Color fillCol, out Image fillImg, out TextMeshProUGUI valText)
        {
            var box = AddPanel(parent, name, min, max, BgPanel);
            AddBorder(box, new Color(color.r, color.g, color.b, 0.25f), 2f);

            var lblText = AddText(box, "Lbl", label, fontSize, TextDim, TextAnchor.MiddleLeft,
                new Vector2(0.03f, 0.50f), new Vector2(0.58f, 0.94f), FontStyle.Bold);
            valText = AddText(box, "Val", "0%", fontSize, TextLight, TextAnchor.MiddleRight,
                new Vector2(0.45f, 0.50f), new Vector2(0.97f, 0.94f), FontStyle.Bold);

            var track = AddPanel(box, "Track", new Vector2(0.03f, 0.12f), new Vector2(0.97f, 0.42f), TrackDark);
            fillImg = AddImg(track, "Fill", fillCol);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0.5f;
            Stretch(fillImg.rectTransform, 0, 0, 0, 0);

            // Сегментные риски шкалы (20 / 40 / 60 / 80%)
            for (int t = 1; t <= 4; t++)
            {
                float frac = t * 0.2f;
                var tick = AddImg(track, $"Tick_{t}", new Color(0.01f, 0.03f, 0.05f, 0.65f));
                tick.rectTransform.anchorMin = new Vector2(frac, 0f);
                tick.rectTransform.anchorMax = new Vector2(frac, 1f);
                tick.rectTransform.sizeDelta = new Vector2(3f, 0f);
            }

            return lblText;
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
    }
}
