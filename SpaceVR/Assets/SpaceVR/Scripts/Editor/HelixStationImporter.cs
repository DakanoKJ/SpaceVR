using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpaceVR.Editor
{
    /// <summary>Настройка импорта исходной Helix Gate Station и её PBR-материалов.</summary>
    public static class HelixStationImporter
    {
        private const string ModelPath = "Assets/SpaceVR/Resources/SpaceVR/Models/Helix_Gate_Station.fbx";
        private const string TextureFolder = "Assets/SpaceVR/Resources/SpaceVR/Textures/Helix";
        private const string MaterialFolder = "Assets/SpaceVR/Resources/SpaceVR/Materials/Helix";
        private static readonly string[] MaterialNames =
        {
            "M_Graphite", "M_Ceramic_Armor", "M_Deck_Steel", "M_Warning_Orange",
            "M_Cyan_Guide", "M_Photovoltaic_Blue", "M_Recess_Black"
        };

        [MenuItem("SpaceVR/Импортировать Helix Gate Station")]
        public static void Prepare()
        {
            ConfigureTextures();
            ConfigureMaterials();
            ConfigureModel();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpaceVR] Helix Gate Station импортирована: 7 мешей, 7 PBR-материалов.");
        }

        private static void ConfigureTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                string file = Path.GetFileNameWithoutExtension(path);
                bool normal = file.EndsWith("_Normal_2K");
                bool mask = file.EndsWith("_Mask_2K") || file.EndsWith("_ORM_2K");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !mask;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureMaterials()
        {
            Directory.CreateDirectory(MaterialFolder);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new System.Exception("URP Lit shader не найден при импорте Helix Station");

            foreach (string materialName in MaterialNames)
            {
                string key = materialName.Substring(2);
                string path = $"{MaterialFolder}/{materialName}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                material.SetColor("_BaseColor", Color.white);
                material.SetColor("_Color", Color.white);
                material.SetTexture("_BaseMap", LoadTexture($"T_{key}_BaseColor_2K"));
                material.SetTexture("_BumpMap", LoadTexture($"T_{key}_Normal_2K"));
                material.SetTexture("_MetallicGlossMap", LoadTexture($"T_{key}_Mask_2K"));
                material.SetFloat("_BumpScale", 0.55f);
                material.SetFloat("_Metallic", 1f);
                material.SetFloat("_GlossMapScale", 1f);
                material.SetFloat("_Smoothness", 1f);
                material.SetFloat("_SmoothnessTextureChannel", 0f);
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_METALLICSPECGLOSSMAP");

                if (materialName == "M_Cyan_Guide")
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", new Color(0.025f, 0.64f, 0.78f, 1f) * 2.2f);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else
                {
                    material.DisableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", Color.black);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(material);
            }
        }

        private static Texture2D LoadTexture(string name)
        {
            string path = $"{TextureFolder}/{name}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) throw new FileNotFoundException("Не найдена текстура станции", path);
            return texture;
        }

        private static void ConfigureModel()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Не найден FBX станции", ModelPath);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            importer.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            importer.materialLocation = ModelImporterMaterialLocation.External;
            foreach (string materialName in MaterialNames)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{materialName}.mat");
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), materialName), material);
            }
            importer.SaveAndReimport();
        }
    }
}
