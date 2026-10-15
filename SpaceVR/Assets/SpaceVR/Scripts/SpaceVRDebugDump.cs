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
            if (Time.time < _next || _n > 30) return;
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
                sb.AppendLine($"input thr {ctrl.Throttle:F2} brk {ctrl.Brake:F2} pitch {ctrl.Pitch:F2} yaw {ctrl.Yaw:F2} roll {ctrl.Roll:F2}");
            }
            File.AppendAllText(_path, sb.ToString());
        }
    }
}
