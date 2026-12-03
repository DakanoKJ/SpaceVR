// SpaceVR — сборщик сцены полёта.
// Меню: SpaceVR → Создать сцену полёта. Сцена сохраняется в Assets/SpaceVR/Scenes/Flight.unity.
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpaceVR.EditorTools
{
    public static class FlightSceneBuilder
    {
        const string Root = "Assets/SpaceVR";
        const string ScenePath = Root + "/Scenes/Flight.unity";
        const string SkyTexPath = Root + "/Textures/Starfield.png";
        const string SkyMatPath = Root + "/Materials/SKY_Starfield.mat";
        const string DustMatPath = Root + "/Materials/FX_Dust.mat";
        const string VolumePath = Root + "/Settings/SpaceVolume.asset";
        const string BhapticsPrefabPath = "Assets/Bhaptics/SDK2/Prefabs/[bhaptics].prefab";

        [MenuItem("SpaceVR/Создать сцену полёта")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SpaceVRPrefabBaker.BakeAll();
        }

        /// <summary>
        /// Добавляет SDK initializer в текущую Flight-сцену. Объект должен оставаться
        /// корневым: bHaptics SDK вызывает DontDestroyOnLoad при инициализации.
        /// </summary>
        [MenuItem("SpaceVR/Добавить bHaptics initializer в Flight")]
        public static void AddBhapticsInitializerToFlightScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            if (EnsureBhapticsInitializer(scene))
                EditorSceneManager.SaveScene(scene, ScenePath);
        }

        [MenuItem("SpaceVR/Исправить масштаб VR-кабины")]
        public static void FixCockpitXROriginScale()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var ship = Object.FindAnyObjectByType<SpaceVR.ShipFlightController>();
            if (ship == null)
            {
                Debug.LogError("[SpaceVR] Не найден ShipFlightController для XR Origin.");
                return;
            }

            var rig = FindDeep(ship.transform, "XR Origin (Pilot)");
            if (rig == null) rig = GameObject.Find("XR Origin (Pilot)")?.transform;
            if (rig == null)
            {
                Debug.LogError("[SpaceVR] Не найден XR Origin (Pilot) в Flight-сцене.");
                return;
            }

            Undo.RecordObject(rig, "Fix cockpit XR origin scale");
            rig.SetParent(null, true);
            rig.localScale = Vector3.one;

            var follower = rig.GetComponent<SpaceVR.CockpitXROriginFollower>();
            if (follower == null) follower = Undo.AddComponent<SpaceVR.CockpitXROriginFollower>(rig.gameObject);
            follower.ship = ship;
            follower.eyePoint = ship.eyePoint ?? FindDeep(ship.transform, "PILOT_EyePoint");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[SpaceVR] XR Origin вынесен из масштабируемого корня корабля и привязан к точке глаз.");
        }

        internal static bool EnsureBhapticsInitializer(Scene scene)
        {
            if (scene.GetRootGameObjects().Any(go => go.name == "[bhaptics]"))
                return false;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BhapticsPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[SpaceVR] bHaptics SDK не установлен; пропускаю prefab [bhaptics].");
                return false;
            }

            var instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (instance == null) return false;

            instance.name = "[bhaptics]";
            Debug.Log("[SpaceVR] Добавлен корневой bHaptics initializer в Flight-сцену.");
            return true;
        }

        // ---------- Пилот ----------

        internal static GameObject CreateRig(out Camera cam)
        {
            // 1) Готовый XR Origin из Starter Assets (с контроллерами) — без перемещения стиками
            var path = AssetDatabase.FindAssets("t:Prefab XR Origin")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.Contains("Starter Assets") && Path.GetFileName(p) == "XR Origin (XR Rig).prefab");
            if (path != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                go.name = "XR Origin (Pilot)";
                var loco = FindDeep(go.transform, "Locomotion");
                if (loco != null) loco.gameObject.SetActive(false);         // пилот сидит: никакой ходьбы стиками
                foreach (var cc in go.GetComponentsInChildren<CharacterController>(true)) cc.enabled = false;
                var xo = go.GetComponent<XROrigin>();
                if (xo != null)
                {
                    xo.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;   // сидячий режим
                    xo.CameraYOffset = 0f;
                    cam = xo.Camera;
                    if (cam != null) return go;
                }
                Object.DestroyImmediate(go);
            }

            // 2) Минимальный риг: только голова
            var rig = new GameObject("XR Origin (Pilot)");
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(rig.transform, false);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset.transform, false);
            cam = camGo.AddComponent<Camera>();
            var tpd = camGo.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("Head Position", binding: "<XRHMD>/centerEyePosition"));
            tpd.rotationInput = new InputActionProperty(new InputAction("Head Rotation", binding: "<XRHMD>/centerEyeRotation"));
            var origin = rig.AddComponent<XROrigin>();
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 0f;
            Debug.Log("[SpaceVR] Starter Assets не найдены — создан минимальный XR-риг (без контроллеров). " +
                      "Package Manager → XR Interaction Toolkit → Samples → Starter Assets → Import, затем пересоберите сцену.");
            return rig;
        }

        // ---------- Корабль ----------

        internal static void AddHullCollider(Transform shipRoot)
        {
            if (shipRoot.GetComponent<BoxCollider>() != null) return;
            var rs = shipRoot.GetComponentsInChildren<Renderer>()
                .Where(r => r.name.StartsWith("SHIP_Nose") || r.name.StartsWith("SHIP_ForwardHull") || r.name.StartsWith("SHIP_Fuselage"))
                .ToArray();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var box = shipRoot.gameObject.AddComponent<BoxCollider>();
            box.center = shipRoot.InverseTransformPoint(b.center);
            var s = shipRoot.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }

        // ---------- Астероиды ----------

        internal static SpaceVR.AsteroidField.Entry[] BuildEntries()
        {
            var entries = new System.Collections.Generic.List<SpaceVR.AsteroidField.Entry>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab AST_", new[] { Root + "/Prefabs" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(p);
                var e = new SpaceVR.AsteroidField.Entry { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p) };
                if (name.Contains("Large")) { e.count = 6; e.scaleRange = new Vector2(0.8f, 1.6f); }
                else if (name.Contains("Medium")) { e.count = 25; e.scaleRange = new Vector2(0.7f, 1.5f); }
                else { e.count = 60; e.scaleRange = new Vector2(0.6f, 1.6f); }
                entries.Add(e);
            }
            return entries.ToArray();
        }

        // ---------- Материалы и настройки ----------

        internal static Material GetDustMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(DustMatPath);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            m = new Material(sh);
            m.SetColor("_BaseColor", new Color(0.8f, 0.9f, 1f, 1f));
            AssetDatabase.CreateAsset(m, DustMatPath);
            return m;
        }

        internal static VolumeProfile GetVolumeProfile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, VolumePath);

            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            AssetDatabase.AddObjectToAsset(bloom, p);

            var tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            AssetDatabase.AddObjectToAsset(tm, p);

            AssetDatabase.SaveAssets();
            return p;
        }

        internal static Material GetSkyMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (m != null) return m;
            if (!File.Exists(SkyTexPath)) GenerateStarfield(SkyTexPath, 4096, 2048, 20251015);
            AssetDatabase.ImportAsset(SkyTexPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(SkyTexPath);
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.mipmapEnabled = false;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();

            m = new Material(Shader.Find("Skybox/Panoramic"));
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexPath));
            m.SetFloat("_Mapping", 1f);     // широта-долгота
            m.SetFloat("_ImageType", 0f);   // 360°
            m.SetFloat("_Exposure", 1f);
            AssetDatabase.CreateAsset(m, SkyMatPath);
            return m;
        }

        /// <summary>Процедурное звёздное небо (equirectangular): звёзды + полоса «млечного пути» + туманность.</summary>
        static void GenerateStarfield(string path, int w, int h, int seed)
        {
            var rnd = new System.Random(seed);
            var px = new Color[w * h];
            var band = new Vector3(0.35f, 1f, 0.25f).normalized;   // нормаль плоскости галактики

            try
            {
                // Туманность и свечение полосы
                for (int y = 0; y < h; y++)
                {
                    if (y % 64 == 0) EditorUtility.DisplayProgressBar("SpaceVR", "Генерация звёздного неба…", 0.8f * y / h);
                    float lat = ((y + 0.5f) / h - 0.5f) * Mathf.PI;
                    for (int x = 0; x < w; x++)
                    {
                        float lon = ((x + 0.5f) / w - 0.5f) * 2f * Mathf.PI;
                        var d = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                        float g = Vector3.Dot(d, band);
                        float glow = Mathf.Exp(-g * g / 0.02f);
                        float n1 = Mathf.PerlinNoise(d.x * 2.5f + 11f, d.y * 2.5f + 7f) * Mathf.PerlinNoise(d.z * 2.5f + 3f, d.y * 2.5f + 19f);
                        float n2 = Mathf.PerlinNoise(d.x * 7f + 31f, d.z * 7f + 5f) * Mathf.PerlinNoise(d.y * 7f + 13f, d.x * 7f + 2f);
                        float neb = Mathf.Clamp01(n1 * 1.8f - 0.25f) * (0.35f + 0.65f * glow) + n2 * 0.25f * glow;
                        var col = Color.Lerp(new Color(0.05f, 0.03f, 0.12f), new Color(0.05f, 0.12f, 0.2f), n2) * neb * 0.55f
                                  + new Color(0.06f, 0.055f, 0.07f) * glow * 0.6f;
                        col.a = 1f;
                        px[y * w + x] = col;
                    }
                }

                // Звёзды
                EditorUtility.DisplayProgressBar("SpaceVR", "Звёзды…", 0.85f);
                int stars = 26000;
                for (int i = 0; i < stars; i++)
                {
                    var d = new Vector3((float)Gauss(rnd), (float)Gauss(rnd), (float)Gauss(rnd)).normalized;
                    float g = Vector3.Dot(d, band);
                    if (rnd.NextDouble() > 0.3 + 0.7 * Mathf.Exp(-g * g / 0.03f)) continue;   // гуще в полосе
                    float u = 0.5f + Mathf.Atan2(d.x, d.z) / (2f * Mathf.PI);
                    float v = 0.5f + Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI;
                    int sx = Mathf.Clamp((int)(u * w), 0, w - 1), sy = Mathf.Clamp((int)(v * h), 0, h - 1);
                    float b = Mathf.Pow((float)rnd.NextDouble(), 6f) * 2.2f + 0.15f;
                    float t = (float)rnd.NextDouble();
                    var tint = t < 0.15f ? new Color(1f, 0.75f, 0.55f) : t < 0.35f ? new Color(0.7f, 0.82f, 1f) : Color.white;
                    AddPx(px, w, h, sx, sy, tint * b);
                    if (b > 0.9f)   // яркие звёзды — небольшой ореол
                    {
                        var halo = tint * (b * 0.25f);
                        AddPx(px, w, h, sx + 1, sy, halo); AddPx(px, w, h, sx - 1, sy, halo);
                        AddPx(px, w, h, sx, sy + 1, halo); AddPx(px, w, h, sx, sy - 1, halo);
                    }
                }

                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static void AddPx(Color[] px, int w, int h, int x, int y, Color c)
        {
            x = (x % w + w) % w;
            if (y < 0 || y >= h) return;
            var p = px[y * w + x] + c;
            p.a = 1f;
            px[y * w + x] = p;
        }

        static double Gauss(System.Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2);
        }

        internal static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
