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
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outputPath = Path.GetFullPath(Path.Combine(projectRoot, "..", "Build", "Windows", "SpaceVR.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/SpaceVR/Scenes/Flight.unity" },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Сборка SpaceVR не удалась: {report.summary.result}, ошибок: {report.summary.totalErrors}");

            Debug.Log($"[SpaceVR] Windows VR Development build готов: {outputPath}");
        }
    }
}
