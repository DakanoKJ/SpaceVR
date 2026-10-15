using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace SpaceVR
{
    /// <summary>
    /// Если шлем не подключён — обзор мышью (зажать правую кнопку). Со шлемом скрипт ничего не делает.
    /// </summary>
    public class DesktopFallbackLook : MonoBehaviour
    {
        public float sensitivity = 0.15f;
        private float _yaw, _pitch;
        /// <summary>Наклон взгляда вниз, град (для автотеста и скриншотов).</summary>
        public float LookPitch { get => _pitch; set => _pitch = value; }

        private void LateUpdate()
        {
            if (XRSettings.isDeviceActive) return;
            var m = Mouse.current;
            if (m != null && m.rightButton.isPressed)
            {
                var d = m.delta.ReadValue();
                _yaw = Mathf.Clamp(_yaw + d.x * sensitivity, -150f, 150f);
                _pitch = Mathf.Clamp(_pitch - d.y * sensitivity, -80f, 80f);
            }
            transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.localPosition = Vector3.zero;   // без шлема голова — в точке глаз
        }
    }
}
