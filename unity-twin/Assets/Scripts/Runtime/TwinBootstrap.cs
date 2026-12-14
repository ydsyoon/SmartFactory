using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>
    /// 씬에 FactoryTwin 이 없으면 자동으로 만든다. 빈 씬(기본 SampleScene 포함)에서 Play 만 눌러도 트윈이 뜬다.
    /// </summary>
    public static class TwinBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureTwin()
        {
#if UNITY_2023_1_OR_NEWER
            var existing = Object.FindFirstObjectByType<FactoryTwin>();
#else
            var existing = Object.FindObjectOfType<FactoryTwin>();
#endif
            if (existing != null) return;
            new GameObject("FactoryTwin").AddComponent<FactoryTwin>();
        }
    }
}
