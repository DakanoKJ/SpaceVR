using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpaceVR.EditorTools
{
    public static partial class SpaceVRPrefabBaker
    {
        private const string ResTexDir = ResRoot + "/Textures";
        private const string CC0TexDir = ResTexDir + "/CC0";
        private const string SkyMatAssetPath = Root + "/Materials/SKY_Starfield.mat";
        private const string DeepSkyTexPath = ResTexDir + "/TEX_Sky_DeepSciFi.png";
        private const string VolumeProfilePath = Root + "/Settings/SpaceVolume.asset";

        private static void BakeSceneryAssets(Texture2D glowTex)
        {
            BakeSciFiSkybox();
            BakeAtmosphereVolumeProfile();

            var texGasCyan = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_GasCyan.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>(ResTexDir + "/TEX_Planet_Albedo.png");
            var texGasGiant = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_GasGiant.png")
                ?? texGasCyan;
            var texGasCrimson = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_GasCrimson.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>(ResTexDir + "/TEX_Planet_NebulaGas.png");
            var texOcean = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_Ocean.png")
                ?? texGasCyan;
            var texIce = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_Ice.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>(ResTexDir + "/TEX_Planet_Ice.png");
            var texVolcanic = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_Volcanic.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>(ResTexDir + "/TEX_Planet_Magma.png");
            var texAlien = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_Alien.png")
                ?? texGasCyan;
            var texDesert = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_Desert.png")
                ?? texGasGiant;
            var texMoon = ConfigurePlanetTextureImport(CC0TexDir + "/TEX_CC0_Planet_Moon.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>(ResTexDir + "/TEX_Moon_Rock.png");

            var texRings = AssetDatabase.LoadAssetAtPath<Texture2D>(ResTexDir + "/TEX_Planet_Rings.png");
            var texClouds = BakeSeamlessCloudTexture(ResTexDir + "/TEX_Planet_Clouds.png", 512, 256, 313);

            // Яркие sci-fi материалы планет на основе CC0-текстур
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_GasRinged.mat", "MAT_Planet_GasRinged", texGasCyan, new Color(0.95f, 1.00f, 1.00f), 0.22f, new Color(0.05f, 0.16f, 0.24f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_GasViolet.mat", "MAT_Planet_GasViolet", texGasCrimson, new Color(0.84f, 0.62f, 1.05f), 0.20f, new Color(0.16f, 0.05f, 0.24f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_GasGold.mat", "MAT_Planet_GasGold", texGasGiant, new Color(1.00f, 0.96f, 0.90f), 0.20f, new Color(0.12f, 0.08f, 0.03f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_Ocean.mat", "MAT_Planet_Ocean", texOcean, Color.white, 0.44f, new Color(0.03f, 0.09f, 0.18f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_Ice.mat", "MAT_Planet_Ice", texIce, new Color(0.92f, 0.98f, 1.00f), 0.48f, new Color(0.04f, 0.12f, 0.20f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_Magma.mat", "MAT_Planet_Magma", texVolcanic, Color.white, 0.12f, new Color(0.85f, 0.28f, 0.08f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_Alien.mat", "MAT_Planet_Alien", texAlien, new Color(0.88f, 1.00f, 0.95f), 0.28f, new Color(0.04f, 0.14f, 0.12f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_Desert.mat", "MAT_Planet_Desert", texDesert, new Color(1.00f, 0.94f, 0.85f), 0.14f, new Color(0.08f, 0.05f, 0.02f));
            SavePlanetLitMat(ResMatDir + "/MAT_Planet_NebulaGas.mat", "MAT_Planet_NebulaGas", texGasCrimson, new Color(0.68f, 0.78f, 1.10f), 0.24f, new Color(0.10f, 0.08f, 0.22f));
            SavePlanetLitMat(ResMatDir + "/MAT_Moon_Rock.mat", "MAT_Moon_Rock", texMoon, new Color(0.90f, 0.92f, 0.95f), 0.08f, Color.black);

            // Облачный слой с прозрачностью
            SavePlanetCloudsMat(ResMatDir + "/MAT_Planet_Clouds.mat", texClouds);

            // Кольца планет
            SavePlanetRingMat(ResMatDir + "/MAT_PlanetRing_Gold.mat", "MAT_PlanetRing_Gold", texRings, new Color(0.98f, 0.86f, 0.64f, 0.84f));
            SavePlanetRingMat(ResMatDir + "/MAT_PlanetRing_Violet.mat", "MAT_PlanetRing_Violet", texRings, new Color(0.76f, 0.62f, 1.00f, 0.82f));
            SavePlanetRingMat(ResMatDir + "/MAT_PlanetRing_Cyan.mat", "MAT_PlanetRing_Cyan", texRings, new Color(0.45f, 0.92f, 1.00f, 0.82f));

            // Fresnel-атмосферы (SpaceVR/PlanetAtmosphere)
            SavePlanetAtmoMat(ResMatDir + "/MAT_PlanetAtmo_Cyan.mat", "MAT_PlanetAtmo_Cyan", new Color(0.22f, 0.84f, 1.00f, 0.92f), 3.1f, 1.85f, 0.25f);
            SavePlanetAtmoMat(ResMatDir + "/MAT_PlanetAtmo_Ice.mat", "MAT_PlanetAtmo_Ice", new Color(0.48f, 0.92f, 1.00f, 0.90f), 3.3f, 1.75f, 0.28f);
            SavePlanetAtmoMat(ResMatDir + "/MAT_PlanetAtmo_Amber.mat", "MAT_PlanetAtmo_Amber", new Color(1.00f, 0.48f, 0.14f, 0.92f), 3.0f, 1.80f, 0.24f);
            SavePlanetAtmoMat(ResMatDir + "/MAT_PlanetAtmo_Violet.mat", "MAT_PlanetAtmo_Violet", new Color(0.66f, 0.36f, 1.00f, 0.94f), 3.1f, 1.90f, 0.26f);
            SavePlanetAtmoMat(ResMatDir + "/MAT_PlanetAtmo_Emerald.mat", "MAT_PlanetAtmo_Emerald", new Color(0.18f, 0.96f, 0.66f, 0.92f), 3.2f, 1.80f, 0.25f);
            SavePlanetAtmoMat(ResMatDir + "/MAT_PlanetAtmo_Magenta.mat", "MAT_PlanetAtmo_Magenta", new Color(0.98f, 0.32f, 0.82f, 0.94f), 3.0f, 1.95f, 0.26f);

            SaveNebulaCloudMat(ResMatDir + "/MAT_NebulaCloud.mat", glowTex);
        }

        private static void BakeSciFiSkybox()
        {
            string panoPath = CC0TexDir + "/SKY_CC0_Panorama.png";
            string starsPath = CC0TexDir + "/SKY_CC0_Stars.png";
            if (!File.Exists(panoPath)) return;

            var panoTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            panoTex.LoadImage(File.ReadAllBytes(panoPath), false);

            Texture2D starsTex = null;
            if (File.Exists(starsPath))
            {
                starsTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                starsTex.LoadImage(File.ReadAllBytes(starsPath), false);
            }

            int outW = panoTex.width;
            int outH = panoTex.height;
            Color32[] panoPx = panoTex.GetPixels32();
            Color32[] starsPx = starsTex != null ? starsTex.GetPixels32() : null;
            int sw = starsTex != null ? starsTex.width : 0;
            int sh = starsTex != null ? starsTex.height : 0;

            var outPx = new Color32[outW * outH];
            for (int y = 0; y < outH; y++)
            {
                int sy = sh > 0 ? Mathf.Clamp(y * sh / outH, 0, sh - 1) : 0;
                int rowOffset = y * outW;
                int starRowOffset = sy * sw;

                for (int x = 0; x < outW; x++)
                {
                    Color32 gp = panoPx[rowOffset + x];
                    float gr = gp.r / 255f;
                    float gg = gp.g / 255f;
                    float gb = gp.b / 255f;

                    // Сильно приглушаем светлый фон туманности, оставляя тёмно-космическую глубину и мягкое ядро галактики
                    float nr = Mathf.Pow(gr, 2.6f) * 0.34f;
                    float ng = Mathf.Pow(gg, 2.5f) * 0.36f;
                    float nb = Mathf.Pow(gb, 2.4f) * 0.44f;

                    if (starsPx != null)
                    {
                        int sx = (int)(((x * 2L) % outW) * sw / outW);
                        Color32 sp = starsPx[starRowOffset + sx];
                        float sr = Mathf.Max(0f, sp.r / 255f - 0.055f) * 1.45f;
                        float sg = Mathf.Max(0f, sp.g / 255f - 0.055f) * 1.45f;
                        float sb = Mathf.Max(0f, sp.b / 255f - 0.055f) * 1.45f;
                        nr = Mathf.Clamp01(nr + sr);
                        ng = Mathf.Clamp01(ng + sg);
                        nb = Mathf.Clamp01(nb + sb);
                    }

                    outPx[rowOffset + x] = new Color32(
                        (byte)Mathf.RoundToInt(nr * 255f),
                        (byte)Mathf.RoundToInt(ng * 255f),
                        (byte)Mathf.RoundToInt(nb * 255f),
                        255);
                }
            }

            Object.DestroyImmediate(panoTex);
            if (starsTex != null) Object.DestroyImmediate(starsTex);

            var deepTex = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
            deepTex.SetPixels32(outPx);
            deepTex.Apply();
            File.WriteAllBytes(DeepSkyTexPath, deepTex.EncodeToPNG());
            Object.DestroyImmediate(deepTex);

            AssetDatabase.ImportAsset(DeepSkyTexPath, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(DeepSkyTexPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.sRGBTexture = true;
                ti.SaveAndReimport();
            }

            var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DeepSkyTexPath);
            var panoShader = Shader.Find("Skybox/Panoramic");
            if (skyTex == null || panoShader == null) return;

            var skyMat = new Material(panoShader) { name = "SKY_Starfield" };
            skyMat.SetTexture("_MainTex", skyTex);
            skyMat.SetFloat("_Mapping", 1f);     // Latitude-Longitude Layout
            skyMat.SetFloat("_ImageType", 0f);   // 360 Degrees
            // В встроенном Skybox/Panoramic нейтральный _Tint = 0.5 (шейдер умножает на 2)
            skyMat.SetColor("_Tint", new Color(0.42f, 0.44f, 0.50f, 0.5f));
            skyMat.SetFloat("_Exposure", 0.85f);
            skyMat.SetFloat("_Rotation", 25f);

            EnsureFolderPath(Root + "/Materials");
            SaveOrUpdateMaterialAsset(SkyMatAssetPath, skyMat);
        }

        private static void BakeAtmosphereVolumeProfile()
        {
            EnsureFolderPath(Root + "/Settings");
            if (File.Exists(VolumeProfilePath))
                AssetDatabase.DeleteAsset(VolumeProfilePath);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "SpaceVolume";
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            AssetDatabase.AddObjectToAsset(tm, profile);

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(-0.10f);
            ca.contrast.Override(18f);
            ca.saturation.Override(12f);
            ca.colorFilter.Override(new Color(0.94f, 0.98f, 1.05f));
            AssetDatabase.AddObjectToAsset(ca, profile);

            var st = profile.Add<SplitToning>(true);
            st.shadows.Override(new Color(0.18f, 0.26f, 0.48f));
            st.highlights.Override(new Color(1.00f, 0.95f, 0.86f));
            st.balance.Override(-18f);
            AssetDatabase.AddObjectToAsset(st, profile);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.72f);
            bloom.scatter.Override(0.70f);
            bloom.tint.Override(new Color(0.84f, 0.94f, 1.00f));
            AssetDatabase.AddObjectToAsset(bloom, profile);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.26f);
            vig.smoothness.Override(0.48f);
            vig.color.Override(new Color(0.01f, 0.015f, 0.04f));
            AssetDatabase.AddObjectToAsset(vig, profile);

            var chr = profile.Add<ChromaticAberration>(true);
            chr.intensity.Override(0.08f);
            AssetDatabase.AddObjectToAsset(chr, profile);

            var fg = profile.Add<FilmGrain>(true);
            fg.type.Override(FilmGrainLookup.Thin1);
            fg.intensity.Override(0.14f);
            fg.response.Override(0.85f);
            AssetDatabase.AddObjectToAsset(fg, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static Texture2D ConfigurePlanetTextureImport(string path)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureShape = TextureImporterShape.Texture2D;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.maxTextureSize = 2048;
                ti.anisoLevel = 8;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D BakeSeamlessCloudTexture(string path, int w, int h, int seed)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pix = new Color[w * h];
            float ox = (seed * 37) % 1000;
            float oy = (seed * 73) % 1000;

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float lat = (v - 0.5f) * Mathf.PI;
                float cosLat = Mathf.Cos(lat);
                float sinLat = Mathf.Sin(lat);

                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float lon = u * Mathf.PI * 2f;

                    float sx = cosLat * Mathf.Cos(lon);
                    float sy = sinLat;
                    float sz = cosLat * Mathf.Sin(lon);

                    float swirl = FbmSphere(sx, sy, sz, 2.6f, ox, oy);
                    float detail = FbmSphere(sx + swirl * 0.35f, sy, sz - swirl * 0.35f, 6.2f, ox + 29.1f, oy + 17.4f);
                    float band = Mathf.Sin((v * 8f + swirl * 1.6f) * Mathf.PI) * 0.5f + 0.5f;
                    float density = swirl * 0.52f + detail * 0.34f + band * 0.14f;
                    float alpha = Mathf.SmoothStep(0.46f, 0.78f, density);

                    pix[y * w + x] = new Color(0.95f, 0.98f, 1.0f, alpha);
                }
            }

            tex.SetPixels(pix);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float FbmSphere(float sx, float sy, float sz, float freq, float ox, float oy)
        {
            float a = Mathf.PerlinNoise(sx * freq + ox, sy * freq + oy);
            float b = Mathf.PerlinNoise(sz * freq + ox + 13.7f, (sx + sy) * freq * 0.7f + oy + 7.1f);
            float c = Mathf.PerlinNoise((sx - sz) * freq * 1.4f + ox + 5.3f, (sy + sz) * freq * 1.4f + oy + 19.1f);
            return a * 0.45f + b * 0.35f + c * 0.20f;
        }

        private static Material SavePlanetLitMat(string path, string matName, Texture2D tex, Color baseTint, float smoothness, Color emission)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = matName };
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.SetTexture("_BaseMap", tex);
            }
            mat.color = baseTint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (tex != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", emission);
            }
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SavePlanetCloudsMat(string path, Texture2D cloudTex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "MAT_Planet_Clouds" };
            var tint = new Color(0.92f, 0.97f, 1.00f, 0.72f);
            if (cloudTex != null)
            {
                mat.mainTexture = cloudTex;
                mat.SetTexture("_BaseMap", cloudTex);
            }
            mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetFloat("_Smoothness", 0.15f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_EMISSION");
            if (cloudTex != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", cloudTex);
            mat.SetColor("_EmissionColor", new Color(0.08f, 0.12f, 0.18f));
            mat.renderQueue = 2980;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SavePlanetRingMat(string path, string matName, Texture2D tex, Color col)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = matName };
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.SetTexture("_BaseMap", tex);
            }
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 2995;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SavePlanetAtmoMat(string path, string matName, Color col, float power, float intensity, float nightMin)
        {
            var sh = Shader.Find("SpaceVR/PlanetAtmosphere")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = matName };
            mat.color = col;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Power")) mat.SetFloat("_Power", power);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            if (mat.HasProperty("_NightMin")) mat.SetFloat("_NightMin", nightMin);

            if (sh.name != "SpaceVR/PlanetAtmosphere")
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.SetInt("_Cull", (int)CullMode.Front);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            mat.renderQueue = 3005;
            return SaveOrUpdateMaterialAsset(path, mat);
        }

        private static Material SaveNebulaCloudMat(string path, Texture2D glowTex)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            var mat = new Material(sh) { name = "MAT_NebulaCloud" };
            mat.mainTexture = glowTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", glowTex);
            mat.color = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 2985;
            return SaveOrUpdateMaterialAsset(path, mat);
        }
    }
}
