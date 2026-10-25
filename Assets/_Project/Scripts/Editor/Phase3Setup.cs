using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 3 RoadMap: кабина с пультом запуска, блокировка тяги, депо с воротами в сцене Metro.
    /// Повторный запуск безопасен.
    /// </summary>
    public static class Phase3Setup
    {
        [MenuItem("Last Train/Setup/Phase 3 — Depot Startup")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            GrayboxKit.CreateMaterials();
            PlaceholderAudio.CreateAll();
            Phase3CabBuilder.GetOrCreatePrefab();
            Phase3MetroBuilder.Build();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 3 готова. Запускайте Play из Bootstrap или Metro.");
        }
    }
}
