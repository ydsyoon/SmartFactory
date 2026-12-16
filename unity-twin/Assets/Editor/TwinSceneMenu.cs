using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmartFactory.Twin.Editor
{
    public static class TwinSceneMenu
    {
        public const string ScenePath = "Assets/Scenes/FactoryTwin.unity";

        [MenuItem("SmartFactory/Create Twin Scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureScene();
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log($"[Twin] {ScenePath} 생성 — Play 를 누르면 공장이 절차적으로 생성됩니다.");
        }
        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                new GameObject("FactoryTwin").AddComponent<FactoryTwin>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            var others = EditorBuildSettings.scenes.Where(s => s.path != ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(others).ToArray();
        }
    }
}
