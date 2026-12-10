using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SpaceVR.EditorTools
{
    /// <summary>
    /// Единый инструмент запекания материалов, шрифта, ивентов bHaptics, префабов мира/корабля/меню и сцены Flight.unity.
    /// </summary>
    public static partial class SpaceVRPrefabBaker
    {
        private const string Root = "Assets/SpaceVR";
        private const string ScenePath = Root + "/Scenes/Flight.unity";
        private const string ResRoot = Root + "/Resources/SpaceVR";
        private const string ResMatDir = ResRoot + "/Materials";
        private const string ResFontPath = ResRoot + "/Fonts/LiberationSans_SDF.asset";
        private const string ResGlowTexPath = ResRoot + "/Textures/TEX_SoftGlow.png";
        private const string ResHapticLibPath = ResRoot + "/HapticEventLibrary.asset";

        private const string ConfigHapticEventsDir = Root + "/Config/Haptics/Events";
        private const string MissionConfigPath = Root + "/Config/Mission_DataDelivery.asset";

        private const string ShipBasePrefabPath = Root + "/Prefabs/Ship.prefab";
        private const string ShipPlayablePrefabPath = Root + "/Prefabs/Ship/Ship_Playable.prefab";
        private const string PilotRigPrefabPath = Root + "/Prefabs/VR/XR_PilotRig.prefab";
        private const string HapticsRigPrefabPath = Root + "/Prefabs/VR/HapticsRig.prefab";
        private const string BeaconPrefabPath = Root + "/Prefabs/Mission/DataBeacon.prefab";
        private const string StationPrefabPath = Root + "/Prefabs/Mission/Station_Orion7.prefab";
        private const string WorldSystemsPrefabPath = Root + "/Prefabs/Mission/WorldSystems.prefab";
        private const string AsteroidFieldPrefabPath = Root + "/Prefabs/Environment/AsteroidField.prefab";
        private const string SpaceDustPrefabPath = Root + "/Prefabs/Environment/SpaceDust.prefab";
        private const string MenuPrefabPath = Root + "/Prefabs/UI/VR_MenuCanvas.prefab";

        private struct BakedMaterials
        {
            public Material hull, armor, white, accent, green, warning, hazard, solar;
            public Material beam, beamCore, route, dataLink, vrFade, introVoid, gateSubtle, cockpitGlow;
        }

        [MenuItem("SpaceVR/Запечь все префабы и сцену")]
        public static void BakeAll()
        {
            SpaceVR.Editor.HelixStationImporter.Prepare();
            if (!File.Exists(ShipBasePrefabPath))
                SpaceVRSetup.Run();

            EnsureFolders();
            SpaceVR.Editor.SpaceVRBuild.ConfigureAudio();

            var fontAsset = BakeFontAsset();
            var glowTex = BakeSoftGlowTexture();
            var mats = BakeMaterials(glowTex);
            BakeSceneryAssets(glowTex);

            var hapticLib = BakeHapticEvents();
            var hapticsRigPrefab = BakeHapticsRigPrefab(hapticLib);

            var missionConfig = BakeMissionConfig();
            var beaconPrefab = BakeDataBeaconPrefab(mats);
            var stationPrefab = BakeStationPrefab(mats, glowTex);

            var menuPrefab = BakeMenuPrefab(fontAsset);
            var shipPlayablePrefab = BakeShipPlayablePrefab(mats, menuPrefab);
            var pilotRigPrefab = BakePilotRigPrefab();
            var asteroidFieldPrefab = BakeAsteroidFieldPrefab();
            var spaceDustPrefab = BakeSpaceDustPrefab();
            var worldSystemsPrefab = BakeWorldSystemsPrefab(missionConfig, stationPrefab, beaconPrefab, mats);

            RebuildFlightScene(
                shipPlayablePrefab,
                pilotRigPrefab,
                worldSystemsPrefab,
                asteroidFieldPrefab,
                spaceDustPrefab,
                hapticsRigPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpaceVR] Все материалы, шрифты, bHaptics-ассеты, префабы и сцена Flight.unity запечены.");
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                Root + "/Prefabs",
                Root + "/Prefabs/Ship",
                Root + "/Prefabs/VR",
                Root + "/Prefabs/Mission",
                Root + "/Prefabs/Environment",
                Root + "/Prefabs/UI",
                Root + "/Config",
                Root + "/Config/Haptics",
                ConfigHapticEventsDir,
                Root + "/Resources",
                ResRoot,
                ResRoot + "/Fonts",
                ResRoot + "/Textures",
                ResMatDir,
                Root + "/Scenes",
                Root + "/Settings",
                Root + "/Materials"
            };
            foreach (string folder in folders)
            {
                EnsureFolderPath(folder);
            }
        }

        private static void EnsureFolderPath(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolderPath(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        // =========================================================================
        // 1. ШРИФТ, ТЕКСТУРА И МАТЕРИАЛЫ
        // =========================================================================

        private static TMP_FontAsset BakeFontAsset()
        {
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(ResRoot + "/Fonts/LiberationSans.ttf");
            if (ttf == null)
            {
                ttf = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (File.Exists(ResFontPath))
                AssetDatabase.DeleteAsset(ResFontPath);

            var fontAsset = TMP_FontAsset.CreateFontAsset(ttf);
            fontAsset.name = "LiberationSans_SDF";
            AssetDatabase.CreateAsset(fontAsset, ResFontPath);

            if (fontAsset.material != null && !AssetDatabase.Contains(fontAsset.material))
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    var tex = fontAsset.atlasTextures[i];
                    if (tex != null && !AssetDatabase.Contains(tex))
                        AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            CockpitHUD.ClearFontCache();
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ResFontPath);
        }

        private static Texture2D BakeSoftGlowTexture()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pix = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x - 31.5f) / 31.5f;
                    float dy = (y - 31.5f) / 31.5f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pix[y * 64 + x] = new Color(1f, 1f, 1f, a * a * a);
                }
            }
            tex.SetPixels(pix);
            tex.Apply();
            File.WriteAllBytes(ResGlowTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(ResGlowTexPath, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(ResGlowTexPath) as TextureImporter;
            if (ti != null)
            {
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ResGlowTexPath);
        }

        private static BakedMaterials BakeMaterials(Texture2D glowTex)
        {
            var m = new BakedMaterials
            {
                hull = EnsureCopiedOrLit("MAT_Hull", new Color(0.06f, 0.08f, 0.11f), 0.85f, 0.7f),
                armor = EnsureCopiedOrLit("MAT_Armor", new Color(0.42f, 0.46f, 0.52f), 0.6f, 0.65f),
                white = EnsureCopiedOrLit("MAT_White", new Color(0.88f, 0.90f, 0.94f), 0.75f, 0.85f),
                accent = EnsureCopiedOrEmit("EMIT_Accent", new Color(0.1f, 0.85f, 1f), 5.0f),
                green = EnsureCopiedOrEmit("EMIT_Green", new Color(0.15f, 1f, 0.35f), 4.0f),
                warning = EnsureCopiedOrEmit("EMIT_Warning", new Color(1f, 0.45f, 0.05f), 4.0f),
                hazard = EnsureCopiedOrLit("MAT_Hazard", new Color(0.85f, 0.75f, 0.1f), 0.1f, 0.5f),
                solar = SaveEmitMat(ResMatDir + "/MAT_StationSolar.mat", "MAT_StationSolar", new Color(0.08f, 0.45f, 0.95f), 2.2f),
                gateSubtle = SaveEmitMat(ResMatDir + "/MAT_GateSubtle.mat", "MAT_GateSubtle", new Color(0.18f, 0.85f, 1.0f), 0.9f),
                beam = SaveAdditiveLineMat(ResMatDir + "/MAT_TractorBeam.mat", "MAT_TractorBeam", new Color(0.12f, 0.85f, 1f, 0.7f)),
                beamCore = SaveAdditiveLineMat(ResMatDir + "/MAT_TractorBeamCore.mat", "MAT_TractorBeamCore", new Color(0.72f, 0.97f, 1f, 0.92f)),
                route = SaveAdditiveLineMat(ResMatDir + "/MAT_RoutePath.mat", "MAT_RoutePath", new Color(0.18f, 0.82f, 1f, 0.38f)),
                dataLink = SaveAdditiveLineMat(ResMatDir + "/MAT_DataLink.mat", "MAT_DataLink", new Color(0.22f, 1f, 0.65f, 0.9f)),
                vrFade = SaveVrFadeMat(ResMatDir + "/MAT_VR_LightFlood.mat"),
                introVoid = SaveIntroVoidMat(ResMatDir + "/MAT_IntroVoid.mat"),
                cockpitGlow = SaveParticleGlowMat(ResMatDir + "/MAT_CockpitGlow.mat", glowTex)
            };
            AssetDatabase.SaveAssets();
            return m;
        }

        private static Material EnsureCopiedOrLit(string matName, Color col, float metal, float smooth)
        {
            string dst = $"{ResMatDir}/{matName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(dst);
            if (existing != null) return existing;

            string src = $"{Root}/Materials/{matName}.mat";
            if (File.Exists(src) && AssetDatabase.CopyAsset(src, dst))
                return AssetDatabase.LoadAssetAtPath<Material>(dst);

            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = matName };
            mat.color = col;
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", smooth);
            return SaveOrUpdateMaterialAsset(dst, mat);
        }

        private static Material EnsureCopiedOrEmit(string matName, Color emitCol, float intensity)
        {
            string dst = $"{ResMatDir}/{matName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(dst);
            if (existing != null) return existing;

            string src = $"{Root}/Materials/{matName}.mat";
            if (File.Exists(src) && AssetDatabase.CopyAsset(src, dst))
                return AssetDatabase.LoadAssetAtPath<Material>(dst);

            return SaveEmitMat(dst, matName, emitCol, intensity);
        }

        private static Material SaveEmitMat(string path, string matName, Color emitCol, float intensity)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = matName };
            mat.color = emitCol * 0.25f;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emitCol * intensity);
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SaveAdditiveLineMat(string path, string matName, Color col)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = matName };
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SaveVrFadeMat(string path)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "MAT_VR_LightFlood" };
            var col = new Color(0.98f, 0.99f, 1f, 0f);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            mat.renderQueue = 2999;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SaveIntroVoidMat(string path)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "MAT_IntroVoid" };
            var col = new Color(0f, 0f, 0f, 1f);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)CompareFunction.Always);
            mat.renderQueue = 3990;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SaveParticleGlowMat(string path, Texture2D glowTex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            var mat = new Material(sh) { name = "MAT_CockpitGlow" };
            mat.mainTexture = glowTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", glowTex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3100;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SaveOrUpdateMaterialAsset(string path, Material tempMat)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(tempMat, existing);
                Object.DestroyImmediate(tempMat);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(tempMat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        // =========================================================================
        // 2. ИВЕНТЫ BHAPTICS И HAPTICSRIG
        // =========================================================================

        private static HapticEventLibrary BakeHapticEvents()
        {
            var specs = new (string key, string title, float intensity, HapticEventOrigin origin, string source)[]
            {
                (HapticFeedbackManager.CollisionImpactEvent, "Столкновение корпуса", 1.0f, HapticEventOrigin.TemplateBased, "Шаблон bHaptics: Front/Side Impact"),
                (HapticFeedbackManager.BoostIgnitionEvent, "Запуск форсажа", 1.0f, HapticEventOrigin.CustomEditor, "Создан вручную в редакторе (40-моторная матрица)"),
                (HapticFeedbackManager.ReactorOverheatEvent, "Перегрев реактора", 1.0f, HapticEventOrigin.TemplateBased, "Шаблон bHaptics: Heartbeat / Thermal Pulse"),
                (HapticFeedbackManager.CoolantPurgeEvent, "Продувка хладагента", 1.0f, HapticEventOrigin.CustomEditor, "Создан вручную в редакторе (40-моторная матрица)"),
                (HapticFeedbackManager.TractorBeamDockingEvent, "Захват лучом станции", 1.0f, HapticEventOrigin.CustomEditor, "Создан вручную в редакторе (40-моторная матрица)"),
                (HapticFeedbackManager.DockingTouchdownEvent, "Касание палубы ангара", 1.0f, HapticEventOrigin.TemplateBased, "Шаблон bHaptics: Landing Thump"),
                (HapticFeedbackManager.ShipDestroyedEvent, "Разрушение корабля", 1.0f, HapticEventOrigin.TemplateBased, "Шаблон bHaptics: Explosion Full Vest"),
                (HapticFeedbackManager.DataCollectedEvent, "Сбор данных с маяка", 1.0f, HapticEventOrigin.CustomEditor, "Создан вручную в редакторе (40-моторная матрица)"),
                (HapticFeedbackManager.HardBrakeEvent, "Резкое торможение реверсом", 0.9f, HapticEventOrigin.CustomEditor, "Создан вручную в редакторе (40-моторная матрица)"),
                (HapticFeedbackManager.RingPassEvent, "Пролёт кольца / Материализация", 0.85f, HapticEventOrigin.CustomEditor, "Создан вручную в редакторе (40-моторная матрица)")
            };

            var lib = AssetDatabase.LoadAssetAtPath<HapticEventLibrary>(ResHapticLibPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<HapticEventLibrary>();
                AssetDatabase.CreateAsset(lib, ResHapticLibPath);
            }
            lib.events.Clear();

            foreach (var (key, title, intensity, origin, source) in specs)
            {
                string path = $"{ConfigHapticEventsDir}/HapticEvent_{key}.asset";
                var ev = AssetDatabase.LoadAssetAtPath<HapticEventAsset>(path);
                if (ev == null)
                {
                    ev = ScriptableObject.CreateInstance<HapticEventAsset>();
                    AssetDatabase.CreateAsset(ev, path);
                }
                ev.eventKey = key;
                ev.displayName = title;
                ev.origin = origin;
                ev.templateSource = source;
                ev.defaultIntensity = intensity;
                ev.frames = HapticFeedbackManager.BuildDefaultFramesForBake(key);
                EditorUtility.SetDirty(ev);
                lib.events.Add(ev);
            }

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            HapticFeedbackManager.SetLibrary(lib);
            return lib;
        }

        private static GameObject BakeHapticsRigPrefab(HapticEventLibrary lib)
        {
            var go = new GameObject("HapticsRig");
            var vis = go.AddComponent<HapticVestVisualizer>();
            vis.showVisualizer = false;
            vis.eventLibrary = lib;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, HapticsRigPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // =========================================================================
        // 3. КОНФИГ МИССИИ, МАЯК И СТАНЦИЯ
        // =========================================================================

        private static MissionConfig BakeMissionConfig()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<MissionConfig>(MissionConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<MissionConfig>();
                AssetDatabase.CreateAsset(cfg, MissionConfigPath);
            }
            cfg.beaconCount = 3;
            cfg.firstBeaconDistance = 4800f;
            cfg.legDistance = 6200f;
            cfg.finalStationLegDistance = 7200f;
            cfg.stationDistance = 12000f;
            cfg.baseDecayRate = 0.24f;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return cfg;
        }
    }
}
