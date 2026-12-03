using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    public partial class ReactorDeliveryMission
    {
        // =========================================================================
        // МАТЕРИАЛЫ И ПОСТРОЕНИЕ СТАНЦИИ «ОРИОН-7» (ПРЕФАБ ИЛИ ПРОЦЕДУРНЫЙ ФОЛБЭК)
        // =========================================================================

        private void LoadMaterials()
        {
            _matHull = matHullAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_Hull") ?? MakeLitMat("Station_Hull", new Color(0.06f, 0.08f, 0.11f), 0.85f, 0.7f);
            _matArmor = matArmorAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_Armor") ?? MakeLitMat("Station_Armor", new Color(0.42f, 0.46f, 0.52f), 0.6f, 0.65f);
            _matWhite = matWhiteAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_White") ?? MakeLitMat("Station_White", new Color(0.88f, 0.90f, 0.94f), 0.75f, 0.85f);
            _matAccent = matAccentAsset ?? Resources.Load<Material>("SpaceVR/Materials/EMIT_Accent") ?? MakeEmitMat("Station_Accent", new Color(0.1f, 0.85f, 1f), 5.0f);
            _matGreen = matGreenAsset ?? Resources.Load<Material>("SpaceVR/Materials/EMIT_Green") ?? MakeEmitMat("Station_Green", new Color(0.15f, 1f, 0.35f), 4.0f);
            _matWarning = matWarningAsset ?? Resources.Load<Material>("SpaceVR/Materials/EMIT_Warning") ?? MakeEmitMat("Station_Warning", new Color(1f, 0.45f, 0.05f), 4.0f);
            _matHazard = matHazardAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_Hazard") ?? MakeLitMat("Station_Hazard", new Color(0.85f, 0.75f, 0.1f), 0.1f, 0.5f);
            _matSolar = matSolarAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_StationSolar") ?? MakeEmitMat("Station_Solar", new Color(0.08f, 0.45f, 0.95f), 2.2f);
            _matBeam = matBeamAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_TractorBeam") ?? MakeBeamMat();
            _matBeamCore = matBeamCoreAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_TractorBeamCore");
            _matRoute = matRouteAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_RoutePath") ?? MakeLineMat("Mission_RouteMat", new Color(0.18f, 0.82f, 1f, 0.38f));
            _matDataLink = matDataLinkAsset ?? Resources.Load<Material>("SpaceVR/Materials/MAT_DataLink") ?? MakeLineMat("Mission_DataLinkMat", new Color(0.22f, 1f, 0.65f, 0.9f));
        }

        private Material MakeLineMat(string name, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = name };
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private Material MakeBeamMat()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "Station_TractorBeam" };
            var color = new Color(0.12f, 0.85f, 1f, 0.7f);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private Material MakeLitMat(string name, Color baseCol, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.color = baseCol;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private Material MakeEmitMat(string name, Color emitCol, float intensity)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.color = emitCol * 0.25f;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emitCol * intensity);
            return mat;
        }

        private void BuildSpaceStation()
        {
            Vector3 startPos = ship != null ? ship.transform.position : Vector3.zero;
            Vector3 forward = ship != null ? ship.ForwardWorld : Vector3.forward;
            BuildSpaceStation(startPos + forward * stationDistance, forward);
        }

        private void BuildSpaceStation(Vector3 stationPos, Vector3 forward)
        {
            if (_stationRoot != null) Destroy(_stationRoot);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            Quaternion stationRot = Quaternion.LookRotation(forward.normalized, Vector3.up);

            _guidanceRenderers.Clear();
            _strobeLights.Clear();
            _stationColliders.Clear();
            _hangarDepth = 130f;
            _hangarInteriorWidth = 48f;

            if (stationPrefab != null)
            {
                var view = Instantiate(stationPrefab, stationPos, stationRot);
                view.gameObject.name = "Space Station «Орион-7»";
                _stationRoot = view.gameObject;
                _hangarEntrance = view.hangarEntrance != null ? view.hangarEntrance : view.transform;
                _landingPad = view.landingPad;
                _rotatingRing = view.rotatingRing;
                _tractorBeamLine = view.tractorBeamLine;
                _tractorBeamCore = view.tractorBeamCore;
                _tractorParticles = view.tractorParticles;
                _waypointGo = view.waypointRoot;
                _waypointText = view.waypointText;
                _greenFlashLight = view.greenFlashLight;
                if (view.guidanceRenderers != null) _guidanceRenderers.AddRange(view.guidanceRenderers);
                if (view.strobeLights != null) _strobeLights.AddRange(view.strobeLights);
                if (view.stationColliders != null) _stationColliders.AddRange(view.stationColliders);
                ClearAsteroids(stationPos, 350f);
                return;
            }

            _stationRoot = new GameObject("Space Station «Орион-7»");
            _stationRoot.transform.SetPositionAndRotation(stationPos, stationRot);

            var portalGo = new GameObject("Hangar_Entrance");
            portalGo.transform.SetParent(_stationRoot.transform, false);
            portalGo.transform.localPosition = Vector3.zero;
            portalGo.transform.localRotation = Quaternion.identity;
            _hangarEntrance = portalGo.transform;

            var helixModelPrefab = Resources.Load<GameObject>("SpaceVR/Models/Helix_Gate_Station");
            if (helixModelPrefab != null)
            {
                var model = Instantiate(helixModelPrefab, portalGo.transform, false);
                model.name = "Helix_Gate_Station";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                foreach (var col in model.GetComponentsInChildren<Collider>(true)) StripCollider(col.gameObject);
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    string partName = mf.gameObject.name;
                    bool solid = partName == "Station_Exterior" || partName == "Anomaly_Portal" ||
                                 partName == "Hangar_Interior" || partName == "Hangar_Circular_Landing_Pad";
                    if (solid && mf.sharedMesh != null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                        _stationColliders.Add(mc);
                    }
                }
                _rotatingRing = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Belt");
            }
            else
            {
                Debug.LogError("[SpaceVR] Helix Gate Station не найдена в Resources. Включён процедурный резерв.");
                _hangarDepth = Mathf.Clamp(hangarLength - 30f, 100f, 140f);
                _hangarInteriorWidth = Mathf.Clamp(hangarWidth - 12f, 40f, 52f);
                BuildStationExterior(portalGo.transform);
                BuildStationInterior(_stationRoot.transform, portalGo.transform);
            }

            // У всех мешей исходника origin находится у входа, поэтому стенд задаём отдельной точкой.
            var landingPad = new GameObject("Hangar_Landing_Pad");
            landingPad.transform.SetParent(portalGo.transform, false);
            landingPad.transform.localPosition = new Vector3(0f, -15.075f, 110f);
            _landingPad = landingPad.transform;

            BuildStationLighting(_stationRoot.transform);
            BuildHelixHangarLighting(portalGo.transform);
            BuildApproachGateGuides(portalGo.transform);
            BuildStationParticles(portalGo.transform, _stationRoot.transform);
            BuildTractorBeam(portalGo.transform);
            BuildHolographicWaypoint(_stationRoot.transform);
            ClearAsteroids(stationPos, 350f);
        }

        // Старая FBX-версия оставлена как резерв для сравнения в редакторе.
        private void BuildLegacySpaceStation()
        {
            if (_stationRoot != null) Destroy(_stationRoot);

            _stationRoot = new GameObject("Space Anomaly «Орион-7»");
            Vector3 startPos = ship != null ? ship.transform.position : Vector3.zero;
            Vector3 forward = ship != null ? ship.ForwardWorld : Vector3.forward;

            Vector3 stationPos = startPos + forward * stationDistance;
            _stationRoot.transform.SetPositionAndRotation(stationPos, Quaternion.LookRotation(forward, Vector3.up));

            var portalGo = new GameObject("Hangar_Entrance");
            portalGo.transform.SetParent(_stationRoot.transform, false);
            portalGo.transform.localPosition = Vector3.zero;
            portalGo.transform.localRotation = Quaternion.identity;
            _hangarEntrance = portalGo.transform;

            GameObject model = null;
            Renderer interiorRenderer = null;
            _hangarDepth = hangarLength;
            _hangarInteriorWidth = hangarWidth;
            var stationAsset = Resources.Load<GameObject>("SpaceVR/Station/Station_Orion7");
            if (stationAsset != null)
            {
                model = Instantiate(stationAsset, _stationRoot.transform, false);
                model.name = "Station_Orion7_Mesh";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                _stationColliders.Clear();
                foreach (var col in model.GetComponentsInChildren<Collider>(true))
                {
                    StripCollider(col.gameObject);
                }
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    string mn = mf.gameObject.name;
                    if (mn == "Anomaly_Body" || mn == "Anomaly_Plates" || mn == "Anomaly_Rear")
                    {
                        if (mf.sharedMesh != null)
                        {
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                            mc.convex = false;
                            _stationColliders.Add(mc);
                        }
                    }
                }

                _rotatingRing = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Belt");
                var interior = CockpitControlsAnimator.FindDeep(model.transform, "Hangar_Interior");
                if (interior != null)
                {
                    interiorRenderer = interior.GetComponent<Renderer>();
                    if (interiorRenderer != null)
                    {
                        Bounds meshBounds = interiorRenderer.localBounds;
                        Bounds stationBounds = new Bounds();
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                            Vector3 local = _stationRoot.transform.InverseTransformPoint(interiorRenderer.transform.TransformPoint(corner));
                            if (i == 0) stationBounds = new Bounds(local, Vector3.zero);
                            else stationBounds.Encapsulate(local);
                        }
                        Vector3 size = stationBounds.size;
                        _hangarDepth = Mathf.Clamp(size.z - 8f, 40f, hangarLength);
                        _hangarInteriorWidth = Mathf.Clamp(size.x, 24f, hangarWidth);
                    }
                }

                SetupAnomalyMaterials(model);

                var portalMesh = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Portal");
                if (portalMesh != null)
                {
                    var pr = portalMesh.GetComponent<Renderer>();
                    Vector3 portalWorldPos = pr != null ? pr.bounds.center : portalMesh.position;
                    Vector3 interiorCenter = interiorRenderer != null
                        ? interiorRenderer.bounds.center
                        : portalWorldPos - _stationRoot.transform.forward * 50f;
                    Vector3 inward = interiorCenter - portalWorldPos;
                    if (inward.sqrMagnitude > 0.01f)
                        portalGo.transform.SetPositionAndRotation(portalWorldPos, Quaternion.LookRotation(inward, Vector3.up));
                }
            }
            else
            {
                Debug.LogError("[SpaceVR] Не найдена модель Resources/SpaceVR/Station/Station_Orion7");
            }

            var landingPad = new GameObject("Hangar_Landing_Pad");
            landingPad.transform.SetParent(portalGo.transform, false);
            landingPad.transform.localPosition = new Vector3(0f, -hangarHeight * 0.5f + 1.1f, Mathf.Max(30f, _hangarDepth - 20f));
            _landingPad = landingPad.transform;

            BuildStationInterior(_stationRoot.transform, portalGo.transform);
            BuildStationLighting(_stationRoot.transform);

            var hangarLightGo = new GameObject("Hangar_Interior_Light");
            hangarLightGo.transform.SetParent(portalGo.transform, false);
            hangarLightGo.transform.localPosition = new Vector3(0f, 4f, 45f);
            var hl = hangarLightGo.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(0.22f, 0.78f, 0.95f);
            hl.range = 140f;
            hl.intensity = 2.2f;

            BuildApproachGateGuides(portalGo.transform);
            BuildStationParticles(portalGo.transform, _stationRoot.transform);
            BuildTractorBeam(portalGo.transform);
            BuildHolographicWaypoint(_stationRoot.transform);
            ClearAsteroids(stationPos, 350f);
        }

        private void BuildStationExterior(Transform entrance)
        {
            var exterior = new GameObject("Station_Exterior");
            exterior.transform.SetParent(entrance, false);

            BuildOctagonalFrame(exterior.transform, "Portal_Armor", 1f, 27f, 4.2f, 7f, _matArmor, false);
            BuildOctagonalFrame(exterior.transform, "Portal_Light", -2.7f, 25.6f, 0.65f, 0.7f, _matAccent, true);
            BuildOctagonalFrame(exterior.transform, "Portal_Outer_Frame", 10f, 36f, 3.2f, 12f, _matHull, false);

            for (int side = -1; side <= 1; side += 2)
            {
                MakeHangarPart(exterior.transform, "Station_Side_Arm", new Vector3(side * 48f, 0f, 76f), new Vector3(18f, 28f, 126f), _matHull);
                MakeHangarPart(exterior.transform, "Station_Armor_Spine", new Vector3(side * 58f, 0f, 72f), new Vector3(4f, 20f, 105f), _matArmor);
                MakeHangarPart(exterior.transform, "Station_Window_Band", new Vector3(side * 48f, 6f, 12.8f), new Vector3(11f, 1.2f, 0.3f), _matWarning);
                MakeHangarPart(exterior.transform, "Station_Portal_Strut", new Vector3(side * 38f, 0f, 21f), new Vector3(24f, 7f, 9f), _matArmor);

                MakeHangarPart(exterior.transform, "Solar_Truss", new Vector3(side * 79f, 0f, 80f), new Vector3(46f, 3f, 4f), _matArmor);
                MakeHangarPart(exterior.transform, "Solar_Panel", new Vector3(side * 111f, 0f, 82f), new Vector3(62f, 1.1f, 58f), _matSolar);
                for (float x = 86f; x <= 136f; x += 10f)
                    MakeHangarPart(exterior.transform, "Solar_Grid", new Vector3(side * x, 0.7f, 82f), new Vector3(0.3f, 0.15f, 56f), _matAccent);
                for (float z = 58f; z <= 106f; z += 12f)
                    MakeHangarPart(exterior.transform, "Solar_Grid", new Vector3(side * 111f, 0.7f, z), new Vector3(60f, 0.15f, 0.3f), _matHull);

                MakeHangarPart(exterior.transform, "Station_Engine", new Vector3(side * 48f, -4f, 145f), new Vector3(13f, 13f, 18f), _matArmor);
                MakeHangarPart(exterior.transform, "Station_Engine_Glow", new Vector3(side * 48f, -4f, 154.2f), new Vector3(8f, 8f, 0.5f), _matWarning);
            }

            MakeHangarPart(exterior.transform, "Station_Command_Deck", new Vector3(0f, 43f, 78f), new Vector3(34f, 16f, 82f), _matArmor);
            MakeHangarPart(exterior.transform, "Station_Command_Glass", new Vector3(0f, 43f, 36.8f), new Vector3(26f, 4f, 0.4f), _matAccent);
            MakeHangarPart(exterior.transform, "Station_Lower_Keel", new Vector3(0f, -42f, 83f), new Vector3(25f, 18f, 95f), _matHull);
            MakeHangarPart(exterior.transform, "Station_Antenna", new Vector3(0f, 66f, 73f), new Vector3(2f, 32f, 2f), _matArmor);
            MakeHangarPart(exterior.transform, "Station_Antenna_Light", new Vector3(0f, 82.5f, 73f), new Vector3(3f, 2f, 3f), _matWarning);

            var serviceRing = new GameObject("Station_Service_Ring");
            serviceRing.transform.SetParent(exterior.transform, false);
            serviceRing.transform.localPosition = new Vector3(0f, 0f, 116f);
            BuildOctagonalFrame(serviceRing.transform, "Service_Ring_Armor", 0f, 57f, 2.5f, 3f, _matArmor, false);
            BuildOctagonalFrame(serviceRing.transform, "Service_Ring_Light", -1.8f, 55f, 0.45f, 0.5f, _matAccent, true);
            _rotatingRing = serviceRing.transform;

            for (int side = -1; side <= 1; side += 2)
            {
                var strobeGo = new GameObject("Station_Strobe");
                strobeGo.transform.SetParent(exterior.transform, false);
                strobeGo.transform.localPosition = new Vector3(side * 58f, 18f, 20f);
                var strobe = strobeGo.AddComponent<Light>();
                strobe.type = LightType.Point;
                strobe.color = new Color(1f, 0.35f, 0.12f);
                strobe.range = 35f;
                _strobeLights.Add(strobe);
            }
        }

        private void BuildOctagonalFrame(Transform parent, string name, float z, float radius, float thickness, float depth, Material material, bool guidance)
        {
            var frame = new GameObject(name);
            frame.transform.SetParent(parent, false);
            frame.transform.localPosition = new Vector3(0f, 0f, z);
            for (int i = 0; i < 8; i++)
            {
                float a1 = (i + 0.5f) * Mathf.PI * 2f / 8f;
                float a2 = (i + 1.5f) * Mathf.PI * 2f / 8f;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, Mathf.Sin(a2) * radius, 0f);
                Vector3 diff = p2 - p1;
                var part = MakeHangarPart(frame.transform, name + "_Segment", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, thickness, depth), material);
                part.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                if (guidance) _guidanceRenderers.Add(part.GetComponent<Renderer>());
            }
        }

        private void BuildStationInterior(Transform stationRoot, Transform entrance)
        {
            float length = _hangarDepth;
            float width = _hangarInteriorWidth;
            float height = hangarHeight;
            float floor = -height * 0.5f;
            var detail = new GameObject("Hangar_Interior_Detail");
            detail.transform.SetParent(entrance, false);

            MakeHangarPart(detail.transform, "Hangar_Floor", new Vector3(0f, floor, length * 0.5f), new Vector3(width, 0.8f, length), _matHull);
            MakeHangarPart(detail.transform, "Hangar_Ceiling", new Vector3(0f, -floor, length * 0.5f), new Vector3(width, 0.6f, length), _matHull);
            MakeHangarPart(detail.transform, "Hangar_Backwall", new Vector3(0f, 0f, length), new Vector3(width, height, 1.2f), _matArmor);
            for (int side = -1; side <= 1; side += 2)
            {
                MakeHangarPart(detail.transform, "Hangar_Wall", new Vector3(side * width * 0.5f, 0f, length * 0.5f), new Vector3(0.8f, height, length), _matHull);
                MakeHangarPart(detail.transform, "Hangar_Floor_Guide", new Vector3(side * (width * 0.5f - 3f), floor + 0.55f, length * 0.5f), new Vector3(0.32f, 0.18f, length - 4f), _matAccent);
                MakeHangarPart(detail.transform, "Hangar_Wall_Pipe", new Vector3(side * (width * 0.5f - 0.8f), -6f, length * 0.5f), new Vector3(0.7f, 0.7f, length - 5f), _matArmor);
            }

            var matGuide = MakeEmitMat("MAT_Hangar_Strip", new Color(0.12f, 0.65f, 0.9f), 1.0f);
            var matWarm = MakeEmitMat("MAT_Hangar_Warm", new Color(1f, 0.58f, 0.18f), 0.9f);
            for (float z = 8f; z < length; z += 16f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    MakeHangarPart(detail.transform, "Hangar_Tunnel_Frame", new Vector3(side * (width * 0.5f - 0.9f), 0f, z), new Vector3(1.5f, height, 1.4f), _matArmor);
                    MakeHangarPart(detail.transform, "Hangar_Wall_Light", new Vector3(side * (width * 0.5f - 1.7f), 3f, z - 0.8f), new Vector3(0.25f, 8f, 0.3f), matGuide);
                    MakeHangarPart(detail.transform, "Hangar_Service_Crate", new Vector3(side * (width * 0.5f - 4f), floor + 2.3f, z + 5f), new Vector3(4f, 4.5f, 5.5f), _matArmor);
                    MakeHangarPart(detail.transform, "Hangar_Crate_Mark", new Vector3(side * (width * 0.5f - 4f), floor + 2.5f, z + 2.2f), new Vector3(2.2f, 0.5f, 0.15f), matWarm);
                }
                MakeHangarPart(detail.transform, "Hangar_Rib_Top", new Vector3(0f, -floor - 0.8f, z), new Vector3(width, 1.4f, 1.4f), _matArmor);
                MakeHangarPart(detail.transform, "Hangar_Ceiling_Light", new Vector3(0f, -floor - 1.3f, z), new Vector3(12f, 0.22f, 0.8f), matGuide);
                MakeHangarPart(detail.transform, "Hangar_Runway_Dash", new Vector3(0f, floor + 0.48f, z), new Vector3(0.5f, 0.12f, 6f), matWarm);
            }

            float padZ = length - 20f;
            var circularPad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            circularPad.name = "Hangar_Circular_Landing_Pad";
            StripCollider(circularPad);
            circularPad.transform.SetParent(detail.transform, false);
            circularPad.transform.localPosition = new Vector3(0f, floor + 0.65f, padZ);
            circularPad.transform.localScale = new Vector3(10f, 0.55f, 10f);
            circularPad.GetComponent<Renderer>().sharedMaterial = _matArmor;
            circularPad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int ring = 0; ring < 2; ring++)
            {
                float radius = ring == 0 ? 10.4f : 7.2f;
                int segments = ring == 0 ? 40 : 28;
                Material ringMat = ring == 0 ? matGuide : matWarm;
                for (int i = 0; i < segments; i++)
                {
                    float a1 = i * Mathf.PI * 2f / segments;
                    float a2 = (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, floor + 1.25f, padZ + Mathf.Sin(a1) * radius);
                    Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, floor + 1.25f, padZ + Mathf.Sin(a2) * radius);
                    Vector3 diff = p2 - p1;
                    var segment = MakeHangarPart(detail.transform, "Hangar_Circular_Pad_Ring", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, 0.14f, 0.28f), ringMat);
                    segment.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                }
            }
            for (int side = -1; side <= 1; side += 2)
                MakeHangarPart(detail.transform, "Hangar_Pad_H", new Vector3(side * 3.5f, floor + 1.28f, padZ), new Vector3(0.7f, 0.14f, 8f), matWarm);
            MakeHangarPart(detail.transform, "Hangar_Pad_H", new Vector3(0f, floor + 1.28f, padZ), new Vector3(7f, 0.14f, 0.7f), matWarm);
            MakeHangarPart(detail.transform, "Hangar_Backwall_Light", new Vector3(0f, 8f, length - 0.8f), new Vector3(26f, 0.7f, 0.3f), matGuide);

            for (float z = 18f; z < length; z += 28f)
            {
                var lightGo = new GameObject("Hangar_Deck_Light");
                lightGo.transform.SetParent(detail.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, -floor - 4f, z);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = z > padZ - 25f ? new Color(1f, 0.72f, 0.42f) : new Color(0.42f, 0.7f, 1f);
                light.range = 45f;
                light.intensity = 1.35f;
            }
        }

        private GameObject MakeHangarPart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            StripCollider(part);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }

        private void BuildTractorBeam(Transform entrance)
        {
            _tractorBeamLine = CreateBeamLine(entrance, "TractorBeam_Line", _matBeam, 2.1f);
            Material coreMat = _matBeamCore;
            if (coreMat == null)
            {
                coreMat = new Material(_matBeam) { name = "Station_TractorBeam_Core" };
                var coreColor = new Color(0.72f, 0.97f, 1f, 0.92f);
                coreMat.color = coreColor;
                if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", coreColor);
            }
            _tractorBeamCore = CreateBeamLine(entrance, "TractorBeam_Core", coreMat, 0.48f);
        }

        private LineRenderer CreateBeamLine(Transform entrance, string name, Material material, float width)
        {
            var beam = new GameObject(name);
            beam.transform.SetParent(entrance, false);
            var line = beam.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 13;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.55f, 0.7f), new Keyframe(1f, 0f));
            line.numCornerVertices = 4;
            line.numCapVertices = 4;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            beam.SetActive(false);
            return line;
        }

        private void BuildApproachGateGuides(Transform entrance)
        {
            float[] distances = { -22f, -46f, -78f };
            float[] scales = { 1.05f, 1.25f, 1.48f };
            var subtleMat = MakeEmitMat("MAT_Gate_Subtle", new Color(0.18f, 0.85f, 1.0f), 0.9f);

            for (int i = 0; i < distances.Length; i++)
            {
                var gateGo = new GameObject($"Approach_Gate_Ring_{i + 1}");
                gateGo.transform.SetParent(entrance, false);
                gateGo.transform.localPosition = new Vector3(0f, 0f, distances[i]);

                int segs = 6;
                float radius = 19f * scales[i];
                for (int s = 0; s < segs; s++)
                {
                    float a1 = s * Mathf.PI * 2f / segs;
                    float a2 = (s + 1) * Mathf.PI * 2f / segs;
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                    Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, Mathf.Sin(a2) * radius, 0f);
                    Vector3 mid = (p1 + p2) * 0.5f;
                    Vector3 diff = p2 - p1;

                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    beam.transform.SetParent(gateGo.transform, false);
                    beam.transform.localPosition = mid;
                    beam.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                    beam.transform.localScale = new Vector3(diff.magnitude, 0.55f, 0.55f);
                    StripCollider(beam);

                    var mr = beam.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = subtleMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _guidanceRenderers.Add(mr);
                }
            }
        }

        private void BuildStationLighting(Transform root)
        {
            var keyLightGo = new GameObject("Station_Key_Light");
            keyLightGo.transform.SetParent(root, false);
            keyLightGo.transform.localPosition = new Vector3(-110f, 95f, -150f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(0.95f, 0.96f, 1.0f);
            keyLight.range = 420f;
            keyLight.intensity = 3.2f;

            var rimLightGo = new GameObject("Station_Rim_Light");
            rimLightGo.transform.SetParent(root, false);
            rimLightGo.transform.localPosition = new Vector3(110f, -60f, 140f);
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.28f, 0.62f, 1.0f);
            rimLight.range = 400f;
            rimLight.intensity = 1.5f;
        }

        private void BuildHelixHangarLighting(Transform entrance)
        {
            float[] depths = { 18f, 48f, 78f, 108f };
            foreach (float depth in depths)
            {
                var lightGo = new GameObject($"Helix_Hangar_Light_{depth:F0}");
                lightGo.transform.SetParent(entrance, false);
                lightGo.transform.localPosition = new Vector3(0f, 10f, depth);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.48f, 0.72f, 1f);
                light.range = 43f;
                light.intensity = 2.8f;
                light.shadows = LightShadows.None;
            }

            var padLightGo = new GameObject("Helix_Landing_Pad_Light");
            padLightGo.transform.SetParent(entrance, false);
            padLightGo.transform.localPosition = new Vector3(0f, -5f, 110f);
            var padLight = padLightGo.AddComponent<Light>();
            padLight.type = LightType.Point;
            padLight.color = new Color(1f, 0.68f, 0.34f);
            padLight.range = 28f;
            padLight.intensity = 2.2f;
            padLight.shadows = LightShadows.None;

            var rearLightGo = new GameObject("Helix_Rear_Bulkhead_Light");
            rearLightGo.transform.SetParent(entrance, false);
            rearLightGo.transform.localPosition = new Vector3(0f, 1f, 121f);
            var rearLight = rearLightGo.AddComponent<Light>();
            rearLight.type = LightType.Point;
            rearLight.color = new Color(0.62f, 0.80f, 1f);
            rearLight.range = 32f;
            rearLight.intensity = 5f;
            rearLight.shadows = LightShadows.None;
        }

        private void SetupAnomalyMaterials(GameObject model)
        {
            var pbrHullDark = MakeLitMat("MAT_Anomaly_Hull_Dark", new Color(0.19f, 0.21f, 0.25f), 0.55f, 0.38f);
            var texBrushed = Resources.Load<Texture2D>("SpaceVR/Textures/TEX_Brushed_Albedo");
            var texBrushedN = Resources.Load<Texture2D>("SpaceVR/Textures/TEX_Brushed_Normal");
            if (texBrushed != null)
            {
                pbrHullDark.mainTexture = texBrushed;
                pbrHullDark.SetTexture("_BaseMap", texBrushed);
                pbrHullDark.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
            }
            if (texBrushedN != null)
            {
                pbrHullDark.EnableKeyword("_NORMALMAP");
                pbrHullDark.SetTexture("_BumpMap", texBrushedN);
                pbrHullDark.SetFloat("_BumpScale", 0.5f);
                pbrHullDark.SetTextureScale("_BumpMap", new Vector2(8f, 8f));
            }

            var pbrStripesRed = MakeLitMat("MAT_Anomaly_Stripes_Red", new Color(0.42f, 0.07f, 0.08f), 0.30f, 0.38f);
            var pbrMachinery = MakeLitMat("MAT_Anomaly_Machinery", new Color(0.08f, 0.09f, 0.12f), 0.78f, 0.40f);
            var emitPortal = MakeEmitMat("MAT_Anomaly_Portal_Glow", new Color(0.18f, 0.85f, 1.0f), 0.55f);
            var emitGreen = MakeEmitMat("MAT_Anomaly_Green", new Color(0.15f, 0.90f, 0.35f), 0.65f);
            var emitEngine = MakeEmitMat("MAT_Anomaly_Engine_Glow", new Color(1.0f, 0.48f, 0.06f), 2.5f);
            var emitAmber = MakeEmitMat("MAT_Anomaly_Amber_Light", new Color(0.95f, 0.72f, 0.2f), 1.5f);
            var emitWindows = MakeEmitMat("MAT_Anomaly_Windows", new Color(0.95f, 0.80f, 0.35f), 1.3f);

            var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in renderers)
            {
                var sharedMats = mr.sharedMaterials;
                for (int i = 0; i < sharedMats.Length; i++)
                {
                    var m = sharedMats[i];
                    if (m == null) continue;
                    string name = m.name;
                    if (name.Contains("Stripes_Red") || name.Contains("Red")) sharedMats[i] = pbrStripesRed;
                    else if (name.Contains("Hull_White") || name.Contains("White")) sharedMats[i] = pbrHullDark;
                    else if (name.Contains("Portal_Glow") || name.Contains("Accent")) sharedMats[i] = emitPortal;
                    else if (name.Contains("Engine_Glow") || name.Contains("Flame")) sharedMats[i] = emitEngine;
                    else if (name.Contains("Windows") || name.Contains("Window")) sharedMats[i] = emitWindows;
                    else if (name.Contains("Amber")) sharedMats[i] = emitAmber;
                    else if (name.Contains("Green") || name.Contains("Guidance"))
                    {
                        sharedMats[i] = emitGreen;
                        _guidanceRenderers.Add(mr);
                    }
                    else if (name.Contains("Machinery") || name.Contains("Deck") || name.Contains("Body") || name.Contains("Rear")) sharedMats[i] = pbrMachinery;
                }
                mr.sharedMaterials = sharedMats;
            }
        }

        private void BuildHolographicWaypoint(Transform entrance)
        {
            _waypointGo = new GameObject("Station_Holo_Waypoint");
            _waypointGo.transform.SetParent(entrance, false);
            _waypointGo.transform.localPosition = new Vector3(0f, 110f, 0f);

            var canvas = _waypointGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = _waypointGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(500f, 160f);
            rt.localScale = Vector3.one * 0.15f;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            _waypointText = tgo.GetComponent<Text>();
            _waypointText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _waypointText.alignment = TextAnchor.MiddleCenter;
            _waypointText.color = _matAccent.GetColor("_EmissionColor");
            _waypointText.supportRichText = true;
            _waypointText.text = "⬡ КОСМИЧЕСКАЯ АНОМАЛИЯ\n[ 1600 М ]";
        }

        private void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private void BuildStationParticles(Transform entrance, Transform stationRoot)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material pMat = null;
            if (sh != null)
            {
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var pix = new Color[32 * 32];
                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float dx = (x - 15.5f) / 15.5f;
                        float dy = (y - 15.5f) / 15.5f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        pix[y * 32 + x] = new Color(1f, 1f, 1f, a * a * a);
                    }
                }
                tex.SetPixels(pix); tex.Apply();

                pMat = new Material(sh);
                pMat.mainTexture = tex; pMat.SetTexture("_BaseMap", tex);
                pMat.SetFloat("_Surface", 1f); pMat.SetFloat("_Blend", 2f);
                pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                pMat.SetInt("_ZWrite", 0);
                pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pMat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                pMat.renderQueue = 3000;
            }

            var tractorGo = new GameObject("TractorBeam_Particles");
            tractorGo.transform.SetParent(entrance, false);
            tractorGo.transform.localPosition = Vector3.zero;
            tractorGo.transform.localRotation = Quaternion.identity;

            var ps = tractorGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 2.4f;
            main.startSpeed = 36f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.40f, 1.15f);
            main.startColor = new Color(0.22f, 0.92f, 1.0f, 0.50f);
            main.maxParticles = 240;

            var em = ps.emission;
            em.rateOverTime = 85f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 12f;
            shape.radiusThickness = 0.85f;

            var psr = tractorGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.08f;
            psr.lengthScale = 2.5f;
            if (pMat != null) psr.sharedMaterial = pMat;
            _tractorParticles = ps;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var enginePositions = new[]
            {
                new Vector3(-20f, -8f, 145f), new Vector3(-20f, 10f, 145f),
                new Vector3(20f, -8f, 145f), new Vector3(20f, 10f, 145f)
            };
            foreach (Vector3 enginePosition in enginePositions)
            {
                var engGo = new GameObject("Anomaly_Engine_Plume");
                engGo.transform.SetParent(stationRoot, false);
                engGo.transform.localPosition = enginePosition;
                engGo.transform.localRotation = Quaternion.identity;

                var eps = engGo.AddComponent<ParticleSystem>();
                var emain = eps.main;
                emain.simulationSpace = ParticleSystemSimulationSpace.Local;
                emain.startLifetime = 0.9f;
                emain.startSpeed = 22f;
                emain.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
                emain.startColor = new Color(0.12f, 0.72f, 1f, 0.38f);
                emain.maxParticles = 80;

                var eem = eps.emission; eem.rateOverTime = 30f;
                var esh = eps.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 4f; esh.radius = 2.6f;
                var epsr = engGo.GetComponent<ParticleSystemRenderer>();
                if (pMat != null) epsr.sharedMaterial = pMat;
            }
        }
    }
}
