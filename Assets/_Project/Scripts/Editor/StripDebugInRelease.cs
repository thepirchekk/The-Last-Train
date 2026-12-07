using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// RoadMap, Фаза 20: в релизной (не Development) сборке из сцен вырезаются отладочные инструменты —
    /// компоненты LastTrain.DebugTools, а объекты «Debug …» и «[Dev] …» удаляются целиком (табло, тестовые цели).
    /// В редакторе и Development Build всё остаётся.
    /// </summary>
    sealed class StripDebugInRelease : IProcessSceneWithReport
    {
        const string DebugNamespace = "LastTrain.DebugTools";

        static bool DesktopInput(MonoBehaviour behaviour) => behaviour is LastTrain.DebugTools.DebugMouseLook
            || behaviour is LastTrain.DebugTools.DebugMousePoker || behaviour is LastTrain.DebugTools.DebugKeyboardInput;

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // report == null — вход в Play Mode в редакторе.
            if (report == null || (report.summary.options & BuildOptions.Development) != 0)
                return;
            Strip(scene);
        }

        /// <summary>Убирает отладку из сцены; возвращает, сколько отладочных компонентов осталось (должно быть 0).</summary>
        internal static int Strip(Scene scene)
        {
            // Из экземпляра префаба объекты не удаляются: в копии сцены для сборки распаковываем их.
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                        PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }
            }
            var removedObjects = 0;
            var removedComponents = 0;
            var doomed = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Debug ") || t.name.StartsWith("[Debug") || t.name.StartsWith("[Dev]"))
                        doomed.Add(t.gameObject);
                }
            }
            foreach (var go in doomed)
            {
                if (go == null)
                    continue;
                bool input = false;
                foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
                    input |= DesktopInput(behaviour);
                if (input)
                {
                    go.name = "Desktop Controls";
                    foreach (var marker in go.GetComponentsInChildren<LastTrain.DebugTools.DevelopmentOnly>(true))
                        Object.DestroyImmediate(marker);
                    continue;
                }
                Object.DestroyImmediate(go);
                removedObjects++;
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || behaviour.GetType().Namespace != DebugNamespace)
                        continue;
                    if (DesktopInput(behaviour))
                        continue;
                    Object.DestroyImmediate(behaviour);
                    removedComponents++;
                }
            }
            Debug.Log($"[Build] {scene.name}: убрано отладочных объектов {removedObjects}, компонентов {removedComponents}");
            var left = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && behaviour.GetType().Namespace == DebugNamespace && !DesktopInput(behaviour))
                        left++;
                }
            }
            return left;
        }
    }
}
