using UnityEngine;

namespace SpaceVR
{
    public partial class ReactorDeliveryMission
    {
        // =========================================================================
        // НАВЕДЕНИЕ НА АНГАР, АВТОЗАХВАТ ЛУЧОМ И ПОСАДКА НА СТЕНД
        // =========================================================================

        private void UpdateDockingGuidance()
        {
            if (_hangarEntrance == null || ship == null) return;

            Vector3 localPos = _hangarEntrance.InverseTransformPoint(ship.transform.position);
            DockingLateralOffset = new Vector2(localPos.x, localPos.y).magnitude;
            float facing = Vector3.Dot(ship.ForwardWorld, _hangarEntrance.forward);
            DockingAngleError = Mathf.Acos(Mathf.Clamp(facing, -1f, 1f)) * Mathf.Rad2Deg;

            Vector3 velocity = _shipRb != null ? _shipRb.linearVelocity : ship.ForwardWorld * ship.Speed;
            DockingClosingSpeed = Vector3.Dot(velocity, _hangarEntrance.forward);
        }

        private void CheckHangarEntry()
        {
            if (_hangarEntrance == null || ship == null || !AllBeaconsCollected) return;

            Vector3 localPos = _hangarEntrance.InverseTransformPoint(ship.transform.position);
            bool inCaptureCorridor = localPos.z >= -captureDepth && localPos.z <= captureDepth * 0.65f;

            // Как в No Man's Sky: достаточно влететь в обозначенный коридор на безопасной скорости.
            if (inCaptureCorridor && DockingCaptureAllowed)
                StartDockingSequence();
        }

        private void StartDockingSequence()
        {
            if (_missionEnded || State == MissionState.DockingSequence || State == MissionState.Docked) return;

            State = MissionState.DockingSequence;
            _dockProgress = 0f;
            DockingTouchdown = false;
            DockingTurnProgress = 0f;
            _cockpitHidden = false;
            MissionStatusText = "АВТОЗАХВАТ: ВЫРАВНИВАНИЕ И ПОСАДКА";
            SetTractorBeamActive(true);
            HapticFeedbackManager.PlayTractorBeamDocking();
            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayTractorHum();
            if (PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.AddImpulse(-2.5f, 0f);
            foreach (var c in _stationColliders) if (c != null) c.enabled = false;

            ship.enabled = false;
            _dockStartLocal = _hangarEntrance.InverseTransformPoint(ship.transform.position);
            _dockStartRot = ship.transform.rotation;

            Quaternion shipBasis = Quaternion.LookRotation(ship.ForwardWorld, ship.UpWorld);
            Quaternion dockBasis = Quaternion.LookRotation(_hangarEntrance.forward, _hangarEntrance.up);
            _dockTargetRot = dockBasis * Quaternion.Inverse(shipBasis) * ship.transform.rotation;
            _dockFinalRot = Quaternion.AngleAxis(180f, _hangarEntrance.up) * _dockTargetRot;

            float centerDepth = Mathf.Clamp(_dockStartLocal.z + 34f, 26f, 44f);
            _dockCenterLocal = new Vector3(0f, 0f, centerDepth);
            _dockLandingLocal = _landingPad != null
                ? _hangarEntrance.InverseTransformPoint(_landingPad.position) + Vector3.up * 1.4f
                : new Vector3(0f, -hangarHeight * 0.5f + 2.5f, 110f);
            _dockAbovePadLocal = _dockLandingLocal + Vector3.up * 5.5f;

            if (_shipRb != null)
            {
                _shipRb.linearVelocity = Vector3.zero;
                _shipRb.angularVelocity = Vector3.zero;
                _shipRb.isKinematic = true;
                _shipRb.interpolation = RigidbodyInterpolation.None;
            }

            float travelDist = Vector3.Distance(_dockStartLocal, _dockCenterLocal)
                + Vector3.Distance(_dockCenterLocal, _dockAbovePadLocal)
                + 5.5f;
            _dockDuration = Mathf.Clamp(travelDist / 25f, 6.5f, 9f);

            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayRing();
            foreach (var r in _guidanceRenderers)
            {
                if (r != null) r.sharedMaterial = _matGreen;
            }
        }

        private void ExecuteDockingSequence()
        {
            if (!DockingTouchdown)
            {
                _dockProgress += Time.deltaTime / Mathf.Max(0.1f, _dockDuration);
                float t = Mathf.Clamp01(_dockProgress);
                Vector3 localPos;

                if (t < 0.35f)
                {
                    float alignT = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                    localPos = Vector3.Lerp(_dockStartLocal, _dockCenterLocal, alignT);
                }
                else if (t < 0.80f)
                {
                    float approachT = Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.45f);
                    localPos = Vector3.Lerp(_dockCenterLocal, _dockAbovePadLocal, approachT);
                }
                else
                {
                    float descentT = Mathf.SmoothStep(0f, 1f, (t - 0.80f) / 0.20f);
                    localPos = Vector3.Lerp(_dockAbovePadLocal, _dockLandingLocal, descentT);
                }

                float rotationT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.48f));
                Quaternion currentRot = Quaternion.Slerp(_dockStartRot, _dockTargetRot, rotationT);

