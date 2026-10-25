using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 8 RoadMap: здоровье и разрушение, пул эффектов. Повторный запуск безопасен.
    /// </summary>
    public static class Phase8Setup
    {
        [MenuItem("Last Train/Setup/Phase 8 — Health & Destruction")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PlaceholderAudio.CreateAll();
            Phase8HealthBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 8 готова. Без гарнитуры: J — урон поезду, Shift+J — разрушить.");
        }
    }
}
