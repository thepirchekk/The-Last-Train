using System;
using System.IO;
using System.Linq;
using LastTrain.DebugTools;
using LastTrain.Cockpit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>Проверка ссылок после упрощения кода. Ничего не пересобирает и не меняет сцены.</summary>
    public static class SimplificationAudit
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int prefabs = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] {"Assets/_Project/Prefabs"}))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    CheckTree(root, path);
                    if (path == Phase3CabBuilder.CabPrefabPath)
                    {
                        DebugKeyboardInput[] inputs = root.GetComponentsInChildren<DebugKeyboardInput>(true);
                        if (inputs.Length != 1) throw new Exception("Expected one shared keyboard component in cab.");
                        SerializedObject data = new SerializedObject(inputs[0]);
                        foreach (string field in new[] {"lever", "shock", "horn", "hull"})
                            if (data.FindProperty(field).objectReferenceValue == null)
                                throw new Exception("Keyboard binding lost: " + field);
                        foreach (string field in new[] {"throttleEnabled", "toolsEnabled", "damageEnabled"})
                            if (!data.FindProperty(field).boolValue) throw new Exception("Keyboard feature disabled: " + field);
                        if (root.GetComponentsInChildren<CockpitButton>(true).Length != 8)
                            throw new Exception("Cab button count changed.");
                    }
                    prefabs++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            int scenes = 0;
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                if (!entry.enabled) continue;
                var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                foreach (GameObject root in scene.GetRootGameObjects()) CheckTree(root, entry.path);
                scenes++;
            }
            EditorSceneManager.OpenScene(ProjectPaths.Scene("Metro"));
            Directory.CreateDirectory(".tmp/simplify-runtime");
            File.WriteAllText(".tmp/simplify-runtime/asset-audit.txt", "Missing scripts: 0\nCab keyboard bindings: 4/4\nCab controls: 8\nPrefabs: " + prefabs + "\nScenes: " + scenes + "\n");
            Debug.Log("[SimplificationAudit] Passed. Prefabs " + prefabs + ", scenes " + scenes + ", no missing scripts or keyboard references.");
        }

        static void CheckTree(GameObject root, string path)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) != 0)
                    throw new Exception("Missing script: " + path + "/" + child.name);
        }
    }
}
