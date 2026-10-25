using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>Фаза 10 RoadMap: Громила, перегоны и директор ужаса. Повторный запуск безопасен.</summary>
    public static class Phase10Setup
    {
        [MenuItem("Last Train/Setup/Phase 10 — Brute & Segments")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PlaceholderAudio.CreateAll();
            Phase10SegmentBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 10 готова. Состав монстров по перегонам — из SegmentConfig.");
        }
    }
}
