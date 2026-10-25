using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 7 RoadMap: электроразряд и гудок, индикаторы батареи и воздуха, тестовые цели. Повторный запуск безопасен.
    /// </summary>
    public static class Phase7Setup
    {
        [MenuItem("Last Train/Setup/Phase 7 — Shock & Horn")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            GrayboxKit.CreateMaterials();
            PlaceholderAudio.CreateAll();
            Phase7ToolsBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 7 готова. Без гарнитуры: F — разряд, удерживать H — гудок.");
        }
    }
}
