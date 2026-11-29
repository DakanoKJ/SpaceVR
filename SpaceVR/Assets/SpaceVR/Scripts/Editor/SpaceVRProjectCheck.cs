using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpaceVR.Editor
{
    public static class SpaceVRProjectCheck
    {
        public static void RunPlayModeSmokeTest()
        {
            EditorSceneManager.OpenScene("Assets/SpaceVR/Scenes/Flight.unity", OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        public static void Run()
        {
            var report = new StringBuilder();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SpaceVR/Resources/SpaceVR/Station/Station_Orion7.fbx");
            if (model == null)
            {
                report.AppendLine("FAIL: модель Station_Orion7.fbx не загружена");
            }
            else
            {
                report.AppendLine("OK: модель станции загружена");
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    var renderer = t.GetComponent<Renderer>();
                    report.AppendLine($"MODEL {t.name} local={t.localPosition} world={t.position}" +
                        (renderer != null ? $" bounds={renderer.bounds.center} size={renderer.bounds.size}" : ""));
                }
            }

            var scene = EditorSceneManager.OpenScene("Assets/SpaceVR/Scenes/Flight.unity", OpenSceneMode.Single);
            int missingScripts = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            }
            report.AppendLine(missingScripts == 0 ? "OK: Missing Script в сцене нет" : $"FAIL: Missing Script: {missingScripts}");

            string directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "Logs");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "project-check.log"), report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());
        }
    }
}
