// SpaceVR — порт футуристичной кабины из Blender в Unity.
// Меню: SpaceVR → Портировать футуристичную кабину (FBX → материалы → префаб → пакет).
// Вызывается в batchmode: -executeMethod SpaceVR.EditorTools.FuturisticPort.Run
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpaceVR.EditorTools
{
    public static class FuturisticPort
    {
        const string Root = "Assets/SpaceVR";
        const string MatDir = Root + "/Materials";
        const string ModelPath = Root + "/Models/Ship/Ship.fbx";
        const string PrefabPath = Root + "/Prefabs/Ship.prefab";
        const string PackagePath = "D:/GitHub/SpaceVR/UnityPackages/SpaceVR_Assets.unitypackage";

        struct Spec
        {
            public string Name;
            public Color Base, Emission;
            public float EmissionStrength, Metallic, Smoothness;
            public Spec(string n, Color b, Color e, float es, float m, float s)
            { Name = n; Base = b; Emission = e; EmissionStrength = es; Metallic = m; Smoothness = s; }
        }

        // Значения соответствуют материалам в CosmicShipCabine_Futuristic.blend
        static readonly Spec[] Specs =
        {
            new Spec("EMIT_Accent",  new Color(0.05f,0.75f,1.00f), new Color(0.05f,0.80f,1.00f), 4.2f, 0f,   0.60f),
            new Spec("EMIT_Green",   new Color(0.10f,0.80f,0.30f), new Color(0.15f,1.00f,0.35f), 3.0f, 0f,   0.60f),
            new Spec("EMIT_Warning", new Color(0.90f,0.35f,0.05f), new Color(1.00f,0.40f,0.05f), 4.0f, 0f,   0.60f),
            new Spec("EMIT_Lamp",    new Color(1.00f,0.80f,0.55f), new Color(1.00f,0.78f,0.50f), 6.0f, 0f,   0.70f),
            new Spec("EMIT_Needle",  new Color(1.00f,0.25f,0.05f), new Color(1.00f,0.30f,0.05f), 3.0f, 0f,   0.60f),
            new Spec("EMIT_Mineral", new Color(0.05f,0.60f,0.90f), new Color(0.10f,0.85f,1.00f), 5.0f, 0f,   0.70f),
            new Spec("MAT_Screen",   new Color(0.01f,0.03f,0.05f), new Color(0.02f,0.15f,0.28f), 0.8f, 0f,   0.85f),
            new Spec("MAT_Hull",     new Color(0.025f,0.028f,0.035f), Color.white, 0f, 0.9f, 0.82f),
            new Spec("MAT_Armor",    new Color(0.55f,0.58f,0.62f), Color.white, 0f, 0.6f, 0.70f),
            new Spec("MAT_Bare",     new Color(0.55f,0.56f,0.58f), Color.white, 0f, 1.0f, 0.65f),
            new Spec("MAT_Button",   new Color(0.08f,0.08f,0.09f), Color.white, 0f, 0.2f, 0.50f),
            new Spec("MAT_Cable",    new Color(0.025f,0.025f,0.025f), Color.white, 0f, 0f, 0.35f),
            new Spec("MAT_CableRed", new Color(0.4f,0.04f,0.03f), Color.white, 0f, 0f, 0.45f),
            new Spec("MAT_CableYellow", new Color(0.65f,0.45f,0.04f), Color.white, 0f, 0f, 0.45f),
            new Spec("MAT_Groove",   new Color(0.02f,0.02f,0.022f), Color.white, 0f, 0.3f, 0.40f),
            new Spec("MAT_Panel",    new Color(0.07f,0.075f,0.09f), Color.white, 0f, 0.5f, 0.60f),
            new Spec("MAT_Rubber",   new Color(0.02f,0.02f,0.02f), Color.white, 0f, 0f, 0.10f),
            new Spec("MAT_Seat",     new Color(0.04f,0.04f,0.045f), Color.white, 0f, 0f, 0.15f),
            new Spec("MAT_Trim",     new Color(0.35f,0.37f,0.40f), Color.white, 0f, 1.0f, 0.75f),
            new Spec("MAT_White",    new Color(0.86f,0.87f,0.89f), Color.white, 0f, 0.2f, 0.70f),
            // новые материалы руля и рукоятки
            new Spec("MAT_Carbon",   new Color(0.020f,0.024f,0.030f), Color.white, 0f, 0.15f, 0.60f),
            new Spec("MAT_GripWrap", new Color(0.018f,0.020f,0.023f), Color.white, 0f, 0f, 0.12f),
            new Spec("MAT_Brushed",  new Color(0.38f,0.41f,0.45f), Color.white, 0f, 0.9f, 0.70f),
            new Spec("MAT_Marking",  new Color(0.55f,0.62f,0.66f), Color.white, 0f, 0.3f, 0.50f),
        };

        [MenuItem("SpaceVR/Портировать футуристичную кабину (FBX → проект)")]
        public static void Run()
        {
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            var shader = urp != null ? urp : Shader.Find("Standard");
            if (shader == null) { Debug.LogError("[SpaceVR] Не найден шейдер URP/Lit"); return; }

            var created = new Dictionary<string, Material>();
            foreach (var s in Specs)
            {
                string path = MatDir + "/" + s.Name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                m.shader = shader;

                // снимаем «потёртые» карты, чтобы вернуть гладкий футуристичный вид
                foreach (var p in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap",
                                          "_EmissionMap", "_OcclusionMap", "_DetailAlbedoMap",
                                          "_DetailNormalMap", "_DetailMask" })
                    m.SetTexture(p, null);
                m.DisableKeyword("_NORMALMAP");
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_BumpScale", 0f);

                m.SetColor("_BaseColor", s.Base);
                m.SetColor("_Color", s.Base);
                m.SetFloat("_Metallic", s.Metallic);
                m.SetFloat("_Smoothness", s.Smoothness);

                if (s.EmissionStrength > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", s.Emission * s.EmissionStrength);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(m);
                created[s.Name] = m;
            }
            AssetDatabase.SaveAssets();

            var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (imp == null) { Debug.LogError("[SpaceVR] Нет модели " + ModelPath); return; }
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importAnimation = false;   // руль и джойстик двигает CockpitControlsAnimator
            imp.bakeAxisConversion = true;
            foreach (var kv in created)
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            imp.SaveAndReimport();

            // пересобираем префаб из обновлённой модели (без CockpitLook — он делает вид «потёртым»)
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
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
                    if (mr != null) UnityEngine.Object.DestroyImmediate(mr);
                    if (mf != null) UnityEngine.Object.DestroyImmediate(mf);
                }
                var shipRoot = DeepFind(go.transform, "Ship_Root") ?? go.transform;
                var rb = shipRoot.GetComponent<Rigidbody>();
                if (rb == null) rb = shipRoot.gameObject.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.mass = 2000f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
                UnityEngine.Object.DestroyImmediate(go);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            AssetDatabase.ExportPackage(new[] { Root }, PackagePath, ExportPackageOptions.Recurse);
            Debug.Log("[SpaceVR] Порт завершён: материалы, Ship.fbx, Ship.prefab и " + PackagePath);
        }

        static Transform DeepFind(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = DeepFind(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
