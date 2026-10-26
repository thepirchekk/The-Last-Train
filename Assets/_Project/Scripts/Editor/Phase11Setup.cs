using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Motion;
using LastTrain.Train;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 11 RoadMap: адаптер FutuRift V2. Mock-платформу создаёт GameManager при запуске,
    /// источник движения и адаптер — на поезде в Metro. Повторный запуск безопасен.
    /// </summary>
    public static class Phase11Setup
    {
        const string MotionConfigPath = ProjectPaths.Configs + "/MotionConfig.asset";

        [MenuItem("Last Train/Setup/Phase 11 — Motion Platform")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            DefaultConfigFactory.CreateAll();
            SetupMetro();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 11 готова. Без FutuRift используется MockMotionPlatform, команды видны на отладочном табло.");
        }

        static void SetupMetro()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var config = AssetDatabase.LoadAssetAtPath<MotionConfig>(MotionConfigPath);
            var train = Object.FindAnyObjectByType<TrainController>();
            if (train == null || config == null)
            {
                Debug.LogError("[Setup] В Metro нет поезда или не найден MotionConfig");
                return;
            }

            var source = train.GetComponent<TrainMotionSource>();
            if (source == null)
                source = train.gameObject.AddComponent<TrainMotionSource>();
            var sourceSo = new SerializedObject(source);
            sourceSo.FindProperty("train").objectReferenceValue = train;
            sourceSo.ApplyModifiedPropertiesWithoutUndo();

            var adapter = train.GetComponent<MotionPlatformAdapter>();
            if (adapter == null)
                adapter = train.gameObject.AddComponent<MotionPlatformAdapter>();
            var adapterSo = new SerializedObject(adapter);
            adapterSo.FindProperty("config").objectReferenceValue = config;
            adapterSo.FindProperty("motionSource").objectReferenceValue = source;
            adapterSo.FindProperty("hull").objectReferenceValue = train.GetComponentInChildren<TrainHull>();
            adapterSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
