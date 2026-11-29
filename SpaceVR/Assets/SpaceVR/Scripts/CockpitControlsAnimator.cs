using System.Collections.Generic;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Двигает виртуальные руль, педали, шифтер и кнопки в кабине так же, как настоящие на руле MOZA.
    /// Без руля — повторяет ввод с клавиатуры (руль поворачивается при крене, педали — при газе/тормозе).
    /// </summary>
    public class CockpitControlsAnimator : MonoBehaviour
    {
        public ShipFlightController ship;
        public MozaShipInput wheelInput;
        public ThrustMasterInput thrustmasterInput;

        [Header("Штурвал Thrustmaster")]
        [Tooltip("Угол наклона тангажа (вперед/назад), град")] public float stickPitchAngle = 18f;
        [Tooltip("Угол наклона крена (влево/вправо), град")] public float stickRollAngle = 18f;
        [Tooltip("Угол твиста рукоятки (рыскание), град")] public float stickYawAngle = 12f;

        [Header("Настройки анимации")]
        [Tooltip("Угол руля при полном крене с клавиатуры, град")] public float keyboardWheelDegrees = 90f;
        [Tooltip("Ход педали, град")] public float pedalTravel = 18f;
        [Tooltip("Наклон рычага шифтера, град")] public float shifterTilt = 12f;
        [Tooltip("Ход кнопки, м")] public float buttonTravel = 0.0025f;
        [Tooltip("Плавность движения")] public float smoothing = 18f;
        [Tooltip("Ось руля в локальных осях CTRL_Wheel (заполняет сборщик сцены). Ноль — вычислить при старте.")]
        public Vector3 wheelNormalLocal;

        [Header("Оптимизация")]
        [Tooltip("Мелкие детали кабины с максимальным размером до этого значения не отбрасывают тени, м. 0 — не менять.")]
        public float smallShadowMaxSize = 0.12f;

        private Transform _wheel, _shifter, _dial, _stick, _trigger;
        private Quaternion _wheelRot0, _shifterRot0, _dialRot0, _stickRot0, _triggerRot0;
        private Vector3 _wheelAxisP, _shifterRightP, _shifterFwdP, _wheelNormalLocal;
        private Vector3 _stickRightP, _stickFwdP, _stickUpP;
        private float _stickPitchCur, _stickRollCur, _stickYawCur;
        private readonly List<(Transform t, Quaternion r0, Vector3 axisP, System.Func<float> value)> _pedals = new List<(Transform, Quaternion, Vector3, System.Func<float>)>();
        private readonly Dictionary<string, (Transform t, Vector3 p0)> _buttons = new Dictionary<string, (Transform, Vector3)>();
        private float _wheelAngle, _dialAngle;
        private Vector2 _shift;
        private readonly Dictionary<Transform, float> _pedalAngles = new Dictionary<Transform, float>();

        public float WheelAngle => _wheelAngle;

        private void Start()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (wheelInput == null) wheelInput = GetComponentInParent<MozaShipInput>();
            if (thrustmasterInput == null) thrustmasterInput = GetComponentInParent<ThrustMasterInput>();
            if (thrustmasterInput == null) thrustmasterInput = FindAnyObjectByType<ThrustMasterInput>();
            if (ship == null) { enabled = false; return; }
            var root = ship.transform;
            var eye = FindDeep(root, "PILOT_EyePoint");

            _wheel = FindDeep(root, "CTRL_Wheel");
            if (_wheel != null)
            {
                _wheelRot0 = _wheel.localRotation;
                var n = wheelNormalLocal.sqrMagnitude > 1e-6f ? _wheel.TransformDirection(wheelNormalLocal).normalized : WheelNormal(_wheel, eye);
                _wheelAxisP = _wheel.parent.InverseTransformDirection(n);
                _wheelNormalLocal = _wheel.InverseTransformDirection(n);
                foreach (var name in new[] { "BTN_South", "BTN_North", "BTN_East", "BTN_West", "BTN_LeftShift", "BTN_RightShift",
                                             "BTN_LeftBumper", "BTN_RightBumper", "BTN_Plus", "BTN_Minus", "BTN_Return",
                                             "BTN_Share", "BTN_Options", "BTN_Home", "HAT_DPad" })
                {
                    var b = FindDeep(_wheel, name);
                    if (b != null) _buttons[name] = (b, b.localPosition);
                }
                _dial = FindDeep(_wheel, "DIAL_Rotary");
                if (_dial != null) _dialRot0 = _dial.localRotation;
            }

            // Штурвал Thrustmaster: ориентация осей в пространстве родителя
            _stick = FindDeep(root, "CTRL_Thrustmaster");
            if (_stick != null)
            {
                _stickRot0 = _stick.localRotation;
                _stickRightP = _stick.parent.InverseTransformDirection(ship.RightWorld);
                _stickFwdP = _stick.parent.InverseTransformDirection(ship.ForwardWorld);
                _stickUpP = _stick.parent.InverseTransformDirection(ship.UpWorld);
                _trigger = FindDeep(_stick, "TM_Trigger");
                if (_trigger != null) _triggerRot0 = _trigger.localRotation;
            }

            var right = ship.RightWorld;
            AddPedal(root, "CTRL_Throttle", right, () => wheelInput != null && wheelInput.Active ? wheelInput.ThrottlePedal : ship.Throttle);
            AddPedal(root, "CTRL_Brake", right, () => wheelInput != null && wheelInput.Active ? wheelInput.BrakePedal : ship.Brake);
            AddPedal(root, "CTRL_Clutch", right, () => wheelInput != null && wheelInput.Active ? wheelInput.ClutchPedal : 0f);

            _shifter = FindDeep(root, "CTRL_Shifter");
            if (_shifter != null)
            {
                _shifterRot0 = _shifter.localRotation;
                _shifterRightP = _shifter.parent.InverseTransformDirection(right);
                _shifterFwdP = _shifter.parent.InverseTransformDirection(ship.ForwardWorld);
            }

            DisableSmallDetailShadows(root);
            UpgradeControlsVisuals();
        }

        private void DisableSmallDetailShadows(Transform root)
        {
            if (smallShadowMaxSize <= 0f) return;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Vector3 size = r.bounds.size;
                float maxSize = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                if (maxSize <= smallShadowMaxSize)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void AddPedal(Transform root, string name, Vector3 rightWorld, System.Func<float> value)
        {
            var p = FindDeep(root, name);
            if (p == null) return;
            _pedals.Add((p, p.localRotation, p.parent.InverseTransformDirection(rightWorld), value));
            _pedalAngles[p] = 0f;
        }

        private void LateUpdate()
        {
            float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            bool wheelMode = wheelInput != null && wheelInput.Active;

            // Руль: положение настоящего руля (реальный угол) или крен с клавиатуры
            float target = wheelMode ? wheelInput.WheelAngleDegrees : ship.Roll * keyboardWheelDegrees;
            _wheelAngle = wheelMode ? target : Mathf.Lerp(_wheelAngle, target, k);
            if (_wheel != null) _wheel.localRotation = Quaternion.AngleAxis(_wheelAngle, _wheelAxisP) * _wheelRot0;

            // Штурвал Thrustmaster: двигается ТОЛЬКО при его использовании и строго по своим осям
            if (_stick != null)
            {
                float targetStickPitch = 0f;
                float targetStickRoll = 0f;
                float targetStickYaw = 0f;
                bool triggerPressed = false;

                if (thrustmasterInput != null && thrustmasterInput.Active)
                {
                    // Проверяем использование: либо Thrustmaster выбран как активный девайс,
                    // либо есть реальное отклонение стика / нажатие кнопок на нем
                    bool beingUsed = (InputManager.GetCurrentDevice() == "THRUSTMASTER") ||
                                     Mathf.Abs(thrustmasterInput.pitch) > 0.02f ||
                                     Mathf.Abs(thrustmasterInput.roll) > 0.02f ||
                                     Mathf.Abs(thrustmasterInput.yaw) > 0.02f ||
                                     thrustmasterInput.Boost;

                    if (beingUsed)
                    {
                        // Отклонение вперед (pitch > 0) -> нос вниз -> штурвал наклоняется вперед
                        // Отклонение назад/на себя (pitch < 0) -> нос вверх -> штурвал наклоняется на пилота
                        targetStickPitch = thrustmasterInput.pitch * stickPitchAngle;

                        // Отклонение вправо (roll > 0) -> крен вправо -> штурвал наклоняется вправо
                        // Отклонение влево (roll < 0) -> крен влево -> штурвал наклоняется влево
                        targetStickRoll = -thrustmasterInput.roll * stickRollAngle;

                        // Твист вправо (yaw > 0) -> разворот вправо -> ручка поворачивается вправо
                        // Твист влево (yaw < 0) -> разворот влево -> ручка поворачивается влево
                        targetStickYaw = thrustmasterInput.yaw * stickYawAngle;

                        triggerPressed = thrustmasterInput.Boost;
                    }
                }

                _stickPitchCur = Mathf.Lerp(_stickPitchCur, targetStickPitch, k);
                _stickRollCur = Mathf.Lerp(_stickRollCur, targetStickRoll, k);
                _stickYawCur = Mathf.Lerp(_stickYawCur, targetStickYaw, k);

                _stick.localRotation = Quaternion.AngleAxis(_stickPitchCur, _stickRightP)
                                     * Quaternion.AngleAxis(_stickRollCur, _stickFwdP)
                                     * Quaternion.AngleAxis(_stickYawCur, _stickUpP)
                                     * _stickRot0;

                if (_trigger != null)
                {
                    float targetTrigger = triggerPressed ? 12f : 0f;
                    _trigger.localRotation = Quaternion.AngleAxis(targetTrigger, _stickRightP) * _triggerRot0;
                }
            }

            // Педали: верх площадки уходит вперёд
            foreach (var p in _pedals)
            {
                float a = Mathf.Lerp(_pedalAngles[p.t], p.value() * pedalTravel, k);
                _pedalAngles[p.t] = a;
                p.t.localRotation = Quaternion.AngleAxis(a, p.axisP) * p.r0;
            }

            // Шифтер: H-схема (1 3 5 сверху, 2 4 6 снизу, 7 — задняя)
            if (_shifter != null)
            {
                Vector2 g = Vector2.zero;
                if (wheelMode)
                {
                    switch (wheelInput.Gear)
                    {
                        case 1: g = new Vector2(-1, 1); break;
                        case 2: g = new Vector2(-1, -1); break;
                        case 3: g = new Vector2(0, 1); break;
                        case 4: g = new Vector2(0, -1); break;
                        case 5: g = new Vector2(1, 1); break;
                        case 6: g = new Vector2(1, -1); break;
                        case 7: g = new Vector2(1.4f, -1); break;
                    }
                }
                _shift = Vector2.Lerp(_shift, g, k);
                _shifter.localRotation = Quaternion.AngleAxis(_shift.y * shifterTilt, _shifterRightP)
                                         * Quaternion.AngleAxis(-_shift.x * shifterTilt, _shifterFwdP) * _shifterRot0;
            }

            // Кнопки руля утапливаются, крутилка поворачивается
            foreach (var kv in _buttons)
            {
                bool on = wheelMode && wheelInput.IsPressed(kv.Key);
                kv.Value.t.localPosition = kv.Value.p0 - (on ? _wheelNormalLocal * buttonTravel : Vector3.zero);
            }
            if (_dial != null && wheelMode)
            {
                _dialAngle = Mathf.Lerp(_dialAngle, wheelInput.DialSteps * 30f, k);
                _dial.localRotation = Quaternion.AngleAxis(_dialAngle, _dial.parent.InverseTransformDirection(_wheel.TransformDirection(_wheelNormalLocal))) * _dialRot0;
            }
        }

        /// <summary>Ось руля = нормаль плоскости обода, направленная к пилоту.</summary>
        public static Vector3 WheelNormal(Transform wheel, Transform eye)
        {
            var rim = FindDeep(wheel, "WHEEL_Rim");
            var mf = rim != null ? rim.GetComponent<MeshFilter>() : null;
            var c = wheel.position;
            Vector3 n = eye != null ? (eye.position - c).normalized : wheel.forward;   // запасной вариант: ось смотрит на пилота
            if (mf != null && mf.sharedMesh != null && (mf.sharedMesh.isReadable || !Application.isPlaying))
            {
                var v = mf.sharedMesh.vertices;
                Vector3 a = c; float best = -1;
                foreach (var p in v) { var w = rim.TransformPoint(p); float d = (w - c).sqrMagnitude; if (d > best) { best = d; a = w; } }
                Vector3 b = c; best = -1;
                foreach (var p in v) { var w = rim.TransformPoint(p); float d = Vector3.Cross(a - c, w - c).sqrMagnitude; if (d > best) { best = d; b = w; } }
                var cr = Vector3.Cross(a - c, b - c);
                if (cr.sqrMagnitude > 1e-8f) n = cr.normalized;
            }
            if (eye != null && Vector3.Dot(n, eye.position - c) < 0f) n = -n;
            return n;
        }

        private void UpgradeControlsVisuals()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;

            Material MakeMat(Color col, float met, float smo, string texBase, string texNorm, Vector2 tile, Color? emit = null)
            {
                var mat = new Material(shader);
                mat.color = col;
                mat.SetColor("_BaseColor", col);
                mat.SetFloat("_Metallic", met);
                mat.SetFloat("_Smoothness", smo);

                if (!string.IsNullOrEmpty(texBase))
                {
                    var tb = Resources.Load<Texture2D>("SpaceVR/Textures/" + texBase);
                    if (tb != null)
                    {
                        mat.mainTexture = tb;
                        mat.SetTexture("_BaseMap", tb);
                        mat.mainTextureScale = tile;
                        mat.SetTextureScale("_BaseMap", tile);
                    }
                }
                if (!string.IsNullOrEmpty(texNorm))
                {
                    var tn = Resources.Load<Texture2D>("SpaceVR/Textures/" + texNorm);
                    if (tn != null)
                    {
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetTexture("_BumpMap", tn);
                        mat.SetFloat("_BumpScale", 0.75f);
                        mat.SetTextureScale("_BumpMap", tile);
                    }
                }
                if (emit.HasValue)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emit.Value);
                }
                return mat;
            }

            var matCarbon = MakeMat(new Color(0.28f, 0.30f, 0.34f), 0.25f, 0.62f, "TEX_Carbon_Albedo", "TEX_Carbon_Normal", new Vector2(10f, 10f));
            var matGrip = MakeMat(new Color(0.32f, 0.33f, 0.35f), 0.0f, 0.22f, "TEX_Grip_Albedo", "TEX_Grip_Normal", new Vector2(14f, 14f));
            var matTitanium = MakeMat(new Color(0.45f, 0.48f, 0.53f), 0.88f, 0.68f, "TEX_Brushed_Albedo", "TEX_Brushed_Normal", new Vector2(6f, 6f));
            var matGunmetal = MakeMat(new Color(0.065f, 0.07f, 0.08f), 0.72f, 0.42f, null, null, Vector2.one);
            var matRubber = MakeMat(new Color(0.03f, 0.03f, 0.035f), 0.0f, 0.16f, null, null, Vector2.one);
            var matButton = MakeMat(new Color(0.045f, 0.05f, 0.06f), 0.15f, 0.35f, null, null, Vector2.one);
            var matGlass = MakeMat(new Color(0.01f, 0.02f, 0.03f), 0.1f, 0.90f, null, null, Vector2.one);

            // Сдержанная подсветка вместо яркого мультяшного свечения
            var matLedCyan = MakeMat(new Color(0.06f, 0.18f, 0.22f), 0.1f, 0.7f, null, null, Vector2.one, new Color(0.10f, 0.48f, 0.62f));
            var matLedAmber = MakeMat(new Color(0.22f, 0.14f, 0.04f), 0.1f, 0.7f, null, null, Vector2.one, new Color(0.55f, 0.32f, 0.06f));
            var matLedGreen = MakeMat(new Color(0.05f, 0.20f, 0.10f), 0.1f, 0.7f, null, null, Vector2.one, new Color(0.10f, 0.48f, 0.22f));

            if (_wheel != null)
            {
                foreach (var r in _wheel.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.gameObject.name;
                    if (n == "WHEEL_Rim" || n.StartsWith("WZ_Grip")) r.sharedMaterial = matGrip;
                    else if (n.StartsWith("WZ_Seam")) r.sharedMaterial = matGunmetal;
                    else if (n.Contains("Carbon") || n.StartsWith("WHEEL_Plate") || n == "WHEEL_Hub" || n == "WZ_HubInner") r.sharedMaterial = matCarbon;
                    else if (n.StartsWith("WHEEL_Strut") || n.Contains("Shift") || n.StartsWith("WZ_Paddle_L") || n.StartsWith("WZ_Paddle_R") || n == "WZ_HubBezel" || n == "DIAL_Rotary") r.sharedMaterial = matTitanium;
                    else if (n == "WZ_Display") r.sharedMaterial = matGlass;
                    else if (n.Contains("Glow") || n.Contains("Accent") || n.Contains("DisplayBar") || n.Contains("Mark")) r.sharedMaterial = n.Contains("TopMarker") ? matLedAmber : matLedCyan;
                    else if (n.StartsWith("BTN_") || n == "HAT_DPad") r.sharedMaterial = matButton;
                    else if (n.Contains("Edge") || n.Contains("Frame")) r.sharedMaterial = matGunmetal;
                }
            }

            if (_stick != null)
            {
                foreach (var r in _stick.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.gameObject.name;
                    if (n == "TM_Grip" || n == "TM_Grip_Cap") r.sharedMaterial = matGrip;
                    else if (n == "TM_Boot") r.sharedMaterial = matRubber;
                    else if (n == "TM_Shaft" || n == "TM_Trigger" || n.StartsWith("TZ_Screw") || n == "TZ_Collar" || n == "TZ_ShaftRing" || n == "TM_Connector" || n.StartsWith("TZ_ThumbWheel")) r.sharedMaterial = matTitanium;
                    else if (n.StartsWith("TZ_Rib") || n == "TZ_BaseRing" || n == "TZ_BaseLabel") r.sharedMaterial = matCarbon;
                    else if (n == "TM_Thumb_Green") r.sharedMaterial = matLedGreen;
                    else if (n == "TM_Thumb_Warn") r.sharedMaterial = matLedAmber;
                    else if (n.Contains("Glow") || n.Contains("Led") || n == "TZ_TriggerLine" || n == "TZ_TopDisplay" || n.StartsWith("TZ_TopBar")) r.sharedMaterial = matLedCyan;
                    else if (n == "TM_HatSwitch") r.sharedMaterial = matButton;
                    else if (n == "TM_Base" || n.StartsWith("TZ_Guard") || n.StartsWith("TZ_Side")) r.sharedMaterial = matGunmetal;
                }
            }
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform ch in t)
            {
                var r = FindDeep(ch, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
