// SpaceVR — индустриальный «потрёпанный» вид: текстуры потёртого металла на материалах корабля,
// тёплые янтарные акценты вместо голубого неона. Свет кабины — компонент CockpitLighting (сборщик сцены).
// Меню: SpaceVR → Оформить материалы (потёртый металл). Вызывается и из «Настроить материалы и префабы».
using UnityEditor;
using UnityEngine;

namespace SpaceVR.EditorTools
{
    public static class CockpitLook
    {
        const string TexDir = "Assets/SpaceVR/Textures";
        const string MatDir = "Assets/SpaceVR/Materials";

        struct Look
        {
            public string Name; public Color Tint; public bool MetalMap; public float Metal, Smooth, Tile, NormalScale;
            public Look(string n, Color t, bool mm, float metal, float smooth, float tile, float ns)
            { Name = n; Tint = t; MetalMap = mm; Metal = metal; Smooth = smooth; Tile = tile; NormalScale = ns; }
        }

        // Tile — сколько метров покрывает одна текстура
        static readonly Look[] Looks =
        {
            new Look("MAT_Panel", new Color(0.3f, 0.32f, 0.33f), true, 0f, 1f, 1.5f, 0.5f),
            new Look("MAT_Hull", new Color(0.2f, 0.21f, 0.22f), true, 0f, 1f, 1.8f, 0.5f),
            new Look("MAT_Armor", new Color(0.55f, 0.56f, 0.57f), true, 0f, 1f, 1.8f, 0.5f),
            new Look("MAT_White", new Color(0.85f, 0.84f, 0.8f), true, 0f, 1f, 1.8f, 0.5f),
            new Look("MAT_Trim", new Color(0.5f, 0.5f, 0.48f), false, 0.7f, 0.45f, 1f, 0.3f),
            new Look("MAT_Bare", new Color(0.6f, 0.6f, 0.6f), false, 0.8f, 0.5f, 1f, 0.3f),
            new Look("MAT_Seat", new Color(0.2f, 0.15f, 0.11f), false, 0f, 0.38f, 0.5f, 0.35f),
            new Look("MAT_Scorch", new Color(0.09f, 0.08f, 0.075f), false, 0f, 0.1f, 1.5f, 0.8f),
            new Look("MAT_Red", new Color(0.55f, 0.05f, 0.03f), true, 0f, 1f, 0.5f, 0.4f),
            new Look("MAT_Tape", new Color(0.55f, 0.55f, 0.52f), false, 0f, 0.15f, 0.25f, 0.2f),
        };

        // Янтарные лампы старого грузовика вместо голубого неона
        static readonly (string name, Color col, float str)[] Emissive =
        {
            ("EMIT_Accent", new Color(1f, 0.55f, 0.16f), 3.2f),
            ("EMIT_Holo", new Color(1f, 0.62f, 0.22f), 0.7f),
        };

        [MenuItem("SpaceVR/Оформить материалы (потёртый металл)")]
        public static void ApplyMaterials()
        {
            SetupTexture(TexDir + "/T_Worn_Albedo.png", TextureImporterType.Default, true);
            SetupTexture(TexDir + "/T_Worn_MetalSmooth.png", TextureImporterType.Default, false);
            SetupTexture(TexDir + "/T_Worn_Normal.png", TextureImporterType.NormalMap, false);
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Worn_Albedo.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Worn_MetalSmooth.png");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Worn_Normal.png");
            if (alb == null || ms == null || nrm == null) { Debug.LogWarning("[SpaceVR] Нет текстур в " + TexDir); return; }

            int n = 0;
            foreach (var l in Looks)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + l.Name + ".mat");
                if (m == null) continue;
                m.SetColor("_BaseColor", l.Tint);
                m.SetTexture("_BaseMap", alb);
                var tile = new Vector2(1f / l.Tile, 1f / l.Tile);
                m.SetTextureScale("_BaseMap", tile);
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", l.NormalScale);
                m.EnableKeyword("_NORMALMAP");
                if (l.MetalMap)
                {
                    m.SetTexture("_MetallicGlossMap", ms);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", l.Smooth);   // с картой — множитель гладкости из альфы
                    m.SetFloat("_Metallic", 1f);
                }
                else
                {
                    m.SetTexture("_MetallicGlossMap", null);
                    m.DisableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Metallic", l.Metal);
                    m.SetFloat("_Smoothness", l.Smooth);
                }
                EditorUtility.SetDirty(m);
                n++;
            }
            // полосы «опасность» и шкалы приборов — свои текстуры
            SetupTexture(TexDir + "/T_Hazard.png", TextureImporterType.Default, true);
            SetupTexture(TexDir + "/T_Gauge.png", TextureImporterType.Default, true);
            var haz = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Hazard.png");
            var gauge = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Gauge.png");
            var mh = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/MAT_Hazard.mat");
            if (mh != null && haz != null)
            {
                mh.SetColor("_BaseColor", Color.white);
                mh.SetTexture("_BaseMap", haz);
                mh.SetTextureScale("_BaseMap", new Vector2(1f / 0.32f, 1f / 0.32f));   // полоса ≈ 4 см
                mh.SetTexture("_BumpMap", nrm); mh.SetFloat("_BumpScale", 0.3f); mh.EnableKeyword("_NORMALMAP");
                mh.SetFloat("_Smoothness", 0.35f); mh.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(mh);
            }
            var mg = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/MAT_GaugeFace.mat");
            if (mg != null && gauge != null)
            {
                mg.SetColor("_BaseColor", Color.white);
                mg.SetTexture("_BaseMap", gauge);
                mg.SetTextureScale("_BaseMap", Vector2.one);
                mg.EnableKeyword("_EMISSION");
                mg.SetTexture("_EmissionMap", gauge);                         // тусклая подсветка шкалы
                mg.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.4f) * 0.35f);
                mg.SetFloat("_Smoothness", 0.55f);
                EditorUtility.SetDirty(mg);
            }
            foreach (var e in Emissive)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + e.name + ".mat");
                if (m == null) continue;
                var c = m.GetColor("_BaseColor"); var nc = e.col * 0.6f; nc.a = c.a;
                m.SetColor("_BaseColor", nc);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", e.col * e.str);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[SpaceVR] Потёртый металл: {n} материалов");
        }

        static void SetupTexture(string path, TextureImporterType type, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            bool changed = ti.textureType != type || ti.sRGBTexture != srgb || ti.wrapMode != TextureWrapMode.Repeat || ti.anisoLevel != 8;
            if (!changed) return;
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
    }
}