                if (t >= 1f)
                {
                    DockingTouchdown = true;
                    localPos = _dockLandingLocal;
                    currentRot = _dockTargetRot;
                    MissionStatusText = "КАСАНИЕ ПОДТВЕРЖДЕНО: РАЗВОРОТ К ВЫХОДУ";
                    SetTractorBeamActive(false);
                    HapticFeedbackManager.PlayDockingTouchdown();
                    if (EngineAudio.Instance != null) EngineAudio.Instance.PlayDockingTouchdown();
                }

                // Траектория всегда локальна: сдвиг FloatingOrigin не изменяет её координаты.
                ApplyDockingPose(_hangarEntrance.TransformPoint(localPos), currentRot);
                if (!DockingTouchdown) UpdateTractorBeam();
            }
            else
            {
                DockingTurnProgress = Mathf.Clamp01(DockingTurnProgress + Time.deltaTime / 2.6f);
                float turnT = Mathf.SmoothStep(0f, 1f, DockingTurnProgress);
                Quaternion currentRot = Quaternion.Slerp(_dockTargetRot, _dockFinalRot, turnT);
                ApplyDockingPose(_hangarEntrance.TransformPoint(_dockLandingLocal), currentRot);

                // Миссия завершается только после полной остановки на круглом стенде и разворота на 180°.
                if (DockingTurnProgress >= 1f && !_dockingComplete)
                {
                    _dockingComplete = true;
                    CompleteMission(true);
                }
            }

