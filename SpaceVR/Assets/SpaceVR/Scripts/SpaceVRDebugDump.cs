using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceVR
{
    /// <summary>
    /// Диагностика: в Play каждую секунду пишет в Logs/spacevr_debug.txt положение камеры,
    /// точки глаз, руля, носа и скорость корабля. Ничего не меняет в сцене.
    /// </summary>
    public class SpaceVRDebugDump : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            // Работает только если в папке Logs проекта есть файл spacevr_debug_on или spacevr_autotest
            var logs = Path.Combine(Application.dataPath, "..", "Logs");
            if (!File.Exists(Path.Combine(logs, "spacevr_debug_on")) && !File.Exists(Path.Combine(logs, "spacevr_autotest"))) return;
            var go = new GameObject("[SpaceVR Debug]") { hideFlags = HideFlags.HideAndDontSave };
            go.AddComponent<SpaceVRDebugDump>();
        }

        private string _path;
        private Rigidbody _rbWatch;
        private int _fixedN;

        // Автотест без клавиатуры: включается, если в Logs есть файл spacevr_autotest
        private bool _auto;
        private ShipFlightController _ctrl;

        private void LateUpdate()
        {
            if (!_auto || _ctrl == null) return;
            float t = Time.time;
            if (t < 2f) return;
            if (t < 5f) _ctrl.SetExternalInput(0, 0, 0, 1, 0);          // газ
            else if (t < 7f) _ctrl.SetExternalInput(1, 0, 0, 0, 0);     // нос вниз
            else if (t < 9f) _ctrl.SetExternalInput(0, 1, 0, 0, 0);     // поворот вправо
            else if (t < 11f) _ctrl.SetExternalInput(0, 0, 1, 0, 0);    // крен вправо
            else if (t < 14f) _ctrl.SetExternalInput(0, 0, 0, 0, 1);    // тормоз
            else if (t < 22f) WheelPhase(t);                              // руль MOZA (симуляция)
            else if (t < 75f) Autopilot(t);                               // пролёт трассы колец
            else if (t < 90f) Ram(t);                                      // таран астероида: урон, разрушение, возврат
            else if (t < 122f) FaultPhase(t);                              // все поломки по очереди + перезапуск
            else if (_wheel != null) _wheel.simulate = false;

            var look = Camera.main != null ? Camera.main.GetComponent<DesktopFallbackLook>() : null;
            if (look != null)
                look.LookPitch = t > 13.2f && t < 13.8f ? 38f : t > 13.8f && t < 14f ? 0f : t > 16.2f && t < 16.8f ? 38f : t > 19.6f && t < 20.4f ? 62f : t > 16f && t < 21f ? 0f : look.LookPitch;
            if (!_shot1 && t > 16.5f) { _shot1 = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "..", "Logs", "spacevr_shot_wheel.png")); }
            if (!_shot0 && t > 13.5f) { _shot0 = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "..", "Logs", "spacevr_shot_wheel0.png")); }
            if (!_shot3 && t > 20.1f) { _shot3 = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "..", "Logs", "spacevr_shot_pedals.png")); }
            if (!_shot2 && t > 30f) { _shot2 = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "..", "Logs", "spacevr_shot_rings.png")); }
        }

        private MozaShipInput _wheel;
        private bool _shot0, _shot1, _shot2, _shot3, _courseReset;
        private int _lastPassed = -1;

        private void WheelPhase(float t)
        {
            if (_wheel == null) _wheel = FindAnyObjectByType<MozaShipInput>();
            if (_wheel == null) return;
            _wheel.simulate = true;
            _wheel.simButtons.Clear();
            if (t < 17f) { _wheel.simSteering = 0.25f; _wheel.simThrottle = 0.8f; _wheel.simBrake = 0; _wheel.simClutch = 0; _wheel.simGear = 3; _wheel.simButtons.Add("BTN_South"); }
            else if (t < 19f) { _wheel.simSteering = -0.2f; _wheel.simThrottle = 0.3f; _wheel.simGear = 2; _wheel.simButtons.Add("BTN_RightShift"); }
            else if (t < 21f) { _wheel.simSteering = 0f; _wheel.simThrottle = 0f; _wheel.simBrake = 1f; _wheel.simClutch = 0.5f; _wheel.simGear = 0; }
            else { _wheel.simBrake = 0f; _wheel.simClutch = 0f; _wheel.simButtons.Add("BTN_Share"); }   // выровнять корабль
        }

        private int _faultIdx = -1;
        private void FaultPhase(float t)
        {
            var m = ShipMalfunctions.Instance;
            if (m == null) return;
            int idx = Mathf.FloorToInt((t - 90f) / 4f);   // 90..114: шесть поломок по 4 с
            if (idx != _faultIdx)
            {
                _faultIdx = idx;
                if (idx < 6) { m.Trigger((ShipMalfunctions.Fault)(idx + 1)); File.AppendAllText(_path, $"[{t:F1}] ПОЛОМКА {m.Active} сторона {m.Side} на {m.TimeLeft:F1} с\n"); }
                else if (idx == 6) { m.Trigger(ShipMalfunctions.Fault.StuckThruster); m.StartReboot(); File.AppendAllText(_path, $"[{t:F1}] ПЕРЕЗАПУСК при {m.Active}\n"); }
            }
            _ctrl.SetExternalInput(0, 0, 0, 0.5f, 0);
            if (Mathf.Repeat(t, 0.5f) < Time.deltaTime)
                File.AppendAllText(_path, $"  [{t:F1}] fault {m.Active} left {m.TimeLeft:F1} power {m.Power:F2} engine {m.Engine:F2} shake {m.Shake:F2} reboot {m.Rebooting} msg '{m.Message}' thrMul {_ctrl.ThrustMultiplier:F2} extra {_ctrl.ExtraThrust:F1} dist {V(_ctrl.AngularDisturbance)} auth {V(_ctrl.AxisAuthority)} angv {V(_ctrl.LocalAngularVelocity)} spd {_ctrl.Speed:F1} plat {(PlatformMotionCue.Instance != null ? PlatformMotionCue.Instance.Pitch : 0):F1}/{(PlatformMotionCue.Instance != null ? PlatformMotionCue.Instance.Roll : 0):F1}\n");
            if (!_shot4 && t > 102.5f) { _shot4 = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "..", "Logs", "spacevr_shot_fault.png")); }
        }
        private bool _shot4;

        private Transform _target;
        private void Ram(float t)
        {
            var field = FindAnyObjectByType<AsteroidField>();
            if (_target == null && field != null && field.transform.childCount > 0)
            {
                _target = field.transform.GetChild(0);
                _target.position = _ctrl.transform.position + _ctrl.ForwardWorld * 90f;
                File.AppendAllText(_path, $"[{t:F1}] ТАРАН: астероид {_target.name} поставлен в 90 м по курсу\n");
            }
            if (_target == null) return;
            var d = _target.position - _ctrl.transform.position;
            float x = Vector3.Dot(d, _ctrl.RightWorld), y = Vector3.Dot(d, _ctrl.UpWorld), z = Vector3.Dot(d, _ctrl.ForwardWorld);
            _ctrl.SetExternalInput(Mathf.Clamp(-y / Mathf.Max(z, 1f) * 4f, -1f, 1f), Mathf.Clamp(x / Mathf.Max(z, 1f) * 4f, -1f, 1f), 0f, 1f, 0f);
        }

        private void Autopilot(float t)
        {
            if (_wheel != null) { _wheel.simulate = false; _wheel.simButtons.Clear(); }
            var rc = RingCourse.Instance;
            if (rc == null) return;
            if (!_courseReset) { _courseReset = true; rc.Build(_ctrl.transform.position, _ctrl.ForwardWorld); }
            if (rc.Passed != _lastPassed)
            {
                _lastPassed = rc.Passed;
                File.AppendAllText(_path, $"[{t:F1}] КОЛЬЦА пройдено {rc.Passed}/{rc.Total} время {rc.ElapsedTime:F1}\n");
            }
            var ring = rc.NextRing;
            if (ring == null) { _ctrl.SetExternalInput(0, 0, 0, 0, 0.3f); return; }
            // целимся в точку перед кольцом по его оси, чтобы входить прямо
            var aim = ring.position - ring.forward * Mathf.Clamp(rc.NextDistance * 0.3f, 0f, 60f);
            var d = aim - _ctrl.transform.position;
            float x = Vector3.Dot(d, _ctrl.RightWorld), y = Vector3.Dot(d, _ctrl.UpWorld), z = Vector3.Dot(d, _ctrl.ForwardWorld);
            float yaw = Mathf.Clamp(Mathf.Atan2(x, Mathf.Max(z, 1f)) * 4f, -1f, 1f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(y, Mathf.Max(z, 1f)) * 4f, -1f, 1f);
            if (z < 0) yaw = x >= 0 ? 1f : -1f;
            // крен — держать горизонт
            float bank = Vector3.Dot(_ctrl.RightWorld, Vector3.up);
            float roll = Mathf.Clamp(bank * 3f, -1f, 1f);
            float aligned = Mathf.Clamp01(z / Mathf.Max(1f, d.magnitude));
            float target = 25f + 35f * aligned;
            float thr = _ctrl.Speed < target ? 1f : 0f;
            float brk = _ctrl.Speed > target + 8f ? 0.5f : 0f;
            _ctrl.SetExternalInput(pitch, yaw, roll, thr, brk);
        }

        private void FixedUpdate()
        {
            if (_rbWatch == null || _fixedN > 15) return;
            _fixedN++;
            File.AppendAllText(_path, $"fixed#{_fixedN} t={Time.fixedTime:F3} vel {V(_rbWatch.linearVelocity)} pos {V(_rbWatch.position)}\n");
        }
        private float _next;
        private int _n;

        private class ContactLog : MonoBehaviour
        {
            public string path;
            private void OnCollisionEnter(Collision c) =>
                File.AppendAllText(path, $"[{Time.time:F2}] столкновение: {c.collider.name} (тело {c.rigidbody?.name}), импульс {c.impulse.magnitude:F1}\n");
        }

        private void Start()
        {
            _path = Path.Combine(Application.dataPath, "..", "Logs", "spacevr_debug.txt");
            File.WriteAllText(_path, "SpaceVR debug " + System.DateTime.Now + "\n");
            var ctrl0 = FindAnyObjectByType<ShipFlightController>();
            _ctrl = ctrl0;
            _auto = File.Exists(Path.Combine(Application.dataPath, "..", "Logs", "spacevr_autotest"));
            if (_auto && ctrl0 != null && ctrl0.GetComponent<ShipMalfunctions>() != null) ctrl0.GetComponent<ShipMalfunctions>().randomFaults = false;   // поломки проверяются отдельно
            File.AppendAllText(_path, "автотест: " + _auto + "\n");
            if (ctrl0 != null)
            {
                ctrl0.gameObject.AddComponent<ContactLog>().path = _path;
                foreach (var col in ctrl0.GetComponentsInChildren<Collider>(true))
                    File.AppendAllText(_path, $"коллайдер корабля: {col.name} {col.GetType().Name} enabled={col.enabled} active={col.gameObject.activeInHierarchy}\n");
                foreach (var comp in ctrl0.GetComponents<Component>())
                    File.AppendAllText(_path, $"компонент корабля: {comp.GetType().FullName}\n");
                _rbWatch = ctrl0.GetComponent<Rigidbody>();
                var rb0 = _rbWatch;
                File.AppendAllText(_path, $"rb vel at start {V(rb0.linearVelocity)} mass {rb0.mass}\n");
            }
        }

        private static string V(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";

        private static Transform Find(string name)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == name && t.gameObject.scene.IsValid()) return t;
            return null;
        }

        private void Update()
        {
            if (Time.time < _next || _n > 130) return;
            _next = Time.time + 1f; _n++;
            var sb = new StringBuilder();
            sb.AppendLine($"--- t={Time.time:F1}");
            var cam = Camera.main;
            if (cam != null) sb.AppendLine($"camera pos {V(cam.transform.position)} fwd {V(cam.transform.forward)} up {V(cam.transform.up)} name {cam.name}");
            else sb.AppendLine("camera: Camera.main = null");
            foreach (var n in new[] { "PILOT_EyePoint", "CTRL_Wheel", "SHIP_Nose", "SEAT_Headrest", "XR Origin (Pilot)" })
            {
                var t = Find(n);
                if (t == null) { sb.AppendLine(n + ": нет"); continue; }
                var r = t.GetComponent<Renderer>();
                sb.AppendLine($"{n} pos {V(t.position)}" + (r != null ? $" bounds {V(r.bounds.center)}" : "") + $" fwd {V(t.forward)}");
            }
            var kb = Keyboard.current;
            sb.AppendLine($"keyboard {(kb != null ? kb.displayName : "null")} W={(kb != null && kb.wKey.isPressed)} gamepad={(Gamepad.current != null ? Gamepad.current.displayName : "null")}");
            var ctrl = FindAnyObjectByType<ShipFlightController>();
            if (ctrl != null)
            {
                var rb = ctrl.GetComponent<Rigidbody>();
                sb.AppendLine($"ship {ctrl.name} pos {V(ctrl.transform.position)} vel {V(rb.linearVelocity)} speed {ctrl.Speed:F1}");
                sb.AppendLine($"ship axes fwd {V(ctrl.ForwardWorld)} up {V(ctrl.UpWorld)} right {V(ctrl.RightWorld)}");
                sb.AppendLine($"input thr {ctrl.Throttle:F2} brk {ctrl.Brake:F2} pitch {ctrl.Pitch:F2} yaw {ctrl.Yaw:F2} roll {ctrl.Roll:F2} boost {ctrl.Boost}");
                var g = ctrl.GetComponent<MozaShipInput>();
                if (g != null) sb.AppendLine($"moza active {g.Active} steer {g.Steering:F2} thr {g.ThrottlePedal:F2} brk {g.BrakePedal:F2} clt {g.ClutchPedal:F2} gear {g.Gear} assist {ctrl.flightAssist:F1}");
                var an = ctrl.GetComponent<CockpitControlsAnimator>();
                if (an != null)
                {
                    sb.Append($"anim wheelAngle {an.WheelAngle:F0}");
                    foreach (var n in new[] { "CTRL_Wheel", "CTRL_Throttle", "CTRL_Brake", "CTRL_Clutch", "CTRL_Shifter" })
                    {
                        var tr = CockpitControlsAnimator.FindDeep(ctrl.transform, n);
                        if (tr != null) sb.Append($" {n} rot {V(tr.localEulerAngles)}");
                    }
                    sb.AppendLine();
                }
                var pm = PlatformMotionCue.Instance;
                if (pm != null) sb.AppendLine($"platform pitch {pm.Pitch:F1} roll {pm.Roll:F1} status '{pm.Status}' acc {V(ctrl.LocalAcceleration)} angv {V(ctrl.LocalAngularVelocity)}");
                var dm = ctrl.GetComponent<ShipDamage>();
                if (dm != null) sb.AppendLine($"hull {dm.Hull:F0} destroyed {dm.Destroyed}");
                var rc = RingCourse.Instance;
                if (rc != null) sb.AppendLine($"rings {rc.Passed}/{rc.Total} next dist {rc.NextDistance:F0} running {rc.Running} time {rc.ElapsedTime:F1}");
                var hud = ctrl.GetComponent<CockpitHUD>();
                if (hud != null && hud.main != null) sb.AppendLine("HUD main: " + hud.main.text.Replace("\n", " | "));
                if (hud != null && hud.left != null) sb.AppendLine("HUD left: " + hud.left.text.Replace("\n", " | "));
                if (hud != null && hud.right != null) sb.AppendLine("HUD right: " + hud.right.text.Replace("\n", " | "));
                if (hud != null && hud.console != null) sb.AppendLine("HUD console: " + hud.console.text.Replace("\n", " | "));
            }
            File.AppendAllText(_path, sb.ToString());
        }
    }
}
