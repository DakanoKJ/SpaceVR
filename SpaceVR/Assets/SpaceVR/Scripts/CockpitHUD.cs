using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>
    /// Показания на экранах кабины (SCR_Main, SCR_Left, SCR_Right, SCR_Console).
    /// Текст — UI в мировом пространстве (шейдер UI/Default работает в VR Single Pass Instanced).
    /// Экраны создаёт сборщик сцены; если их нет — создаются при запуске.
    /// </summary>
    public class CockpitHUD : MonoBehaviour
    {
        public ShipFlightController ship;
        public Text main, left, right, console;
        [Tooltip("Обновлений в секунду")] public float rate = 15f;
        public Color color = new Color(0.86f, 0.89f, 0.93f);     // тускло-белый интерфейс
        public Color warn = new Color(0.96f, 0.93f, 0.78f);      // мягкий бледно-золотой/белый
        public Color danger = new Color(1f, 0.25f, 0.25f);

        private ShipDamage _dmg;
        private MozaShipInput _wheel;
        private float _next;
        private readonly StringBuilder _sb = new StringBuilder();

        private const float PxPerM = 5000f;   // 1 px = 0,2 мм — текст чёткий в шлеме

        private void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship == null) { enabled = false; return; }
            if (main == null && left == null && right == null && console == null) Build(ship.transform);
            _dmg = ship.GetComponent<ShipDamage>();
            _wheel = ship.GetComponentInChildren<MozaShipInput>();
            if (_wheel == null) _wheel = FindAnyObjectByType<MozaShipInput>();
        }

        // ---------- создание экранов ----------

        /// <summary>Создаёт текст на каждом экране кабины. Вызывается сборщиком сцены в редакторе.</summary>
        public void Build(Transform shipRoot)
        {
            var eye = CockpitControlsAnimator.FindDeep(shipRoot, "PILOT_EyePoint");
            var eyePos = eye != null ? eye.position : shipRoot.position + Vector3.up * 1.2f;
            var up = Application.isPlaying && ship != null ? ship.UpWorld : Vector3.up;   // в редакторе корабль стоит ровно
            main = MakeScreen(shipRoot, "SCR_Main", eyePos, up, TextAnchor.MiddleCenter);
            left = MakeScreen(shipRoot, "SCR_Left", eyePos, up, TextAnchor.MiddleLeft);
            right = MakeScreen(shipRoot, "SCR_Right", eyePos, up, TextAnchor.MiddleLeft);
            // консоль сбоку от кресла: текст читается «как лист на столе» — верх строки от пилота вперёд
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
            rt.SetPositionAndRotation(center + rot * Vector3.back * 0.002f, rot);   // 2 мм перед стеклом экрана
            rt.localScale = Vector3.one / PxPerM;
            rt.SetParent(root, true);   // к корню корабля: у меша экрана может быть неравномерный масштаб
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            rt.sizeDelta = size * PxPerM * 0.9f;   // поля 5% по краям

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

        /// <summary>
        /// Плоскость экрана: лицевые грани (смотрят на пилота) → центр, поворот (Z — от пилота в экран, Y — вверх), размер в метрах.
        /// </summary>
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
                // площадь-взвешенные нормали граней, смотрящих на пилота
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
                    // только грани, почти параллельные главной (сам экран, без торцов)
                    foreach (var f in faces)
                        if (Vector3.Dot(f.nn.normalized, main) > 0.95f) { front.Add(f.a); front.Add(f.b); front.Add(f.c); }
                    n = main;
                }
            }
            var fwd = -n;                                       // от пилота в экран
            // Вертикальный экран: «верх» текста — вверх. Лежачий (консоль): «верх» — от пилота по линии взгляда.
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
            var lc = (mn + mx) * 0.5f; lc.z = mn.z;            // ближняя к пилоту поверхность
            center = rot * lc;
            size = new Vector2(mx.x - mn.x, mx.y - mn.y);
        }

        // ---------- обновление ----------

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f / Mathf.Max(1f, rate);
            bool dead = _dmg != null && _dmg.Destroyed;
            var m = ShipMalfunctions.Instance;
            float power = m != null ? m.Power : 1f;
            SetPower(main, power); SetPower(left, power); SetPower(right, power); SetPower(console, power);

            if (main != null) main.text = dead ? Colored("КОРАБЛЬ РАЗРУШЕН\n" + Sz("восстановление…", 0.7f), danger) : FaultText(m) + MainText();
            if (left != null) left.text = LeftText();
            if (right != null) right.text = RightText();
            if (console != null) console.text = ConsoleText();
        }

        private int _base = 40;
        /// <summary>Текст другого размера: у UI Text тег size принимает только пиксели.</summary>
        private string Sz(string s, float k) => $"<size={Mathf.RoundToInt(_base * k)}>{s}</size>";

        private void Start()
        {
            // главный экран: фиксированный базовый размер (автоподбор ломает теги size)
            if (main != null)
            {
                main.resizeTextForBestFit = false;
                main.verticalOverflow = VerticalWrapMode.Overflow;
                _base = Mathf.Max(10, Mathf.RoundToInt(main.rectTransform.rect.height * 0.12f));
                main.fontSize = _base;
            }
        }

        private void SetPower(Text t, float p)
        {
            if (t == null) return;
            bool on = p > 0.35f;
            if (t.enabled != on) t.enabled = on;
            var c = t.color; c.a = Mathf.Clamp01(0.3f + p); t.color = c;
        }

        private string FaultText(ShipMalfunctions m)
        {
            if (m == null) return "";
            if (m.Rebooting) return Colored("ПЕРЕЗАПУСК " + Bar(m.RebootProgress, 8), warn) + "\n";
            bool blink = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.5f;
            if (m.Active != ShipMalfunctions.Fault.None)
                return Colored((blink ? "▲ " : "   ") + ShipMalfunctions.Name(m.Active), danger) + "\n" + Sz("R / ↵ — перезапуск", 0.65f) + "\n";
            if (Time.time - m.MessageTime < 2.5f) return Colored(m.Message, warn) + "\n";
            return "";
        }

        private string MainText()
        {
            _sb.Clear();
            _sb.Append(Sz($"{ship.Speed:000}", 2.2f)).Append(" м/с\n");
            _sb.Append("ТЯГА ").Append(Bar(ship.Throttle, 10));
            if (ship.Boost) _sb.Append('\n').Append(Colored("ФОРСАЖ", warn));

            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null)
            {
                var stabColor = rdm.ReactorStability > 60f ? color : rdm.ReactorStability > 30f ? warn : danger;
                _sb.Append("\nРЕАКТОР ").Append(Colored($"{rdm.ReactorStability:0}%", stabColor)).Append(" ").Append(Colored(Bar(rdm.ReactorStability / 100f, 6), stabColor));
                if (rdm.HangarEntrance != null)
                {
                    var d = rdm.HangarEntrance.position - ship.transform.position;
                    float x = Vector3.Dot(d, ship.RightWorld), y = Vector3.Dot(d, ship.UpWorld), z = Vector3.Dot(d, ship.ForwardWorld);
                    string arrow = z > 0 && Mathf.Abs(x) < z * 0.15f && Mathf.Abs(y) < z * 0.15f ? "●"
                        : Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "►" : "◄") : (y > 0 ? "▲" : "▼");
                    _sb.Append($"\nСТАНЦИЯ {arrow} {rdm.DistanceToStation:0} м");
                }
                if (rdm.State == ReactorDeliveryMission.MissionState.DockingSequence || rdm.State == ReactorDeliveryMission.MissionState.Docked)
                {
                    _sb.Append('\n').Append(Colored(rdm.MissionStatusText, warn));
                }
            }
            else
            {
                var rc = RingCourse.Instance;
                if (rc != null && rc.NextRing != null)
                {
                    var d = rc.NextRing.position - ship.transform.position;
                    float x = Vector3.Dot(d, ship.RightWorld), y = Vector3.Dot(d, ship.UpWorld), z = Vector3.Dot(d, ship.ForwardWorld);
                    string arrow = z > 0 && Mathf.Abs(x) < z * 0.15f && Mathf.Abs(y) < z * 0.15f ? "●"
                        : Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "►" : "◄") : (y > 0 ? "▲" : "▼");
                    _sb.Append($"\nКОЛЬЦО {rc.Passed + 1}  {arrow}  {d.magnitude:0} м");
                }
            }
            return _sb.ToString();
        }

        private string LeftText()
        {
            _sb.Clear();
            if (_dmg != null)
            {
                var c = _dmg.Hull01 > 0.6f ? color : _dmg.Hull01 > 0.3f ? warn : danger;
                _sb.Append("КОРПУС\n").Append(Colored($"{_dmg.Hull:0}%", c)).Append('\n').Append(Colored(Bar(_dmg.Hull01, 8), c));
                if (Time.time - _dmg.LastHitTime < 1.5f) _sb.Append('\n').Append(Colored($"УДАР −{_dmg.LastHit:0}", danger));
            }
            _sb.Append($"\nСТАБ. {ship.flightAssist:0.0}");
            return _sb.ToString();
        }

        private string RightText()
        {
            _sb.Clear();
            var pm = PlatformMotionCue.Instance;
            if (pm != null)
            {
                _sb.Append("КРЕСЛО\n");
                _sb.Append($"танг {pm.Pitch:+0;-0;0}°\nкрен {pm.Roll:+0;-0;0}°\n");
                _sb.Append(pm.emergencyStop ? Colored("СТОП", danger) : Colored(pm.Status, color));
            }
            bool wheel = _wheel != null && _wheel.Active;
            var tm = ThrustMasterInput.Instance;
            if (tm != null && tm.Active)
            {
                _sb.Append($"\nTM: {tm.DeviceName}\nТ:{tm.pitch:+0.0;-0.0} К:{tm.roll:+0.0;-0.0} Р:{tm.yaw:+0.0;-0.0}");
            }
            else if (wheel)
            {
                _sb.Append($"\nРУЛЬ {_wheel.WheelAngleDegrees:+0;-0;0}°");
            }
            else
            {
                _sb.Append("\nКЛАВИАТУРА");
            }
            return _sb.ToString();
        }

        private string ConsoleText()
        {
            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null)
            {
                _sb.Clear();
                _sb.Append($"МИССИЯ: {rdm.MissionStatusText}\n");
                _sb.Append($"ЯДРО: {rdm.CoreTemperature:0}°C   ");
                _sb.Append(rdm.PurgeReady ? Colored("ОХЛАДИТЕЛЬ: ГОТОВ [C/BTN2]", warn) : $"ОХЛАЖДЕНИЕ: {rdm.PurgeCooldownLeft:0} с");
                _sb.Append($"\nВРЕМЯ: {Fmt(rdm.ElapsedTime)}");
                return _sb.ToString();
            }

            var rc = RingCourse.Instance;
            if (rc == null) return "";
            _sb.Clear();
            _sb.Append($"ТРАССА {rc.Passed}/{rc.Total}   ");
            _sb.Append($"ВРЕМЯ {Fmt(rc.ElapsedTime)}");
            if (rc.BestTime > 0) _sb.Append($"   ЛУЧШЕЕ {Fmt(rc.BestTime)}");
            if (rc.Finished) _sb.Append('\n').Append(Colored("ФИНИШ! Новая трасса через 5 с", warn));
            return _sb.ToString();
        }

        private static string Fmt(float t) => t <= 0 ? "--:--" : $"{(int)(t / 60):0}:{t % 60:00.0}";
        private static string Bar(float v, int n)
        {
            int k = Mathf.RoundToInt(Mathf.Clamp01(v) * n);
            return new string('■', k) + new string('□', n - k);
        }
        private static string Colored(string s, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{s}</color>";
    }
}
