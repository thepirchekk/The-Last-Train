using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 2 RoadMap: руки и контроллеры в риге, физические кнопки, заготовка рукоятки, тестовая сцена.
    /// Повторный запуск безопасен.
    /// </summary>
    public static class Phase2Setup
    {
        [MenuItem("Last Train/Setup/Phase 2 — XR Hands & Cockpit Buttons")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            GrayboxKit.CreateMaterials();
            PlaceholderAudio.CreateAll();
            Phase2RigBuilder.UpgradeRig();
            Phase2TestSceneBuilder.Build();

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Phase2TestSceneBuilder.ScenePath);
            Debug.Log("[Setup] Фаза 2 готова. Откройте Phase2_CockpitTest и запустите Play.");
        }
    }
}
