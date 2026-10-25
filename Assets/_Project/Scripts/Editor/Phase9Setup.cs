using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>Фаза 9 RoadMap: монстр «Ползун» и базовый ИИ. Повторный запуск безопасен.</summary>
    public static class Phase9Setup
    {
        [MenuItem("Last Train/Setup/Phase 9 — Crawler")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PlaceholderAudio.CreateAll();
            Phase9CrawlerBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 9 готова. Ползуны появляются в тоннеле после запуска поезда.");
        }
    }
}
