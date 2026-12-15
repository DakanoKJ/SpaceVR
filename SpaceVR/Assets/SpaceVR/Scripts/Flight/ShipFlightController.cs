using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceVR
{
    /// <summary>
    /// Аркадная модель полёта корабля. Ось «вперёд» берётся из кабины: от точки глаз к рулю,
    /// поэтому не зависит от того, как модель повёрнута после импорта.
    /// Ввод: клавиатура/геймпад (для теста без руля) или внешний (руль MOZA — шаг 2) через SetExternalInput.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ShipFlightController : MonoBehaviour
    {
        [Header("Кабина (заполняется сборщиком сцены)")]
        public Transform eyePoint;   // PILOT_EyePoint
        public Transform wheel;      // CTRL_Wheel
        [Tooltip("Оси корабля в его локальных координатах (заполняет сборщик сцены). Ноль — вычислить при старте.")]
        public Vector3 localForward = Vector3.zero;
        public Vector3 localUp = Vector3.zero;

        [Header("Тяга")]
        [Tooltip("Ускорение при полном газе, м/с²")] public float maxThrust = 25f;
        [Tooltip("Предельная скорость, м/с")] public float maxSpeed = 120f;
        [Tooltip("Замедление при полном тормозе, м/с²")] public float brakeDecel = 35f;
        [Tooltip("Ускорение бокового/вертикального смещения, м/с²")] public float strafeThrust = 10f;
        [Tooltip("Насколько быстро скорость доворачивает за носом (0 — чистый космос)")] public float flightAssist = 0.8f;

        [Header("Повороты, град/с")]
        public float pitchRate = 45f;
        public float yawRate = 55f;
        public float rollRate = 70f;
        [Tooltip("Резкость отклика на ручку")] public float angularResponse = 4f;
        [Tooltip("Насколько быстро гасится вращение после отпускания ручки")]
        public float releaseDamping = 10f;

        [Header("Тестовый ввод без руля")]
        public bool keyboardAndGamepad = true;

        [Header("Форсаж")]
        public float boostThrustMul = 2f;
        public float boostSpeedMul = 1.5f;

        /// <summary>Форсаж (кнопка A на руле или Left Shift на клавиатуре).</summary>
        public bool Boost { get; set; }
        /// <summary>Удар: изменение скорости, м/с, и направление удара в осях корабля (x — вправо, y — вверх, z — вперёд).</summary>
        public event System.Action<float, Vector3> Collided;
        public float MaxSpeedNow => maxSpeed * (Boost ? boostSpeedMul : 1f);
        /// <summary>Фактическая тяга с учётом форсажа (форсаж при отпущенном тормозе выводит двигатели на 100%).</summary>
        public float EffectiveThrottle => Boost && Brake < 0.1f ? Mathf.Max(Throttle, 1f) : Throttle;

        // Текущий ввод (−1…1, газ/тормоз 0…1) — читают платформа и HUD.
        // Pitch > 0 — нос вниз, Yaw > 0 — вправо, Roll > 0 — крен вправо.
        public float Pitch { get; private set; }
        public float Yaw { get; private set; }
        public float Roll { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Strafe { get; private set; }

        public float Speed => _rb != null ? _rb.linearVelocity.magnitude : 0f;
        /// <summary>Ускорение корабля в его собственных осях (x — вправо, y — вверх, z — вперёд), м/с².</summary>
        public Vector3 LocalAcceleration { get; private set; }
        /// <summary>Угловая скорость в собственных осях (x — тангаж, y — рыскание, z — крен), град/с.</summary>
        public Vector3 LocalAngularVelocity { get; private set; }
        public Vector3 ForwardWorld => transform.TransformDirection(_fwd);
        public Vector3 RightWorld => transform.TransformDirection(_right);
        public Vector3 UpWorld => transform.TransformDirection(_up);

        private Rigidbody _rb;
        private Vector3 _fwd = Vector3.forward, _up = Vector3.up, _right = Vector3.right; // в локальных осях
        private Vector3 _prevVel;
        private float _lastCollisionTime = -10f;
        private bool _external;
        private float _extTime;
        private Vector3 _startPos;
        private Quaternion _startRot;
        private Vector3 _originShift;
        private System.Action<Vector3> _onShift;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0.5f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // sweep-CCD на скорости 120–180 м/с против пролёта сквозь астероиды

            // Корень модели после импорта может быть повёрнут (Blender → Unity), поэтому оси берём
            // не из transform.up/forward, а из мира: «вверх» — вертикаль сцены, «вперёд» — от глаз к рулю.
            if (localForward.sqrMagnitude < 1e-6f || localUp.sqrMagnitude < 1e-6f)
            {
                var upW = Vector3.up;
                var fwdW = Vector3.forward;
                if (eyePoint != null && wheel != null)
                {
                    var f = Vector3.ProjectOnPlane(wheel.position - eyePoint.position, upW);
                    if (f.sqrMagnitude > 1e-4f) fwdW = f.normalized;
                }
                localForward = transform.InverseTransformDirection(fwdW);
                localUp = transform.InverseTransformDirection(upW);
            }
            _fwd = localForward.normalized;
            _up = Vector3.ProjectOnPlane(localUp, _fwd).normalized;
            _right = Vector3.Cross(_up, _fwd).normalized;
            _startRot = transform.rotation;
            _startPos = transform.position;

            _onShift = delta => _originShift += delta;
            FloatingOrigin.Shifted += _onShift;
        }

        private void OnDestroy()
        {
            if (_onShift != null) FloatingOrigin.Shifted -= _onShift;
        }

        /// <summary>Сбрасывает накопленную скорость/ускорения, чтобы при респауне не было ложного пика ускорения на платформе.</summary>
        public void ResetMotionState()
        {
            _prevVel = Vector3.zero;
            LocalAcceleration = Vector3.zero;
            LocalAngularVelocity = Vector3.zero;
            Pitch = Yaw = Roll = Throttle = Brake = Strafe = 0f;
            Boost = false;
        }

        /// <summary>Полный сброс корабля в исходную точку старта с нулевой скоростью.</summary>
        public void ResetToSpawn()
        {
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            var pos = _startPos + _originShift;
            transform.SetPositionAndRotation(pos, _startRot);
            if (_rb != null)
            {
                _rb.position = pos;
                _rb.rotation = _startRot;
            }
            ResetMotionState();
        }

        /// <summary>Выровнять корабль: горизонт как при старте, курс сохраняется, вращение гасится.</summary>
        public void ResetOrientation()
        {
            _rb.angularVelocity = Vector3.zero;
            var fwdStart = _startRot * _fwd;
            var fwdNow = Vector3.ProjectOnPlane(ForwardWorld, Vector3.up);
            if (fwdNow.sqrMagnitude < 1e-4f) fwdNow = fwdStart;
            var yaw = Quaternion.FromToRotation(Vector3.ProjectOnPlane(fwdStart, Vector3.up).normalized, fwdNow.normalized);
            _rb.MoveRotation(yaw * _startRot);
        }

        private void OnCollisionEnter(Collision c)
        {
            float impulseDv = c.impulse.magnitude / Mathf.Max(1f, _rb.mass);
            float relDv = c.relativeVelocity.magnitude * 0.75f;
            float dv = Mathf.Max(impulseDv, relDv);
            if (dv < 0.8f || Time.time - _lastCollisionTime < 0.12f) return;
            _lastCollisionTime = Time.time;
            var dirW = c.contactCount > 0 ? (c.GetContact(0).point - _rb.worldCenterOfMass).normalized : -_rb.linearVelocity.normalized;
            var l = transform.InverseTransformDirection(dirW);
            Collided?.Invoke(dv, new Vector3(Vector3.Dot(l, _right), Vector3.Dot(l, _up), Vector3.Dot(l, _fwd)));
        }

        /// <summary>Ввод от руля MOZA и т.п. Пока вызывается — клавиатура игнорируется.</summary>
        public void SetExternalInput(float pitch, float yaw, float roll, float throttle, float brake, float strafe = 0f)
        {
            Pitch = Mathf.Clamp(pitch, -1f, 1f);
            Yaw = Mathf.Clamp(yaw, -1f, 1f);
            Roll = Mathf.Clamp(roll, -1f, 1f);
            Throttle = Mathf.Clamp01(throttle);
            Brake = Mathf.Clamp01(brake);
            Strafe = Mathf.Clamp(strafe, -1f, 1f);
            _external = true;
            _extTime = Time.unscaledTime;
        }

        private void Update()
        {
            if (GameMenuManager.IsMenuBlockingFlight)
            {
                Boost = false;
                Pitch = Yaw = Roll = Throttle = Brake = Strafe = 0f;
                return;
            }

            if (_external && Time.unscaledTime - _extTime > 0.5f) _external = false;
            if (!keyboardAndGamepad) return;

            float pitch = 0, yaw = 0, roll = 0, thr = 0, brk = 0, str = 0;
            bool boost = false;
            bool kbActive = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftShiftKey.isPressed) { boost = true; kbActive = true; }
                if (kb.wKey.isPressed) { thr = 1f; kbActive = true; }
                if (kb.sKey.isPressed) { brk = 1f; kbActive = true; }
                if (kb.aKey.isPressed) { roll -= 1f; kbActive = true; }
                if (kb.dKey.isPressed) { roll += 1f; kbActive = true; }
                if (kb.upArrowKey.isPressed) { pitch += 1f; kbActive = true; }   // нос вниз
                if (kb.downArrowKey.isPressed) { pitch -= 1f; kbActive = true; } // нос вверх
                if (kb.leftArrowKey.isPressed || kb.qKey.isPressed) { yaw -= 1f; kbActive = true; }
                if (kb.rightArrowKey.isPressed || kb.eKey.isPressed) { yaw += 1f; kbActive = true; }
                if (kb.zKey.isPressed) { str -= 1f; kbActive = true; }
                if (kb.xKey.isPressed) { str += 1f; kbActive = true; }
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                var l = gp.leftStick.ReadValue();
                var r = gp.rightStick.ReadValue();
                if (l.sqrMagnitude > 0.01f || r.sqrMagnitude > 0.01f)
                {
                    roll += l.x; pitch += l.y; yaw += r.x;
                    kbActive = true;
                }
                float gpThr = gp.rightTrigger.ReadValue();
                float gpBrk = gp.leftTrigger.ReadValue();
                if (gpThr > 0.05f) { thr = Mathf.Max(thr, gpThr); kbActive = true; }
                if (gpBrk > 0.05f) { brk = Mathf.Max(brk, gpBrk); kbActive = true; }
                if (gp.leftShoulder.isPressed) { str -= 1f; kbActive = true; }
                if (gp.rightShoulder.isPressed) { str += 1f; kbActive = true; }
                if (gp.buttonSouth.isPressed) { boost = true; kbActive = true; }
            }

            if (!_external)
            {
                Boost = boost;
                Pitch = Mathf.Clamp(pitch, -1f, 1f);
                Yaw = Mathf.Clamp(yaw, -1f, 1f);
                Roll = Mathf.Clamp(roll, -1f, 1f);
                Throttle = Mathf.Clamp01(thr);
                Brake = Mathf.Clamp01(brk);
                Strafe = Mathf.Clamp(str, -1f, 1f);
            }
            else if (kbActive)
            {
                // Клавиатура имеет приоритет при нажатии клавиш; один только Shift не затирает газ руля/педалей
                if (Mathf.Abs(pitch) > 0.01f) Pitch = Mathf.Clamp(pitch, -1f, 1f);
                if (Mathf.Abs(yaw) > 0.01f) Yaw = Mathf.Clamp(yaw, -1f, 1f);
                if (Mathf.Abs(roll) > 0.01f) Roll = Mathf.Clamp(roll, -1f, 1f);
                if (thr > 0.01f) Throttle = thr;
                if (brk > 0.01f) Brake = brk;
                if (Mathf.Abs(str) > 0.01f) Strafe = str;
                if (boost) Boost = true;
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            // Повороты: отклик по каждой оси в базисе корабля (_right, _up, -_fwd),
            // без ошибочного обнуления Z/X в координатах модели (где _up у FBX направлен по -Z).
            var wLocal = transform.InverseTransformDirection(_rb.angularVelocity);
            float curPitch = Vector3.Dot(wLocal, _right);
            float curYaw = Vector3.Dot(wLocal, _up);
            float curRoll = Vector3.Dot(wLocal, -_fwd);

            float tgtPitch = Pitch * pitchRate * Mathf.Deg2Rad;
            float tgtYaw = Yaw * yawRate * Mathf.Deg2Rad;
            float tgtRoll = Roll * rollRate * Mathf.Deg2Rad;

            float respPitch = Mathf.Abs(Pitch) > 0.01f ? angularResponse : releaseDamping;
            float respYaw = Mathf.Abs(Yaw) > 0.01f ? angularResponse : releaseDamping;
            float respRoll = Mathf.Abs(Roll) > 0.01f ? angularResponse : releaseDamping;

            curPitch = Mathf.Lerp(curPitch, tgtPitch, 1f - Mathf.Exp(-respPitch * dt));
            curYaw = Mathf.Lerp(curYaw, tgtYaw, 1f - Mathf.Exp(-respYaw * dt));
            curRoll = Mathf.Lerp(curRoll, tgtRoll, 1f - Mathf.Exp(-respRoll * dt));

            var nextLocal = _right * curPitch + _up * curYaw - _fwd * curRoll;
            _rb.angularVelocity = transform.TransformDirection(nextLocal);

            // Тяга, стрейф, тормоз
            var fwdW = ForwardWorld;
            float driveThrottle = EffectiveThrottle;
            _rb.AddForce(fwdW * (driveThrottle * maxThrust * (Boost ? boostThrustMul : 1f)) + RightWorld * (Strafe * strafeThrust), ForceMode.Acceleration);
            var v = _rb.linearVelocity;
            if (Brake > 0f) v = Vector3.MoveTowards(v, Vector3.zero, Brake * brakeDecel * dt);

            // Помощь в полёте: боковая составляющая скорости гасится, корабль «следует за носом»
            var along = Vector3.Dot(v, fwdW) * fwdW;
            v = along + (v - along) * Mathf.Exp(-flightAssist * dt);
            float vmax = MaxSpeedNow;
            if (v.magnitude > vmax) v = Vector3.MoveTowards(v, v.normalized * vmax, brakeDecel * 0.5f * dt);   // после форсажа сбрасывает плавно
            _rb.linearVelocity = v;

            // Данные для платформы (шаг 3)
            var acc = (v - _prevVel) / dt;
            _prevVel = v;
            var accL = transform.InverseTransformDirection(acc);
            LocalAcceleration = new Vector3(Vector3.Dot(accL, _right), Vector3.Dot(accL, _up), Vector3.Dot(accL, _fwd));
            var wL = transform.InverseTransformDirection(_rb.angularVelocity) * Mathf.Rad2Deg;
            LocalAngularVelocity = new Vector3(Vector3.Dot(wL, _right), Vector3.Dot(wL, _up), -Vector3.Dot(wL, _fwd));   // z > 0 — крен вправо
        }
    }
}
