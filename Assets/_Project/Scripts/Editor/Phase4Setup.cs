using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 4 RoadMap: рукоятка машиниста со ступенями и бдительностью, движение поезда по сплайну, пробная трасса.
    /// Повторный запуск безопасен.
    /// </summary>
    public static class Phase4Setup
    {
        [MenuItem("Last Train/Setup/Phase 4 — Throttle & Spline Driving")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            GrayboxKit.CreateMaterials();
            PlaceholderAudio.CreateAll();
            Phase4CabUpgrade.Upgrade();
            Phase4TrackBuilder.Build();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 4 готова. В Metro: запуск, затем W/S — ступени рукоятки без гарнитуры.");
        }
    }
}