            SetVRFadeAlpha(0f);
        }

        private void ApplyDockingPose(Vector3 position, Quaternion rotation)
        {
            if (_shipRb != null)
            {
                _shipRb.position = position;
                _shipRb.rotation = rotation;
            }
            ship.transform.SetPositionAndRotation(position, rotation);
        }

        private void RestoreShipPhysics()
        {
            if (_shipRb == null) return;
            _shipRb.isKinematic = _shipRbWasKinematic;
            _shipRb.interpolation = _shipRbInterpolation;
        }

        private void SetTractorBeamActive(bool active)
        {
            if (!active && EngineAudio.Instance != null) EngineAudio.Instance.StopTractorHum();
            if (_tractorBeamLine != null) _tractorBeamLine.gameObject.SetActive(active);
            if (_tractorBeamCore != null) _tractorBeamCore.gameObject.SetActive(active);
            if (active) UpdateTractorBeam();
            if (_tractorParticles != null)
            {
                if (active) _tractorParticles.Play();
                else _tractorParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void UpdateTractorBeam()
        {
            if (_tractorBeamLine == null || ship == null || _hangarEntrance == null) return;

            float depth = _hangarEntrance.InverseTransformPoint(ship.transform.position).z;
            Vector3 start = depth < 14f || _landingPad == null
                ? _hangarEntrance.TransformPoint(new Vector3(0f, 5f, 18f))
                : _landingPad.position + _hangarEntrance.up * 5f;
            Vector3 end = ship.transform.position + _hangarEntrance.forward * 6f + _hangarEntrance.up * 1.5f;
            if ((start - end).sqrMagnitude < 4f) start = end + _hangarEntrance.forward * 8f;

            for (int i = 0; i < _tractorBeamLine.positionCount; i++)
            {
                float t = i / (float)(_tractorBeamLine.positionCount - 1);
                float envelope = Mathf.Sin(t * Mathf.PI);
                float wave = Mathf.Sin(Time.time * 16f - t * 15f) * 0.32f * envelope;
                Vector3 point = Vector3.Lerp(start, end, t) + _hangarEntrance.right * wave;
                _tractorBeamLine.SetPosition(i, point);
                if (_tractorBeamCore != null) _tractorBeamCore.SetPosition(i, point);
            }
            _tractorBeamLine.widthMultiplier = 2.1f + Mathf.Sin(Time.time * 10f) * 0.25f;
            if (_tractorBeamCore != null) _tractorBeamCore.widthMultiplier = 0.48f;
        }

        private void SetupVRFade()
        {
            if (_vrFadeQuad != null) return;

            var cam = Camera.main;
            if (cam == null) return;

            _vrFadeQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _vrFadeQuad.name = "VR_Light_Flood_Overlay";
            var col = _vrFadeQuad.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            _vrFadeQuad.transform.SetParent(cam.transform, false);
            _vrFadeQuad.transform.localPosition = new Vector3(0f, 0f, 1.80f); // 1.80м перед камерой (позади UI канваса на 1.10м!)
            _vrFadeQuad.transform.localRotation = Quaternion.identity;
            _vrFadeQuad.transform.localScale = new Vector3(18f, 18f, 1f); // полностью перекрывает FOV обоих глаз

            var fadeBaseMat = matVrFadeAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_VR_LightFlood");
            if (fadeBaseMat != null)
            {
                _vrFadeMat = new Material(fadeBaseMat) { name = "MAT_VR_LightFlood_Inst" };
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _vrFadeMat = new Material(shader) { name = "MAT_VR_LightFlood" };
                _vrFadeMat.SetFloat("_Surface", 1f); // Transparent
                _vrFadeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _vrFadeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _vrFadeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _vrFadeMat.SetInt("_ZWrite", 0);
                _vrFadeMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual); // Нормальный ZTest (LessEqual), чтобы UI Canvas на 1.15м рендерился поверх
                _vrFadeMat.renderQueue = 2999; // До UI очереди (3000+)
            }

            var color = new Color(0.98f, 0.99f, 1f, 0f);
            _vrFadeMat.color = color;
            if (_vrFadeMat.HasProperty("_BaseColor")) _vrFadeMat.SetColor("_BaseColor", color);

            var mr = _vrFadeQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _vrFadeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _vrFadeQuad.SetActive(false);
        }

        private void SetVRFadeAlpha(float alpha)
        {
            if (_vrFadeQuad == null) SetupVRFade();
            if (_vrFadeMat == null || _vrFadeQuad == null) return;

            alpha = Mathf.Clamp01(alpha);
            if (alpha > 0.001f)
            {
                if (!_vrFadeQuad.activeSelf) _vrFadeQuad.SetActive(true);
                Color c = new Color(0.98f, 0.99f, 1f, alpha);
                _vrFadeMat.color = c;
                if (_vrFadeMat.HasProperty("_BaseColor")) _vrFadeMat.SetColor("_BaseColor", c);
            }
            else
            {
                if (_vrFadeQuad.activeSelf) _vrFadeQuad.SetActive(false);
            }
        }

        private void SpawnGreenArrivalFlash()
        {
            if (_greenFlashLight == null && _hangarEntrance != null)
            {
                var flashGo = new GameObject("Arrival_Green_Flash");
                flashGo.transform.SetParent(_hangarEntrance, false);
                flashGo.transform.localPosition = new Vector3(0f, 10f, 15f);
                _greenFlashLight = flashGo.AddComponent<Light>();
                _greenFlashLight.type = LightType.Point;
                _greenFlashLight.color = new Color(0.12f, 1f, 0.35f);
                _greenFlashLight.range = 140f;
            }
            if (_greenFlashLight != null)
            {
                _greenFlashLight.intensity = 12f;
                _greenFlashLight.enabled = true;
            }
        }
    }
}
