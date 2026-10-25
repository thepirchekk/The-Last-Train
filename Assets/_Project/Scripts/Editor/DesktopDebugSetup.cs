using LastTrain.Core;
using LastTrain.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Отладочное управление без гарнитуры для Metro и тестовой сцены кабины: обзор мышью,
    /// нажатие кнопок пульта мышью и подсказка по клавишам. В релизной сборке отключается.
    /// </summary>
    public static class DesktopDebugSetup
    {
        const string ObjectName = "[Dev] Desktop Controls";

        [MenuItem("Last Train/Setup/Desktop Debug Controls")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            foreach (var path in new[] { ProjectPaths.Scene(SceneNames.Metro), Phase2TestSceneBuilder.ScenePath })
            {
                var scene = EditorSceneManager.OpenScene(path);
                if (GameObject.Find(ObjectName) == null)
                {
                    var go = new GameObject(ObjectName, typeof(DevelopmentOnly), typeof(DebugMouseLook), typeof(DebugControlsHelp));
                    // В тестовой сцене кабины мышиное нажатие уже есть отдельным объектом.
                    if (Object.FindAnyObjectByType<DebugMousePoker>() == null)
                        go.AddComponent<DebugMousePoker>();
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            Debug.Log("[Setup] Desktop Debug Controls добавлены в Metro и Phase2_CockpitTest.");
        }
    }
}
