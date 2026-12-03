#if ENABLE_INPUT_SYSTEM
using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace SpaceVR
{
/// <summary>
/// Калибровка виртуальной кабины под реальный стенд (руль, педали, шифтер) с помощью VR-контроллера.
/// Пилот по очереди касается контроллером реальных органов управления, скрипт сдвигает виртуальные.
///
/// Шаги:
///   1. Обод руля слева (9 часов)  — курок.
///   2. Обод руля справа (3 часа)  — курок. Кабина целиком сдвигается и поворачивается по рулю.
///   3. Центр педали тормоза       — курок. Блок педалей сдвигается.
///   4. Набалдашник шифтера        — курок. Шифтер сдвигается. Результат сохраняется.
///
/// XR Origin остаётся отдельным корневым объектом с масштабом 1 и следует за
/// точкой глаз корабля; калибровку делать при платформе в нейтрали (0°).
/// </summary>
public class CockpitCalibrator : MonoBehaviour
{
    [Header("Кабина (Cockpit.fbx)")]
    [SerializeField] private Transform cockpitRoot; // Cockpit_Root
    [SerializeField] private Transform wheel;       // CTRL_Wheel
    [SerializeField] private Transform clutch;      // CTRL_Clutch
    [SerializeField] private Transform brake;       // CTRL_Brake
    [SerializeField] private Transform throttle;    // CTRL_Throttle
    [SerializeField] private Transform shifter;     // CTRL_Shifter

    [Header("VR-контроллер")]
    [SerializeField] private Transform controller;
    [Tooltip("Смещение точки касания относительно центра контроллера, в его локальных осях.")]
    [SerializeField] private Vector3 tipOffset = Vector3.zero;
    [SerializeField] private InputActionReference captureAction; // курок: зафиксировать точку
    [SerializeField] private InputActionReference startAction;   // кнопка: начать / начать заново

    [Header("Прочее")]
    [SerializeField] private bool loadOnStart = true;
    public UnityEvent<string> onMessage; // подключите к тексту на экране SCR_Main

    private const string PrefsKey = "CockpitCalibration_v1";

    [Serializable]
    private class Data
    {
        public Vector3 rootPos;
        public Quaternion rootRot;
        public Vector3 pedalOffset;
        public Vector3 shifterOffset;
    }

    private enum Step { Idle, WheelLeft, WheelRight, Brake, Shifter }

    private Step _step = Step.Idle;
    private Vector3 _wheelLeft;
    private Vector3 _clutch0, _brake0, _throttle0, _shifter0; // исходные localPosition
    private Vector3 _pedalOffset, _shifterOffset;
    private Vector3 _rootPos0;
    private Quaternion _rootRot0;

    private Vector3 Tip => controller.TransformPoint(tipOffset);
    private Vector3 Up => cockpitRoot.parent ? cockpitRoot.parent.up : Vector3.up;

    private void Awake()
    {
        _clutch0 = clutch.localPosition;
        _brake0 = brake.localPosition;
        _throttle0 = throttle.localPosition;
        _shifter0 = shifter.localPosition;
        _rootPos0 = cockpitRoot.localPosition;
        _rootRot0 = cockpitRoot.localRotation;

        if (loadOnStart) Load();
    }

    private void OnEnable()
    {
        captureAction.action.Enable();
        startAction.action.Enable();
        captureAction.action.performed += OnCapture;
        startAction.action.performed += OnStart;
    }

    private void OnDisable()
    {
        captureAction.action.performed -= OnCapture;
        startAction.action.performed -= OnStart;
    }

    private void OnStart(InputAction.CallbackContext _)
    {
        _step = Step.WheelLeft;
        Say("Калибровка 1/4: прижмите контроллер к ободу руля СЛЕВА (9 часов) и нажмите курок.");
    }

    private void OnCapture(InputAction.CallbackContext _)
    {
        switch (_step)
        {
            case Step.WheelLeft:
                _wheelLeft = Tip;
                _step = Step.WheelRight;
                Say("2/4: прижмите контроллер к ободу руля СПРАВА (3 часа) так же и нажмите курок.");
                break;

            case Step.WheelRight:
                AlignToWheel(_wheelLeft, Tip);
                _step = Step.Brake;
                Say("3/4: поставьте контроллер на центр педали ТОРМОЗА и нажмите курок.");
                break;

            case Step.Brake:
                var padCenter = BoundsCenter(brake);
                _pedalOffset += cockpitRoot.InverseTransformVector(Tip - padCenter);
                ApplyOffsets();
                _step = Step.Shifter;
                Say("4/4: коснитесь контроллером набалдашника ШИФТЕРА и нажмите курок.");
                break;

            case Step.Shifter:
                var knob = shifter.Find("SHIFTER_Knob");
                var knobCenter = knob ? BoundsCenter(knob) : BoundsCenter(shifter);
                _shifterOffset += cockpitRoot.InverseTransformVector(Tip - knobCenter);
                ApplyOffsets();
                Save();
                _step = Step.Idle;
                Say("Готово. Калибровка сохранена.");
                break;
        }
    }

    /// <summary>Совмещает виртуальный руль с реальным по двум точкам обода.</summary>
    private void AlignToWheel(Vector3 left, Vector3 right)
    {
        var up = Up;
        var measuredCenter = (left + right) * 0.5f; // симметричная ошибка касания взаимно гасится
        var measuredRight = Vector3.ProjectOnPlane(right - left, up);

        // «Вправо» модели — от сцепления к газу (сцепление слева, газ справа)
        var modelRight = Vector3.ProjectOnPlane(cockpitRoot.TransformDirection(_throttle0 - _clutch0), up);

        var yaw = Vector3.SignedAngle(modelRight, measuredRight, up);
        cockpitRoot.rotation = Quaternion.AngleAxis(yaw, up) * cockpitRoot.rotation;
        cockpitRoot.position += measuredCenter - wheel.position;

        var width = measuredRight.magnitude;
        if (width < 0.2f || width > 0.45f)
            Say($"Внимание: расстояние между точками {width:F2} м, ожидалось ~0.28–0.35. Повторите калибровку.");
    }

    private void ApplyOffsets()
    {
        clutch.localPosition = _clutch0 + _pedalOffset;
        brake.localPosition = _brake0 + _pedalOffset;
        throttle.localPosition = _throttle0 + _pedalOffset;
        shifter.localPosition = _shifter0 + _shifterOffset;
    }

    private static Vector3 BoundsCenter(Transform t)
    {
        var renderers = t.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return t.position;
        var b = renderers[0].bounds;
        for (var i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b.center;
    }

    private void Save()
    {
        var d = new Data
        {
            rootPos = cockpitRoot.localPosition,
            rootRot = cockpitRoot.localRotation,
            pedalOffset = _pedalOffset,
            shifterOffset = _shifterOffset
        };
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }

    private void Load()
    {
        if (!PlayerPrefs.HasKey(PrefsKey)) return;
        var d = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(PrefsKey));
        cockpitRoot.localPosition = d.rootPos;
        cockpitRoot.localRotation = d.rootRot;
        _pedalOffset = d.pedalOffset;
        _shifterOffset = d.shifterOffset;
        ApplyOffsets();
        Say("Калибровка загружена.");
    }

    [ContextMenu("Сбросить калибровку")]
    public void ResetCalibration()
    {
        PlayerPrefs.DeleteKey(PrefsKey);
        cockpitRoot.localPosition = _rootPos0;
        cockpitRoot.localRotation = _rootRot0;
        _pedalOffset = _shifterOffset = Vector3.zero;
        ApplyOffsets();
        _step = Step.Idle;
        Say("Калибровка сброшена.");
    }

    private void Say(string msg)
    {
        Debug.Log($"[Cockpit] {msg}");
        onMessage?.Invoke(msg);
    }
}
}

#endif
