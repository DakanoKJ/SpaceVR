using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace SpaceVR
{
    /// <summary>
    /// Keeps the XR Origin at the cockpit eye point without inheriting the ship
    /// prefab's model scale. Compensates for Floor-origin HMD height and seated
    /// head offset so VR recentering always places the pilot's eyes inside the
    /// cockpit at PILOT_EyePoint (never on the roof of the ship).
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CockpitXROriginFollower : MonoBehaviour
    {
        public static CockpitXROriginFollower Instance { get; private set; }

        public ShipFlightController ship;
        public Transform eyePoint;

        public Vector3 HeadPosOffset => _headPosOffset;
        public float HeadYawOffset => _headYawOffset;

        private Camera _xrCam;
        private Vector3 _headPosOffset;
        private float _headYawOffset;
        private bool _hasAutoRecentered;
        private int _pendingRecenterFrames;
        private readonly List<XRInputSubsystem> _subsystems = new List<XRInputSubsystem>();

        private void Awake()
        {
            Instance = this;
            _xrCam = GetComponentInChildren<Camera>(true);
        }

        private void OnEnable()
        {
            Instance = this;
            if (_xrCam == null) _xrCam = GetComponentInChildren<Camera>(true);
            SubscribeXRSubsystems();
        }

        private void OnDisable()
        {
            UnsubscribeXRSubsystems();
            if (Instance == this) Instance = null;
        }

        private void SubscribeXRSubsystems()
        {
            UnsubscribeXRSubsystems();
            SubsystemManager.GetSubsystems(_subsystems);
            for (int i = 0; i < _subsystems.Count; i++)
            {
                if (_subsystems[i] != null)
                    _subsystems[i].trackingOriginUpdated += OnTrackingOriginUpdated;
            }
        }

        private void UnsubscribeXRSubsystems()
        {
            for (int i = 0; i < _subsystems.Count; i++)
            {
                if (_subsystems[i] != null)
                    _subsystems[i].trackingOriginUpdated -= OnTrackingOriginUpdated;
            }
            _subsystems.Clear();
        }

        private void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
        {
            // При системной центровке шлема (Quest/SteamVR/Pico) компенсируем
            // высоту пола (Floor origin) в течение ближайших кадров.
            _pendingRecenterFrames = Mathf.Max(_pendingRecenterFrames, 2);
        }

        /// <summary>
        /// Запоминает текущее локальное смещение HMD (включая высоту пола Y и угол рыскания)
        /// и совмещает глаза пилота точно с PILOT_EyePoint по курсу корабля.
        /// </summary>
        public void Recenter(bool deferFrames = false)
        {
            if (deferFrames)
                _pendingRecenterFrames = Mathf.Max(_pendingRecenterFrames, 2);

            if (_xrCam == null) _xrCam = GetComponentInChildren<Camera>(true);
            if (_xrCam != null)
            {
                transform.localScale = Vector3.one;
                Vector3 camLocalPos = transform.InverseTransformPoint(_xrCam.transform.position);
                Quaternion camLocalRot = Quaternion.Inverse(transform.rotation) * _xrCam.transform.rotation;
                Vector3 localFwd = camLocalRot * Vector3.forward;
                localFwd.y = 0f;
                float localYaw = localFwd.sqrMagnitude > 1e-4f
                    ? Mathf.Atan2(localFwd.x, localFwd.z) * Mathf.Rad2Deg
                    : 0f;

                _headPosOffset = camLocalPos;
                _headYawOffset = localYaw;
                _hasAutoRecentered = true;
            }

            ApplyOriginPose();
        }

        private void LateUpdate()
        {
            if (ship == null || eyePoint == null) return;
            if (_xrCam == null) _xrCam = GetComponentInChildren<Camera>(true);

            // Автоматическая разовая центровка при появлении реального XR-трекинга
            // (убирает спавн «на крыше», если OpenXR стартует в Floor-режиме).
            if (!_hasAutoRecentered && _xrCam != null)
            {
                transform.localScale = Vector3.one;
                Vector3 camLocalPos = transform.InverseTransformPoint(_xrCam.transform.position);
                if (camLocalPos.sqrMagnitude > 0.0025f)
                {
                    Recenter(false);
                    return;
                }
            }

            if (_pendingRecenterFrames > 0)
            {
                _pendingRecenterFrames--;
                Recenter(false);
                return;
            }

            ApplyOriginPose();
        }

        private void ApplyOriginPose()
        {
            if (ship == null || eyePoint == null) return;

            Quaternion shipRot = Quaternion.LookRotation(ship.ForwardWorld, ship.UpWorld);
            Quaternion originRot = shipRot * Quaternion.AngleAxis(-_headYawOffset, Vector3.up);
            Vector3 originPos = eyePoint.position - originRot * _headPosOffset;

            // Лёгкая комфортная VR-микротряска кабины во время работы форсажа
            if (ship.Boost && ship.EffectiveThrottle > 0.1f && !GameMenuManager.IsMenuBlockingFlight)
            {
                float t = Time.time;
                float rx = (Mathf.PerlinNoise(t * 26f, 0.13f) - 0.5f) * 2f;
                float ry = (Mathf.PerlinNoise(0.71f, t * 29f) - 0.5f) * 2f;
                originPos += (ship.RightWorld * rx + ship.UpWorld * ry) * 0.004f;
            }

            transform.SetPositionAndRotation(originPos, originRot);
            transform.localScale = Vector3.one;
        }
    }
}
