using LastTrain.Core;
using LastTrain.Passengers;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Пересборка маршрута после правки конфигов станций: станции, тоннельный стример, RouteManager и тупик
    /// строятся заново (сплайн детерминирован), ссылка PassengerSystem на маршрут переподключается.
    /// </summary>
    public static class RouteRebuild
    {
        static readonly string[] Generated = { "Stations", "Line End", "Tunnel Streamer", "Route Manager" };

        [MenuItem("Last Train/Setup/Rebuild Route & Stations")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var cleared = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            foreach (var name in Generated)
            {
                var go = GameObject.Find(name);
                if (go != null)
                    Object.DestroyImmediate(go);
            }
            // Сборщик сам открывает сцену с диска, поэтому удаление нужно сохранить до сборки.
            EditorSceneManager.MarkSceneDirty(cleared);
            EditorSceneManager.SaveScene(cleared);

            Phase5RouteBuilder.Build();

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var passengers = Object.FindAnyObjectByType<PassengerSystem>();
            if (passengers != null)
            {
                var so = new SerializedObject(passengers);
                so.FindProperty("route").objectReferenceValue = Object.FindAnyObjectByType<RouteManager>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Setup] Маршрут пересобран");
        }
    }
}
