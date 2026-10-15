// SpaceVR — настройка импортированных моделей корабля и астероидов.
// Меню: SpaceVR → Настроить материалы и префабы.
// Запускается и сам один раз после импорта пакета.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceVR.EditorTools
{
    [InitializeOnLoad]
    public static class SpaceVRSetup
    {
        const string Root = "Assets/SpaceVR";
        const string ModelsShip = Root + "/Models/Ship";
        const string ModelsAst = Root + "/Models/Asteroids";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";

        struct MatDef
        {
            public string Name; public Color Base; public float Metal, Rough; public Color Emis; public float EmisStr, Alpha;
            public MatDef(string n, Color c, float m, float r, Color e, float es, float a)
            { Name = n; Base = c; Metal = m; Rough = r; Emis = e; EmisStr = es; Alpha = a; }
        }

        // Значения взяты из Blender (цвета в линейном пространстве)
        static readonly MatDef[] Mats =
        {
            new MatDef("EMIT_Accent", new Color(0.05f, 0.6f, 0.9f), 0.0f, 0.4f, new Color(0.1f, 0.75f, 1.0f), 4.0f, 1.0f),
            new MatDef("EMIT_Green", new Color(0.1f, 0.8f, 0.3f), 0.0f, 0.4f, new Color(0.15f, 1.0f, 0.35f), 3.0f, 1.0f),
            new MatDef("EMIT_Holo", new Color(0.1f, 0.8f, 1.0f), 0.0f, 0.1f, new Color(0.15f, 0.85f, 1.0f), 0.8f, 0.12f),
            new MatDef("EMIT_Mineral", new Color(0.05f, 0.6f, 0.9f), 0.0f, 0.3f, new Color(0.1f, 0.85f, 1.0f), 5.0f, 1.0f),
            new MatDef("EMIT_Warning", new Color(0.9f, 0.35f, 0.05f), 0.0f, 0.4f, new Color(1.0f, 0.4f, 0.05f), 4.0f, 1.0f),
            new MatDef("GLASS_Canopy", new Color(0.0015f, 0.003f, 0.004f), 0.0f, 0.4f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 0.18f),
            new MatDef("MAT_Armor", new Color(0.55f, 0.58f, 0.62f), 0.6f, 0.3f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Bare", new Color(0.55f, 0.56f, 0.58f), 1.0f, 0.35f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Button", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.5f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Groove", new Color(0.02f, 0.02f, 0.022f), 0.3f, 0.6f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Hull", new Color(0.025f, 0.028f, 0.035f), 0.9f, 0.22f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Ice", new Color(0.62f, 0.72f, 0.82f), 0.0f, 0.25f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Panel", new Color(0.07f, 0.075f, 0.09f), 0.5f, 0.4f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Rock", new Color(0.085f, 0.08f, 0.075f), 0.0f, 0.92f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_RockDust", new Color(0.13f, 0.12f, 0.11f), 0.0f, 0.85f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Rubber", new Color(0.02f, 0.02f, 0.02f), 0.0f, 0.9f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Scorch", new Color(0.035f, 0.03f, 0.028f), 0.0f, 0.95f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Screen", new Color(0.01f, 0.03f, 0.05f), 0.0f, 0.15f, new Color(0.02f, 0.12f, 0.2f), 1.5f, 1.0f),
            new MatDef("MAT_Seat", new Color(0.04f, 0.04f, 0.045f), 0.0f, 0.85f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_Trim", new Color(0.35f, 0.37f, 0.4f), 1.0f, 0.25f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            new MatDef("MAT_White", new Color(0.86f, 0.87f, 0.89f), 0.2f, 0.3f, new Color(1.0f, 1.0f, 1.0f), 0.0f, 1.0f),
            // детали кабины (индустриальный стиль)
            new MatDef("MAT_Cable", new Color(0.025f, 0.025f, 0.025f), 0.0f, 0.65f, Color.white, 0.0f, 1.0f),
            new MatDef("MAT_CableRed", new Color(0.4f, 0.04f, 0.03f), 0.0f, 0.55f, Color.white, 0.0f, 1.0f),
            new MatDef("MAT_CableYellow", new Color(0.65f, 0.45f, 0.04f), 0.0f, 0.55f, Color.white, 0.0f, 1.0f),
            new MatDef("MAT_Hazard", new Color(1f, 1f, 1f), 0.0f, 0.6f, Color.white, 0.0f, 1.0f),
            new MatDef("MAT_Red", new Color(0.5f, 0.03f, 0.02f), 0.1f, 0.35f, Color.white, 0.0f, 1.0f),
            new MatDef("MAT_Tape", new Color(0.42f, 0.42f, 0.4f), 0.0f, 0.85f, Color.white, 0.0f, 1.0f),
            new MatDef("MAT_GaugeFace", new Color(1f, 1f, 1f), 0.0f, 0.45f, new Color(1f, 0.75f, 0.45f), 0.25f, 1.0f),
            new MatDef("EMIT_Needle", new Color(1f, 0.25f, 0.05f), 0.0f, 0.4f, new Color(1f, 0.3f, 0.05f), 3.0f, 1.0f),
            new MatDef("EMIT_Lamp", new Color(1f, 0.8f, 0.55f), 0.0f, 0.3f, new Color(1f, 0.78f, 0.5f), 2.0f, 1.0f),
        };

        static SpaceVRSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool("SpaceVR_SetupChecked", false)) return;
                SessionState.SetBool("SpaceVR_SetupChecked", true);
                if (!File.Exists(PrefabDir + "/Ship.prefab") && Directory.Exists(ModelsShip))
                    Run();
            };
        }

        [MenuItem("SpaceVR/Настроить материалы и префабы")]
        public static void Run()
        {
            EnsureFolder(Root, "Materials");
            EnsureFolder(Root, "Prefabs");

            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var shader = urpLit != null ? urpLit : Shader.Find("Standard");
            bool urp = urpLit != null;
            if (!urp) Debug.LogWarning("[SpaceVR] URP не найден — материалы созданы на шейдере Standard. Для VR лучше шаблон Universal 3D (URP).");

            var created = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var d in Mats) created[d.Name] = MakeMaterial(d, shader, urp);
            AssetDatabase.SaveAssets();

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsShip, ModelsAst }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                imp.importCameras = false;
                imp.importLights = false;
                imp.bakeAxisConversion = true;   // Blender → Unity: оси переводятся с сохранением иерархии
                imp.importAnimation = false;
                foreach (var kv in created)
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                imp.SaveAndReimport();
            }

            CockpitLook.ApplyMaterials();   // потёртый металл, янтарные акценты
            MakePrefab(ModelsShip + "/Ship.fbx", PrefabDir + "/Ship.prefab", false);
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsAst }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                MakePrefab(path, PrefabDir + "/" + Path.GetFileNameWithoutExtension(path) + ".prefab", true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpaceVR] Готово: материалы в " + MatDir + ", префабы в " + PrefabDir);
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        static Material MakeMaterial(MatDef d, Shader shader, bool urp)
        {
            var path = MatDir + "/" + d.Name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;

            var c = d.Base.gamma; c.a = d.Alpha;
            float smooth = 1f - d.Rough;
            if (urp)
            {
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Metallic", d.Metal);
                m.SetFloat("_Smoothness", smooth);
            }
            else
            {
                m.SetColor("_Color", c);
                m.SetFloat("_Metallic", d.Metal);
                m.SetFloat("_Glossiness", smooth);
            }

            if (d.EmisStr > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", (d.Emis * d.EmisStr).gamma);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }

            if (d.Alpha < 0.999f)
            {
                if (urp)
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_Cull", (float)CullMode.Off);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    // Прозрачное стекло: без бликов и отражений, иначе в URP они не гасятся прозрачностью
                    m.SetFloat("_BlendModePreserveSpecular", 0f);
                    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.SetFloat("_SpecularHighlights", 0f);
                    m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    m.SetFloat("_EnvironmentReflections", 0f);
                    m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    m.SetFloat("_Smoothness", Mathf.Min(smooth, 0.6f));
                }
                else
                {
                    m.SetFloat("_Mode", 3f);
                    m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                }
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void MakePrefab(string modelPath, string prefabPath, bool asteroid)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) { Debug.LogWarning("[SpaceVR] Нет модели " + modelPath); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // *_COL — упрощённые оболочки: делаем из них выпуклые коллайдеры и прячем
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith("_COL")) continue;
                var mf = t.GetComponent<MeshFilter>();
                var mr = t.GetComponent<MeshRenderer>();
                if (mf != null)
                {
                    var mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                }
                if (mr != null) Object.DestroyImmediate(mr);
                if (mf != null) Object.DestroyImmediate(mf);
            }

            if (asteroid)
            {
                if (go.GetComponent<SpaceVR.AsteroidSpin>() == null) go.AddComponent<SpaceVR.AsteroidSpin>();
            }
            else
            {
                var shipRoot = FindDeep(go.transform, "Ship_Root") ?? go.transform;
                var rb = shipRoot.GetComponent<Rigidbody>();
                if (rb == null) rb = shipRoot.gameObject.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.mass = 2000f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
        }

        static Transform FindDeep(Transform t, string name)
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
