using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmartFactory.Twin.Editor
{
    /// <summary>메뉴 SmartFactory &gt; Create Twin Scene: FactoryTwin 하나만 둔 씬을 만들고 빌드 설정에 등록한다.</summary>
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

        /// <summary>씬이 없으면 만들고, 빌드 설정 첫 번째에 등록한다 (배치 빌드에서도 사용).</summary>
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
