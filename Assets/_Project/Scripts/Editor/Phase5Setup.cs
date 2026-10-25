using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 5 RoadMap: маршрут из 13 станций, двери вагона, пульт дверей, табло подъезда, пул тоннеля.
    /// Повторный запуск безопасен.
    /// </summary>
    public static class Phase5Setup
    {
        [MenuItem("Last Train/Setup/Phase 5 — Route & Stations")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            GrayboxKit.CreateMaterials();
            PlaceholderAudio.CreateAll();
            Phase5CabUpgrade.Upgrade();
            Phase5RouteBuilder.Build();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 5 готова. Metro: запуск → поездка до станции → стоп у знака → двери.");
        }
    }
}
