using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    public partial class ReactorDeliveryMission
    {
        // =========================================================================
        // ЛОМАНЫЙ МАРШРУТ И МАЯКИ ДАННЫХ
        // =========================================================================

        private void BuildBrokenRouteAndStation()
        {
            if (_routeRoot != null) Destroy(_routeRoot);
            if (_scenery != null) Destroy(_scenery.gameObject);
            if (_dataLinkLine != null) Destroy(_dataLinkLine.gameObject);
            _beacons.Clear();
            _routeLine = null;
            _dataLinkLine = null;
            _scenery = null;

            Vector3 startPos = ship != null ? ship.transform.position : Vector3.zero;
            Vector3 dir = (ship != null ? ship.ForwardWorld : Vector3.forward).normalized;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;

            if (beaconCount <= 0)
            {
                Vector3 directStation = startPos + dir * stationDistance;
                BuildSpaceStation(directStation, dir);
                BuildSpaceScenery(new[] { startPos, directStation });
                return;
            }

            _routeRoot = new GameObject("Mission_Data_Route");
            var rnd = new System.Random(routeSeed);
            Vector3 up = Vector3.up;
            Vector3 pos = startPos;
            var routePoints = new List<Vector3>(beaconCount + 2) { startPos };

            for (int i = 0; i < beaconCount; i++)
            {
                if (i == 0)
                {
                    pos += dir * firstBeaconDistance;
                }
                else
                {
                    dir = TurnRouteDirection(dir, up, (i % 2 == 1) ? 1f : -1f, rnd);
                    pos += dir * legDistance;
                }

                routePoints.Add(pos);
                var beacon = BuildDataBeacon(i, pos, Quaternion.LookRotation(dir, up));
                _beacons.Add(beacon);
            }

            // Финальный излом курса к станции «Орион-7», портал развёрнут навстречу заходу с последнего маяка
            dir = TurnRouteDirection(dir, up, (beaconCount % 2 == 1) ? 1f : -1f, rnd);
            Vector3 stationPos = pos + dir * finalStationLegDistance;
            routePoints.Add(stationPos);
            BuildSpaceStation(stationPos, dir);
            BuildSpaceScenery(routePoints);

            BuildRouteLine();
            BuildDataLinkLine();
            ClearAllRouteAsteroids();
        }

        private void BuildSpaceScenery(IReadOnlyList<Vector3> routePoints)
        {
            var sceneryGo = new GameObject("Mission_Space_Scenery");
            sceneryGo.transform.SetParent(null, true);
            _scenery = sceneryGo.AddComponent<SpaceScenery>();
            _scenery.BuildAlongRoute(routePoints, routeSeed);
        }

        private Vector3 TurnRouteDirection(Vector3 dir, Vector3 up, float sideSign, System.Random rnd)
        {
            float yaw = sideSign * Mathf.Lerp(minTurnYawDeg, maxTurnYawDeg, (float)rnd.NextDouble());
            float pitch = Mathf.Lerp(-maxTurnPitchDeg, maxTurnPitchDeg, (float)rnd.NextDouble());
            float slope = Mathf.Asin(Mathf.Clamp(Vector3.Dot(dir, up), -1f, 1f)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, -maxRoutePitchDeg - slope, maxRoutePitchDeg - slope);

            Vector3 right = Vector3.Cross(up, dir).normalized;
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            return (Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, right) * dir).normalized;
        }

        private DataBeacon BuildDataBeacon(int index, Vector3 position, Quaternion rotation)
        {
            if (beaconPrefab != null)
            {
                var view = Instantiate(beaconPrefab, position, rotation, _routeRoot.transform);
                view.gameObject.name = $"Data_Beacon_{index + 1:00}";
                var bakedBeacon = new DataBeacon
                {
                    root = view.gameObject,
                    ring = view.scannerRing,
                    waypoint = view.waypoint,
                    waypointText = view.waypointText,
                    beaconLight = view.beaconLight
                };
                if (view.statusRenderers != null)
                    bakedBeacon.statusRenderers.AddRange(view.statusRenderers);
                if (bakedBeacon.waypointText != null)
                    bakedBeacon.waypointText.text = $"◈ МАЯК {index + 1}/{beaconCount}";
                return bakedBeacon;
            }

            var root = new GameObject($"Data_Beacon_{index + 1:00}");
            root.transform.SetParent(_routeRoot.transform, false);
            root.transform.SetPositionAndRotation(position, rotation);

            var beacon = new DataBeacon { root = root };

            // Центральный шпиль-ретранслятор (без коллайдеров, чтобы не мешать при подлёте)
            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "Beacon_Core";
            StripCollider(core);
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = Vector3.zero;
            core.transform.localScale = new Vector3(3.2f, 12f, 3.2f);
            var coreMr = core.GetComponent<Renderer>();
            coreMr.sharedMaterial = _matArmor;
            coreMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int side = -1; side <= 1; side += 2)
            {
                var pylon = MakeHangarPart(root.transform, "Beacon_Pylon", new Vector3(side * 6.5f, 0f, 0f), new Vector3(1.8f, 16f, 2.2f), _matHull);
                var strip = MakeHangarPart(pylon.transform, "Beacon_Status_Strip", Vector3.zero, new Vector3(1.15f, 0.85f, 1.15f), _matWarning);
                beacon.statusRenderers.Add(strip.GetComponent<Renderer>());
            }

            // Вращающееся голографическое кольцо-сканер
            var ringGo = new GameObject("Beacon_Scanner_Ring");
            ringGo.transform.SetParent(root.transform, false);
            ringGo.transform.localPosition = Vector3.zero;
            beacon.ring = ringGo.transform;

            const int segs = 8;
            const float ringR = 14f;
            for (int s = 0; s < segs; s++)
            {
                float a1 = s * Mathf.PI * 2f / segs;
                float a2 = (s + 1) * Mathf.PI * 2f / segs;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * ringR, 0f, Mathf.Sin(a1) * ringR);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * ringR, 0f, Mathf.Sin(a2) * ringR);
                Vector3 diff = p2 - p1;
                var seg = MakeHangarPart(ringGo.transform, "Ring_Seg", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, 0.7f, 0.7f), _matWarning);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                beacon.statusRenderers.Add(seg.GetComponent<Renderer>());
            }

            // Внешний контур зоны передачи данных (визуальный ориентир)
            var zoneGo = new GameObject("Beacon_Scan_Zone");
            zoneGo.transform.SetParent(root.transform, false);
            zoneGo.transform.localPosition = Vector3.zero;
            const int zoneSegs = 12;
            const float zoneR = 38f;
            for (int s = 0; s < zoneSegs; s++)
            {
                float a1 = s * Mathf.PI * 2f / zoneSegs;
                float a2 = (s + 1) * Mathf.PI * 2f / zoneSegs;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * zoneR, Mathf.Sin(a1) * zoneR, 0f);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * zoneR, Mathf.Sin(a2) * zoneR, 0f);
                Vector3 diff = p2 - p1;
                var seg = MakeHangarPart(zoneGo.transform, "Zone_Seg", (p1 + p2) * 0.5f, new Vector3(diff.magnitude * 0.75f, 0.45f, 0.45f), _matWarning);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                beacon.statusRenderers.Add(seg.GetComponent<Renderer>());
            }

            var lightGo = new GameObject("Beacon_Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 14f, 0f);
            beacon.beaconLight = lightGo.AddComponent<Light>();
            beacon.beaconLight.type = LightType.Point;
            beacon.beaconLight.color = new Color(1f, 0.65f, 0.2f);
            beacon.beaconLight.range = 160f;
            beacon.beaconLight.intensity = 2.5f;

            // 3D-маркер маяка в пространстве
            var wpGo = new GameObject($"Beacon_Waypoint_{index + 1:00}");
            wpGo.transform.SetParent(root.transform, false);
            wpGo.transform.localPosition = new Vector3(0f, 36f, 0f);
            var canvas = wpGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = wpGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(460f, 150f);
            rt.localScale = Vector3.one * 0.14f;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            var txt = tgo.GetComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.2f, 0.9f, 1f);
            txt.supportRichText = true;
            txt.text = $"◈ МАЯК {index + 1}/{beaconCount}";

            beacon.waypoint = wpGo.transform;
            beacon.waypointText = txt;
            return beacon;
        }

        private void BuildRouteLine()
        {
            if (_routeRoot == null) return;
            var go = new GameObject("Mission_Route_Path");
            go.transform.SetParent(_routeRoot.transform, false);
            _routeLine = go.AddComponent<LineRenderer>();
            _routeLine.useWorldSpace = true;
            _routeLine.widthMultiplier = 1.6f;
            _routeLine.numCornerVertices = 2;
            _routeLine.numCapVertices = 2;
            _routeLine.sharedMaterial = _matRoute;
            _routeLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _routeLine.receiveShadows = false;
        }

        private void BuildDataLinkLine()
        {
            var go = new GameObject("DataLink_Line");
            _dataLinkLine = go.AddComponent<LineRenderer>();
            _dataLinkLine.useWorldSpace = true;
            _dataLinkLine.positionCount = 10;
            _dataLinkLine.widthMultiplier = 0.75f;
            _dataLinkLine.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.5f, 0.55f), new Keyframe(1f, 0.9f));
            _dataLinkLine.numCornerVertices = 3;
            _dataLinkLine.numCapVertices = 3;
            _dataLinkLine.sharedMaterial = _matDataLink;
            _dataLinkLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _dataLinkLine.receiveShadows = false;
            go.SetActive(false);
        }

        private void UpdateBeaconCollection()
        {
            if (AllBeaconsCollected || ship == null)
            {
                IsDownloadingData = false;
                if (_dataLinkLine != null && _dataLinkLine.gameObject.activeSelf)
                    _dataLinkLine.gameObject.SetActive(false);
                return;
            }

            var active = _beacons[CollectedBeacons];
            if (active.root == null) return;

            float dist = Vector3.Distance(ship.transform.position, active.root.transform.position);
            if (dist <= beaconScanRadius)
            {
                IsDownloadingData = true;
                CurrentBeaconProgress = Mathf.Clamp01(CurrentBeaconProgress + Time.deltaTime / Mathf.Max(0.1f, beaconDownloadDuration));
                UpdateDataLinkLine(active.root.transform.position);

                if (Time.unscaledTime >= _nextDataTickTime)
                {
                    _nextDataTickTime = Time.unscaledTime + 0.35f;
                    if (EngineAudio.Instance != null) EngineAudio.Instance.PlayDataTick(CurrentBeaconProgress);
                }

                MissionStatusText = $"ЗАГРУЗКА МАЯКА {CollectedBeacons + 1}/{TotalBeacons}: {Mathf.RoundToInt(CurrentBeaconProgress * 100f)}%";

                if (CurrentBeaconProgress >= 1f)
                {
                    CompleteActiveBeacon();
                }
            }
            else
            {
                IsDownloadingData = false;
                if (_dataLinkLine != null && _dataLinkLine.gameObject.activeSelf)
                    _dataLinkLine.gameObject.SetActive(false);

                if (CurrentBeaconProgress > 0f)
                {
                    CurrentBeaconProgress = Mathf.Max(0f, CurrentBeaconProgress - beaconDecayRate * Time.deltaTime);
                }
                MissionStatusText = $"СБОР ДАННЫХ: МАЯК {CollectedBeacons + 1}/{TotalBeacons}";
            }
        }

        private void CompleteActiveBeacon()
        {
            if (CollectedBeacons >= _beacons.Count) return;

            var completed = _beacons[CollectedBeacons];
            completed.collected = true;
            if (completed.waypoint != null) completed.waypoint.gameObject.SetActive(false);

            CollectedBeacons++;
            CurrentBeaconProgress = 0f;
            IsDownloadingData = false;
            _lastWaypointDistance = -1; // форсируем обновление 3D-маркера станции
            if (_dataLinkLine != null) _dataLinkLine.gameObject.SetActive(false);

            if (EngineAudio.Instance != null) EngineAudio.Instance.PlayRing();
            HapticFeedbackManager.PlayDataCollected(0.85f);
            if (PlatformMotionCue.Instance != null) PlatformMotionCue.Instance.AddImpulse(1.2f, 0f);

            UpdateBeaconVisuals();

            if (AllBeaconsCollected)
            {
                State = MissionState.InFlight;
                MissionStatusText = "ВСЕ ДАННЫЕ СОБРАНЫ — ДОСТАВКА НА СТАНЦИЮ";
                foreach (var r in _guidanceRenderers)
                {
                    if (r != null) r.sharedMaterial = _matAccent;
                }
            }
            else
            {
                MissionStatusText = $"СБОР ДАННЫХ: МАЯК {CollectedBeacons + 1}/{TotalBeacons}";
            }
        }

        private void UpdateBeaconVisuals()
        {
            for (int i = 0; i < _beacons.Count; i++)
            {
                var b = _beacons[i];
                bool isDone = b.collected;
                bool isActive = !isDone && i == CollectedBeacons;
                Material mat = isDone ? _matGreen : (isActive ? _matAccent : _matWarning);

                foreach (var r in b.statusRenderers)
                {
                    if (r != null) r.sharedMaterial = mat;
                }

                if (b.beaconLight != null)
                {
                    b.beaconLight.color = isDone
                        ? new Color(0.2f, 1f, 0.35f)
                        : (isActive ? new Color(0.15f, 0.88f, 1f) : new Color(1f, 0.6f, 0.15f));
                    b.beaconLight.intensity = isActive ? 4.5f : (isDone ? 1.5f : 2.0f);
                }
            }
        }

        private void UpdateBeaconWaypoints()
        {
            if (ship == null || _beacons.Count == 0) return;

            bool refreshText = Time.unscaledTime >= _nextBeaconTextUpdate;
            if (refreshText)
            {
                _nextBeaconTextUpdate = Time.unscaledTime + 1f / Mathf.Max(1f, waypointTextUpdateRate);
            }

            for (int i = 0; i < _beacons.Count; i++)
            {
                var b = _beacons[i];
                if (b.waypoint == null || !b.waypoint.gameObject.activeSelf) continue;

                Vector3 toShip = ship.transform.position - b.waypoint.position;
                if (toShip.sqrMagnitude > 1f)
                {
                    b.waypoint.rotation = Quaternion.LookRotation(toShip);
                }

                if (!refreshText || b.waypointText == null) continue;

                int dist = Mathf.RoundToInt(Vector3.Distance(ship.transform.position, b.root.transform.position));
                bool isActive = i == CollectedBeacons;
                int pct = isActive ? Mathf.RoundToInt(CurrentBeaconProgress * 100f) : 0;
                if (dist == b.lastDisplayDist && pct == b.lastDisplayPct) continue;
                b.lastDisplayDist = dist;
                b.lastDisplayPct = pct;

                if (isActive && IsDownloadingData)
                {
                    b.waypointText.text = $"<size=28><color=#32FF66>◈ МАЯК {i + 1}/{TotalBeacons}</color></size>\n<size=22><b>[ ЗАГРУЗКА {pct}% ]</b></size>";
                }
                else if (isActive)
                {
                    b.waypointText.text = $"<size=28><color=#26D6FF>◈ МАЯК {i + 1}/{TotalBeacons}</color></size>\n<size=22><b>[ {dist} М ]</b></size>";
                }
                else
                {
                    b.waypointText.text = $"<size=24><color=#FFAA33>◇ МАЯК {i + 1}/{TotalBeacons}</color></size>\n<size=20>[ {dist} М ]</size>";
                }
            }
        }

        private void UpdateRouteLine()
        {
            if (_routeLine == null) return;
            if (State == MissionState.DockingSequence || State == MissionState.Docked || State == MissionState.Failed)
            {
                if (_routeLine.gameObject.activeSelf) _routeLine.gameObject.SetActive(false);
                return;
            }

            if (!_routeLine.gameObject.activeSelf) _routeLine.gameObject.SetActive(true);

            var pts = new List<Vector3>(_beacons.Count + 2);
            if (CollectedBeacons > 0 && CollectedBeacons - 1 < _beacons.Count && _beacons[CollectedBeacons - 1].root != null)
            {
                pts.Add(_beacons[CollectedBeacons - 1].root.transform.position);
            }
            else if (ship != null)
            {
                pts.Add(ship.transform.position + ship.UpWorld * -1.5f);
            }

            for (int i = CollectedBeacons; i < _beacons.Count; i++)
            {
                if (_beacons[i].root != null) pts.Add(_beacons[i].root.transform.position);
            }

            if (_hangarEntrance != null) pts.Add(_hangarEntrance.position);

            if (pts.Count < 2)
            {
                _routeLine.positionCount = 0;
                return;
            }

            _routeLine.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) _routeLine.SetPosition(i, pts[i]);
        }

        private void UpdateDataLinkLine(Vector3 beaconPos)
        {
            if (_dataLinkLine == null || ship == null) return;
            if (!_dataLinkLine.gameObject.activeSelf) _dataLinkLine.gameObject.SetActive(true);

            Vector3 start = beaconPos;
            Vector3 end = ship.transform.position + ship.ForwardWorld * 2f;
            for (int i = 0; i < _dataLinkLine.positionCount; i++)
            {
                float t = i / (float)(_dataLinkLine.positionCount - 1);
                float env = Mathf.Sin(t * Mathf.PI);
                float wave = Mathf.Sin(Time.time * 18f - t * 12f) * 0.45f * env;
                _dataLinkLine.SetPosition(i, Vector3.Lerp(start, end, t) + ship.RightWorld * wave);
            }
        }

        private IEnumerator ClearAsteroidsNextFrame()
        {
            yield return null;
            ClearAllRouteAsteroids();
        }

        private void ClearAllRouteAsteroids()
        {
            foreach (var b in _beacons)
            {
                if (b.root != null) ClearAsteroids(b.root.transform.position, 160f);
            }
            if (_hangarEntrance != null) ClearAsteroids(_hangarEntrance.position, 350f);
        }

        private void ClearAsteroids(Vector3 center, float radius)
        {
            var field = FindAnyObjectByType<AsteroidField>();
            if (field == null) return;
            foreach (Transform a in field.transform)
            {
                var d = a.position - center;
                if (d.sqrMagnitude < radius * radius)
                {
                    a.position = center + (d.sqrMagnitude > 1f ? d.normalized : Random.onUnitSphere) * radius;
                }
            }
        }
    }
}
