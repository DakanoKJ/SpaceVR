using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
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

        private TrackedPoseDriver _trackedPose;

        private void Awake()
        {
            _trackedPose = GetComponent<TrackedPoseDriver>();
            ApplyDesktopMode();
        }

        private void ApplyDesktopMode()
        {
            if (IsHeadsetTracking()) return;
            // A standalone build can contain an XR Origin even when no HMD is connected.
            // Its TrackedPoseDriver then leaves the camera at the rig origin instead of
            // at the cockpit eye point. Disable tracking and keep the camera at the rig.
            if (_trackedPose != null) _trackedPose.enabled = false;
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            if (transform.parent != null)
            {
                transform.parent.localPosition = Vector3.zero;
                transform.parent.localRotation = Quaternion.identity;
            }
        }

        private void LateUpdate()
        {
            if (IsHeadsetTracking())
            {
                if (_trackedPose != null) _trackedPose.enabled = true;
                return;
            }
            ApplyDesktopMode();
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

        private static bool IsHeadsetTracking()
        {
            if (!XRSettings.isDeviceActive) return false;

            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid) return false;

            // XRSettings can report an active runtime while the headset itself is
            // disconnected or not tracked. In that case use the desktop camera.
            if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool isTracked))
                return isTracked;

            return (head.characteristics & InputDeviceCharacteristics.HeadMounted) != 0;
        }
    }
}
