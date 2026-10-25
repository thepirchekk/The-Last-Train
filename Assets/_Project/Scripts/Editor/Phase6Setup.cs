using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 6 RoadMap: пассажиры на платформах, посадка, счётчик в кабине. Повторный запуск безопасен.
    /// </summary>
    public static class Phase6Setup
    {
        [MenuItem("Last Train/Setup/Phase 6 — Passengers")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Phase6PassengerBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 6 готова. Пассажиры ждут на платформе следующей станции.");
        }
    }
}
