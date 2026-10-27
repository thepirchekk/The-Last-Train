using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Сборка для Windows: VR через Quest Link / Air Link (OpenXR, рантайм Meta на ПК).
    /// Development-сборка оставляет управление мышью и клавиатурой, если шлем не подключён.
    /// После сборки активной остаётся платформа Windows; для APK переключите обратно на Android.
    /// </summary>
    public static class WindowsBuild
    {
        const string OutputFolder = "Builds/Windows";

        [MenuItem("Last Train/Build/Windows — VR (Quest Link), Development")]
        public static void BuildDevelopmentMenu() => Debug.Log("[WindowsBuild] " + Build(true));

        [MenuItem("Last Train/Build/Windows — VR (Quest Link), Release")]
        public static void BuildReleaseMenu() => Debug.Log("[WindowsBuild] " + Build(false));

        public static string Build(bool development)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64
                && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                return "Не удалось переключить платформу на Windows";

            var folder = Path.Combine(OutputFolder, development ? "Development" : "Release");
            Directory.CreateDirectory(folder);
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(folder, "LastTrain.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? BuildOptions.Development : BuildOptions.None
            };
            var summary = BuildPipeline.BuildPlayer(options).summary;
            return $"{summary.result}: {Path.GetFullPath(options.locationPathName)} ({summary.totalTime.TotalSeconds:0} s, ошибок {summary.totalErrors})";
        }
    }
}
