using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Сборка APK для Meta Quest 3. Development-сборка оставляет отладочные объекты (RoadMap, Фаза 20).
    /// </summary>
    public static class QuestBuild
    {
        const string OutputFolder = "Builds/Quest3";

        [MenuItem("Last Train/Build/Quest 3 — Development APK")]
        public static void BuildDevelopmentMenu() => Log(BuildGame(development: true, run: false));

        [MenuItem("Last Train/Build/Quest 3 — Development APK, Build And Run")]
        public static void BuildAndRunMenu() => Log(BuildGame(development: true, run: true));

        [MenuItem("Last Train/Build/Quest 3 — Release APK")]
        public static void BuildReleaseMenu() => Log(BuildGame(development: false, run: false));

        [MenuItem("Last Train/Build/Quest 3 — Cockpit Test APK (Phase 2 scene)")]
        public static void BuildCockpitTestMenu() => Log(BuildScenes(new[] { Phase2TestSceneBuilder.ScenePath }, "LastTrain-CockpitTest.apk", true, false));

        /// <summary>Основной поток: Bootstrap → MainMenu → Metro (включённые сцены Build Settings).</summary>
        public static string BuildGame(bool development, bool run)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            return BuildScenes(scenes, development ? "LastTrain-dev.apk" : "LastTrain.apk", development, run);
        }

        public static string BuildScenes(string[] scenes, string fileName, bool development, bool run)
        {
            var problems = Validate();
            if (problems.Count > 0)
                return "Сборка отменена:\n- " + string.Join("\n- ", problems);

            Directory.CreateDirectory(OutputFolder);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputFolder, fileName),
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = (development ? BuildOptions.Development : BuildOptions.None) | (run ? BuildOptions.AutoRunPlayer : BuildOptions.None)
            };

            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            var size = summary.result == BuildResult.Succeeded && File.Exists(options.locationPathName)
                ? new FileInfo(options.locationPathName).Length / (1024f * 1024f)
                : 0f;
            var errors = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).Take(10);
            return $"{summary.result}: {options.locationPathName} ({size:0.0} MB, {summary.totalTime.TotalSeconds:0} s, ошибок {summary.totalErrors}, предупреждений {summary.totalWarnings})"
                + (summary.totalErrors > 0 ? "\n" + string.Join("\n", errors) : string.Empty);
        }

        /// <summary>Проверки, без которых APK не запустится на Quest как VR-приложение.</summary>
        public static List<string> Validate()
        {
            var problems = new List<string>();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                problems.Add("активная платформа не Android");

            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (general == null || general.Manager == null || !general.Manager.activeLoaders.Any(l => l is OpenXRLoader))
                problems.Add("для Android не назначен OpenXR loader");
            else if (!general.InitManagerOnStart)
                problems.Add("XR не инициализируется при старте");

            var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (openXR == null || !openXR.GetFeatures().Any(f => f != null && f.enabled && f.GetType().Name == "MetaQuestFeature"))
                problems.Add("не включена фича OpenXR Meta Quest Support");

            if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
                problems.Add("архитектура должна быть только ARM64");
            return problems;
        }

        static void Log(string result)
        {
            if (result.StartsWith("Succeeded"))
                Debug.Log("[QuestBuild] " + result);
            else
                Debug.LogError("[QuestBuild] " + result);
        }
    }
}
