using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceVR.EditorTools
{
    public static partial class SpaceVRPrefabBaker
    {
        private static DataBeaconView BakeDataBeaconPrefab(BakedMaterials mats)
        {
            var root = new GameObject("DataBeacon");
            var view = root.AddComponent<DataBeaconView>();

            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "Beacon_Core";
            StripColliderImmediate(core);
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = new Vector3(3.2f, 12f, 3.2f);
            var coreMr = core.GetComponent<Renderer>();
            coreMr.sharedMaterial = mats.armor;
            coreMr.shadowCastingMode = ShadowCastingMode.Off;

            for (int side = -1; side <= 1; side += 2)
            {
                var pylon = MakeCubePart(root.transform, "Beacon_Pylon", new Vector3(side * 6.5f, 0f, 0f), new Vector3(1.8f, 16f, 2.2f), mats.hull);
                var strip = MakeCubePart(pylon.transform, "Beacon_Status_Strip", Vector3.zero, new Vector3(1.15f, 0.85f, 1.15f), mats.warning);
                view.statusRenderers.Add(strip.GetComponent<Renderer>());
            }

            var ringGo = new GameObject("Beacon_Scanner_Ring");
            ringGo.transform.SetParent(root.transform, false);
            view.scannerRing = ringGo.transform;

            const int segs = 8;
            const float ringR = 14f;
            for (int s = 0; s < segs; s++)
            {
                float a1 = s * Mathf.PI * 2f / segs;
                float a2 = (s + 1) * Mathf.PI * 2f / segs;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * ringR, 0f, Mathf.Sin(a1) * ringR);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * ringR, 0f, Mathf.Sin(a2) * ringR);
                Vector3 diff = p2 - p1;
                var seg = MakeCubePart(ringGo.transform, "Ring_Seg", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, 0.7f, 0.7f), mats.warning);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                view.statusRenderers.Add(seg.GetComponent<Renderer>());
            }

            var zoneGo = new GameObject("Beacon_Scan_Zone");
            zoneGo.transform.SetParent(root.transform, false);
            const int zoneSegs = 12;
            const float zoneR = 38f;
            for (int s = 0; s < zoneSegs; s++)
            {
                float a1 = s * Mathf.PI * 2f / zoneSegs;
                float a2 = (s + 1) * Mathf.PI * 2f / zoneSegs;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * zoneR, Mathf.Sin(a1) * zoneR, 0f);
                Vector3 p2 = new Vector3(Mathf.Cos(a2) * zoneR, Mathf.Sin(a2) * zoneR, 0f);
                Vector3 diff = p2 - p1;
                var seg = MakeCubePart(zoneGo.transform, "Zone_Seg", (p1 + p2) * 0.5f, new Vector3(diff.magnitude * 0.75f, 0.45f, 0.45f), mats.warning);
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                view.statusRenderers.Add(seg.GetComponent<Renderer>());
            }

            var lightGo = new GameObject("Beacon_Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 14f, 0f);
            view.beaconLight = lightGo.AddComponent<Light>();
            view.beaconLight.type = LightType.Point;
            view.beaconLight.color = new Color(1f, 0.65f, 0.2f);
            view.beaconLight.range = 160f;
            view.beaconLight.intensity = 2.5f;

            var wpGo = new GameObject("Beacon_Waypoint");
            wpGo.transform.SetParent(root.transform, false);
            wpGo.transform.localPosition = new Vector3(0f, 36f, 0f);
            var canvas = wpGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = wpGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(460f, 150f);
            rt.localScale = Vector3.one * 0.14f;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            var txt = tgo.GetComponent<UnityEngine.UI.Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.2f, 0.9f, 1f);
            txt.supportRichText = true;
            txt.text = "◈ МАЯК";

            view.waypoint = wpGo.transform;
            view.waypointText = txt;

            var saved = PrefabUtility.SaveAsPrefabAsset(root, BeaconPrefabPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<DataBeaconView>();
        }

        private static StationView BakeStationPrefab(BakedMaterials mats, Texture2D glowTex)
        {
            var root = new GameObject("Station_Orion7");
            var view = root.AddComponent<StationView>();

            var portalGo = new GameObject("Hangar_Entrance");
            portalGo.transform.SetParent(root.transform, false);
            view.hangarEntrance = portalGo.transform;

            var helixPrefab = Resources.Load<GameObject>("SpaceVR/Models/Helix_Gate_Station");
            if (helixPrefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(helixPrefab, portalGo.transform);
                model.name = "Helix_Gate_Station";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                foreach (var col in model.GetComponentsInChildren<Collider>(true)) StripColliderImmediate(col.gameObject);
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
                        view.stationColliders.Add(mc);
                    }
                }
                view.rotatingRing = CockpitControlsAnimator.FindDeep(model.transform, "Anomaly_Belt");
            }
            else
            {
                Debug.LogError("[SpaceVRPrefabBaker] Helix_Gate_Station не найдена в Resources/SpaceVR/Models.");
            }

            var landingPad = new GameObject("Hangar_Landing_Pad");
            landingPad.transform.SetParent(portalGo.transform, false);
            landingPad.transform.localPosition = new Vector3(0f, -15.075f, 110f);
            view.landingPad = landingPad.transform;

            // Свет фасада
            CreatePointLight(root.transform, "Station_Key_Light", new Vector3(-110f, 95f, -150f), new Color(0.95f, 0.96f, 1.0f), 420f, 3.2f);
            CreatePointLight(root.transform, "Station_Rim_Light", new Vector3(110f, -60f, 140f), new Color(0.28f, 0.62f, 1.0f), 400f, 1.5f);

            // Свет ангара
            foreach (float depth in new[] { 18f, 48f, 78f, 108f })
                CreatePointLight(portalGo.transform, $"Helix_Hangar_Light_{depth:F0}", new Vector3(0f, 10f, depth), new Color(0.48f, 0.72f, 1f), 43f, 2.8f);
            CreatePointLight(portalGo.transform, "Helix_Landing_Pad_Light", new Vector3(0f, -5f, 110f), new Color(1f, 0.68f, 0.34f), 28f, 2.2f);
            CreatePointLight(portalGo.transform, "Helix_Rear_Bulkhead_Light", new Vector3(0f, 1f, 121f), new Color(0.62f, 0.80f, 1f), 32f, 5f);

            // Направляющие кольца захода
            float[] distances = { -22f, -46f, -78f };
            float[] scales = { 1.05f, 1.25f, 1.48f };
            for (int i = 0; i < distances.Length; i++)
            {
                var gateGo = new GameObject($"Approach_Gate_Ring_{i + 1}");
                gateGo.transform.SetParent(portalGo.transform, false);
                gateGo.transform.localPosition = new Vector3(0f, 0f, distances[i]);
                float radius = 19f * scales[i];
                for (int s = 0; s < 6; s++)
                {
                    float a1 = s * Mathf.PI * 2f / 6;
                    float a2 = (s + 1) * Mathf.PI * 2f / 6;
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                    Vector3 p2 = new Vector3(Mathf.Cos(a2) * radius, Mathf.Sin(a2) * radius, 0f);
                    Vector3 diff = p2 - p1;
                    var seg = MakeCubePart(gateGo.transform, "Gate_Seg", (p1 + p2) * 0.5f, new Vector3(diff.magnitude, 0.55f, 0.55f), mats.gateSubtle);
                    seg.transform.localRotation = Quaternion.FromToRotation(Vector3.right, diff);
                    view.guidanceRenderers.Add(seg.GetComponent<Renderer>());
                }
            }

            // Втягивающий луч
            view.tractorBeamLine = CreateBeamLine(portalGo.transform, "TractorBeam_Line", mats.beam, 2.1f);
            view.tractorBeamCore = CreateBeamLine(portalGo.transform, "TractorBeam_Core", mats.beamCore, 0.48f);

            // Частицы втягивающего луча
            var tractorGo = new GameObject("TractorBeam_Particles");
            tractorGo.transform.SetParent(portalGo.transform, false);
            var ps = tractorGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 2.4f;
            main.startSpeed = 36f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.40f, 1.15f);
            main.startColor = new Color(0.22f, 0.92f, 1.0f, 0.50f);
            main.maxParticles = 240;
            var em = ps.emission; em.rateOverTime = 85f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 0f; shape.radius = 12f; shape.radiusThickness = 0.85f;
            var psr = tractorGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.08f;
            psr.lengthScale = 2.5f;
            psr.sharedMaterial = mats.cockpitGlow;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            view.tractorParticles = ps;

            // Ионные факелы двигателей станции
            var enginePositions = new[]
            {
                new Vector3(-20f, -8f, 145f), new Vector3(-20f, 10f, 145f),
                new Vector3(20f, -8f, 145f), new Vector3(20f, 10f, 145f)
            };
            foreach (Vector3 engPos in enginePositions)
            {
                var engGo = new GameObject("Anomaly_Engine_Plume");
                engGo.transform.SetParent(root.transform, false);
                engGo.transform.localPosition = engPos;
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
                engGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats.cockpitGlow;
            }

            // Зелёная вспышка прилёта
            var flashGo = new GameObject("Arrival_Green_Flash");
            flashGo.transform.SetParent(portalGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0f, 10f, 15f);
            view.greenFlashLight = flashGo.AddComponent<Light>();
            view.greenFlashLight.type = LightType.Point;
            view.greenFlashLight.color = new Color(0.12f, 1f, 0.35f);
            view.greenFlashLight.range = 140f;
            view.greenFlashLight.intensity = 12f;
            view.greenFlashLight.enabled = false;

            // 3D-маркер станции
            var wpGo = new GameObject("Station_Holo_Waypoint");
            wpGo.transform.SetParent(root.transform, false);
            wpGo.transform.localPosition = new Vector3(0f, 110f, 0f);
            var canvas = wpGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var wrt = wpGo.GetComponent<RectTransform>();
            wrt.sizeDelta = new Vector2(500f, 160f);
            wrt.localScale = Vector3.one * 0.15f;
            var tgo = new GameObject("Text", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(wrt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var txt = tgo.GetComponent<UnityEngine.UI.Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = mats.accent.GetColor("_EmissionColor");
            txt.supportRichText = true;
            txt.text = "⬡ СТАНЦИЯ «ОРИОН-7»\n[ 4000 М ]";
            view.waypointRoot = wpGo;
            view.waypointText = txt;

            var saved = PrefabUtility.SaveAsPrefabAsset(root, StationPrefabPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<StationView>();
        }

        // =========================================================================
        // 4. МЕНЮ, КОРАБЛЬ, РИГ И МИР
        // =========================================================================

        private static GameObject BakeMenuPrefab(TMP_FontAsset fontAsset)
        {
            var helperGo = new GameObject("_TempMenuBaker");
            var mgr = helperGo.AddComponent<GameMenuManager>();
            var canvasGo = new GameObject("VR_MenuCanvas");
            mgr.BuildMenuHierarchyInto(canvasGo);

            if (fontAsset != null)
            {
                foreach (var tmp in canvasGo.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    tmp.font = fontAsset;
                }
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(canvasGo, MenuPrefabPath);
            Object.DestroyImmediate(canvasGo);
            Object.DestroyImmediate(helperGo);
            return prefab;
        }

        private static GameObject BakeShipPlayablePrefab(BakedMaterials mats, GameObject menuPrefab)
        {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShipBasePrefabPath);
            var shipInstance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            shipInstance.name = "Ship_Playable";

            var shipRoot = FlightSceneBuilder.FindDeep(shipInstance.transform, "Ship_Root") ?? shipInstance.transform;
            var eye = FlightSceneBuilder.FindDeep(shipInstance.transform, "PILOT_EyePoint");
            var wheel = FlightSceneBuilder.FindDeep(shipInstance.transform, "CTRL_Wheel");

            var ctrl = GetOrAdd<ShipFlightController>(shipRoot.gameObject);
            ctrl.eyePoint = eye;
            ctrl.wheel = wheel;
            FlightSceneBuilder.AddHullCollider(shipRoot);

            Vector3 fwd = Vector3.forward;
            if (eye != null && wheel != null)
            {
                var f = Vector3.ProjectOnPlane(wheel.position - eye.position, Vector3.up);
                if (f.sqrMagnitude > 1e-4f) fwd = f.normalized;
            }
            ctrl.localForward = shipRoot.InverseTransformDirection(fwd);
            ctrl.localUp = shipRoot.InverseTransformDirection(Vector3.up);

            var wheelInput = GetOrAdd<MozaShipInput>(shipRoot.gameObject);
            wheelInput.ship = ctrl;
            var thrustInput = GetOrAdd<ThrustMasterInput>(shipRoot.gameObject);
            thrustInput.ship = ctrl;
            var inputMgr = GetOrAdd<InputManager>(shipRoot.gameObject);
            inputMgr.mozaInput = wheelInput;
            inputMgr.thrustmasterInput = thrustInput;
            inputMgr.useThrustmaster = true;

            var anim = GetOrAdd<CockpitControlsAnimator>(shipRoot.gameObject);
            anim.ship = ctrl;
            anim.wheelInput = wheelInput;
            if (wheel != null)
                anim.wheelNormalLocal = wheel.InverseTransformDirection(CockpitControlsAnimator.WheelNormal(wheel, eye));

            GetOrAdd<ShipDamage>(shipRoot.gameObject);
            var lighting = GetOrAdd<CockpitLighting>(shipRoot.gameObject);
            lighting.ship = ctrl;
            var gauges = GetOrAdd<CockpitGauges>(shipRoot.gameObject);
            gauges.ship = ctrl;
            GetOrAdd<EngineAudio>(shipRoot.gameObject);

            var effects = GetOrAdd<CockpitEffects>(shipRoot.gameObject);
            effects.ship = ctrl;
            effects.particleMaterial = mats.cockpitGlow;
            effects.EnsureBuilt(ctrl);

            var hud = GetOrAdd<CockpitHUD>(shipRoot.gameObject);
            hud.ship = ctrl;
            hud.Build(shipRoot);

            var holo = GetOrAdd<HolographicCourseHUD>(shipRoot.gameObject);
            holo.ship = ctrl;

            GetOrAdd<CockpitSeatModel>(shipRoot.gameObject);

            GetOrAdd<IntroTransitionController>(shipRoot.gameObject);
            var menu = GetOrAdd<GameMenuManager>(shipRoot.gameObject);
            menu.ship = ctrl;
            menu.menuCanvasPrefab = menuPrefab;

            var saved = PrefabUtility.SaveAsPrefabAsset(shipInstance, ShipPlayablePrefabPath);
            Object.DestroyImmediate(shipInstance);
            return saved;
        }

        private static GameObject BakePilotRigPrefab()
        {
            var rig = FlightSceneBuilder.CreateRig(out var cam);
            rig.name = "XR_PilotRig";
            rig.transform.localScale = Vector3.one;

            GetOrAdd<CockpitXROriginFollower>(rig);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            if (cam.transform.parent != null && cam.transform.parent != rig.transform)
                cam.transform.parent.localPosition = Vector3.zero;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 70000f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (cam.GetComponent<DesktopFallbackLook>() == null) cam.gameObject.AddComponent<DesktopFallbackLook>();
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            var saved = PrefabUtility.SaveAsPrefabAsset(rig, PilotRigPrefabPath);
            Object.DestroyImmediate(rig);
            return saved;
        }

        private static GameObject BakeAsteroidFieldPrefab()
        {
            var go = new GameObject("AsteroidField");
            var field = go.AddComponent<AsteroidField>();
            field.entries = FlightSceneBuilder.BuildEntries();
            var saved = PrefabUtility.SaveAsPrefabAsset(go, AsteroidFieldPrefabPath);
            Object.DestroyImmediate(go);
            return saved;
        }

        private static GameObject BakeSpaceDustPrefab()
        {
            var go = new GameObject("SpaceDust");
            go.AddComponent<ParticleSystem>();
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = FlightSceneBuilder.GetDustMaterial();
            go.AddComponent<SpaceDust>();
            var saved = PrefabUtility.SaveAsPrefabAsset(go, SpaceDustPrefabPath);
            Object.DestroyImmediate(go);
            return saved;
        }

        private static GameObject BakeWorldSystemsPrefab(MissionConfig config, StationView stationPrefab, DataBeaconView beaconPrefab, BakedMaterials mats)
        {
            var sys = new GameObject("WorldSystems");
            sys.AddComponent<FloatingOrigin>();
            sys.AddComponent<PlatformMotionCue>();

            var mission = sys.AddComponent<ReactorDeliveryMission>();
            mission.missionConfig = config;
            mission.stationPrefab = stationPrefab;
            mission.beaconPrefab = beaconPrefab;
            mission.matHullAsset = mats.hull;
            mission.matArmorAsset = mats.armor;
            mission.matWhiteAsset = mats.white;
            mission.matAccentAsset = mats.accent;
            mission.matGreenAsset = mats.green;
            mission.matWarningAsset = mats.warning;
            mission.matHazardAsset = mats.hazard;
            mission.matSolarAsset = mats.solar;
            mission.matBeamAsset = mats.beam;
            mission.matBeamCoreAsset = mats.beamCore;
            mission.matRouteAsset = mats.route;
            mission.matDataLinkAsset = mats.dataLink;
            mission.matVrFadeAsset = mats.vrFade;

            var course = sys.AddComponent<RingCourse>();
            course.enabled = false;

            var saved = PrefabUtility.SaveAsPrefabAsset(sys, WorldSystemsPrefabPath);
            Object.DestroyImmediate(sys);
            return saved;
        }

        // =========================================================================
        // 5. СБОРКА СЦЕНЫ FLIGHT.UNITY ИЗ ЗАПЕЧЁННЫХ ПРЕФАБОВ
        // =========================================================================

        private static void RebuildFlightScene(
            GameObject shipPlayablePrefab,
            GameObject pilotRigPrefab,
            GameObject worldSystemsPrefab,
            GameObject asteroidFieldPrefab,
            GameObject spaceDustPrefab,
            GameObject hapticsRigPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.1f;
            sun.color = new Color(1f, 0.96f, 0.92f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(18f, -58f, 0f);

            RenderSettings.skybox = FlightSceneBuilder.GetSkyMaterial();
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.018f, 0.022f, 0.036f);
            RenderSettings.fog = false;

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = FlightSceneBuilder.GetVolumeProfile();

            var shipGo = (GameObject)PrefabUtility.InstantiatePrefab(shipPlayablePrefab, scene);
            shipGo.name = "Ship";
            var shipRoot = FlightSceneBuilder.FindDeep(shipGo.transform, "Ship_Root") ?? shipGo.transform;
            var ctrl = shipRoot.GetComponent<ShipFlightController>();
            var eye = FlightSceneBuilder.FindDeep(shipGo.transform, "PILOT_EyePoint");
            var wheel = FlightSceneBuilder.FindDeep(shipGo.transform, "CTRL_Wheel");

            Vector3 fwd = Vector3.forward;
            if (eye != null && wheel != null)
            {
                var f = Vector3.ProjectOnPlane(wheel.position - eye.position, Vector3.up);
                if (f.sqrMagnitude > 1e-4f) fwd = f.normalized;
            }

            // XR Origin остаётся корневым объектом сцены с единичным масштабом
            var rigGo = (GameObject)PrefabUtility.InstantiatePrefab(pilotRigPrefab, scene);
            rigGo.name = "XR Origin (Pilot)";
            rigGo.transform.SetParent(null, true);
            rigGo.transform.position = eye != null ? eye.position : shipRoot.position + Vector3.up * 1.2f;
            rigGo.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            rigGo.transform.localScale = Vector3.one;
            var follower = rigGo.GetComponent<CockpitXROriginFollower>();
            follower.ship = ctrl;
            follower.eyePoint = eye;
            var cam = rigGo.GetComponentInChildren<Camera>(true);

            var worldGo = (GameObject)PrefabUtility.InstantiatePrefab(worldSystemsPrefab, scene);
            worldGo.name = "World Systems";
            worldGo.GetComponent<FloatingOrigin>().target = shipRoot;
            worldGo.GetComponent<PlatformMotionCue>().ship = ctrl;
            worldGo.GetComponent<ReactorDeliveryMission>().ship = ctrl;
            worldGo.GetComponent<RingCourse>().ship = ctrl;

            var fieldGo = (GameObject)PrefabUtility.InstantiatePrefab(asteroidFieldPrefab, scene);
            fieldGo.name = "Asteroid Field";
            fieldGo.GetComponent<AsteroidField>().player = shipRoot;

            var dustGo = (GameObject)PrefabUtility.InstantiatePrefab(spaceDustPrefab, scene);
            dustGo.name = "Space Dust";
            if (cam != null) dustGo.GetComponent<SpaceDust>().follow = cam.transform;

            var hapticsGo = (GameObject)PrefabUtility.InstantiatePrefab(hapticsRigPrefab, scene);
            hapticsGo.name = "HapticsRig";

            FlightSceneBuilder.EnsureBhapticsInitializer(scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Selection.activeGameObject = shipRoot.gameObject;
        }

        // =========================================================================
        // ВСПОМОГАТЕЛЬНЫЕ ХЕЛПЕРЫ
        // =========================================================================

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static GameObject MakeCubePart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            StripColliderImmediate(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var mr = go.GetComponent<Renderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void CreatePointLight(Transform parent, string name, Vector3 localPos, Color col, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static LineRenderer CreateBeamLine(Transform parent, string name, Material mat, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 13;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.55f, 0.7f), new Keyframe(1f, 0f));
            line.numCornerVertices = 4;
            line.numCapVertices = 4;
            line.sharedMaterial = mat;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            go.SetActive(false);
            return line;
        }

        private static void StripColliderImmediate(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }
    }
}
