using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SmartFactory.Twin.Editor
{
    /// <summary>
    /// 배치 빌드:
    /// Unity -batchmode -quit -projectPath unity-twin -executeMethod SmartFactory.Twin.Editor.TwinBuild.BuildWindows -logFile -
    /// </summary>
    public static class TwinBuild
    {
        [MenuItem("SmartFactory/Build/Windows")]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds", "Windows", "FactoryTwin.exe"));

        [MenuItem("SmartFactory/Build/WebGL")]
        public static void BuildWebGL() => Build(BuildTarget.WebGL, Path.Combine("Builds", "WebGL"));

        private static void Build(BuildTarget target, string output)
        {
            TwinSceneMenu.EnsureScene();
            PlayerSettings.runInBackground = true; // 창이 비활성이어도 STOMP 수신/데모 진행
            var options = new BuildPlayerOptions
            {
                scenes = new[] { TwinSceneMenu.ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Twin] 빌드 성공 {target}: {output} ({summary.totalSize / (1024 * 1024)} MB)");
                return;
            }
            Debug.LogError($"[Twin] 빌드 실패 {target}: {summary.result}, 오류 {summary.totalErrors}건");
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
