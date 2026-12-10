using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SpaceVR.Editor
{
    /// <summary>Повторяемая Standalone-сборка для проверки на реальном PCVR-шлеме.</summary>
    public static class SpaceVRBuild
    {
        [MenuItem("SpaceVR/Собрать Windows VR (Development)")]
        public static void BuildWindowsVR()
        {
            BuildPlayer(Path.Combine("Build", "Windows"), BuildOptions.Development, "Development", cleanOutputDir: false);
        }

        [MenuItem("SpaceVR/Собрать Windows VR (Release)")]
        public static void BuildWindowsVRRelease()
        {
            BuildPlayer("ReleaseBuild", BuildOptions.None, "Release", cleanOutputDir: true);
        }

        private static void BuildPlayer(string relativeFolder, BuildOptions options, string label, bool cleanOutputDir)
        {
            HelixStationImporter.Prepare();
            ConfigureAudio();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outputDir = Path.Combine(projectRoot, relativeFolder);
            if (cleanOutputDir && Directory.Exists(outputDir))
                Directory.Delete(outputDir, true);
            Directory.CreateDirectory(outputDir);
            string outputPath = Path.Combine(outputDir, "SpaceVR.exe");

            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/SpaceVR/Scenes/Flight.unity" },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = options
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Сборка SpaceVR ({label}) не удалась: {report.summary.result}, ошибок: {report.summary.totalErrors}");

            Debug.Log($"[SpaceVR] Windows VR {label} build готов: {outputPath}");
        }

        public static void ConfigureAudio()
        {
            const string audioFolder = "Assets/SpaceVR/Resources/SpaceVR/Audio";
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { audioFolder });
            int sfxCount = 0;
            int musicCount = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                bool isMusic = path.Replace('\\', '/').IndexOf("/Music/", System.StringComparison.OrdinalIgnoreCase) >= 0;
                importer.forceToMono = !isMusic;
                importer.loadInBackground = false;
                var settings = importer.defaultSampleSettings;
                settings.preloadAudioData = !isMusic;
                settings.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                if (isMusic) musicCount++;
                else sfxCount++;
            }
            Debug.Log($"[SpaceVR] Настроено CC0-аудиоклипов: {sfxCount} SFX (mono, Vorbis 0.7, DecompressOnLoad) + {musicCount} BGM (stereo, Vorbis 0.7, Streaming).");
        }
    }
}
