using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Одна кнопка для Фазы 1 RoadMap: папки, конфиги, теги и слои, сцены, Build Settings, XR под Quest 3.
    /// Повторный запуск безопасен: существующие ассеты и сцены не перезаписываются.
    /// </summary>
    public static class Phase1Setup
    {
        [MenuItem("Last Train/Setup/Phase 1 — Project Setup")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureFolders();
            DefaultConfigFactory.CreateAll();
            Phase1PlatformSetup.ConfigureAll();
            Phase1SceneBuilder.BuildAll();

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ProjectPaths.Scene(Core.SceneNames.Bootstrap));
            Debug.Log("[Setup] Фаза 1 готова. Запускайте Play из Bootstrap.");
        }

        static void EnsureFolders()
        {
            foreach (var folder in ProjectPaths.AllFolders)
            {
                if (AssetDatabase.IsValidFolder(folder))
                    continue;
                var slash = folder.LastIndexOf('/');
                AssetDatabase.CreateFolder(folder[..slash], folder[(slash + 1)..]);
            }
        }
    }
}
