using System;
using System.IO;
using System.Linq;
using LastTrain.Cockpit;
using LastTrain.World;
using LastTrain.Monsters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    public static class DriveThroughUpdate
    {
        public static void Apply()
        {
            PremiumCabSetup.Run();
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Metro.unity");
            var tunnel = UnityEngine.Object.FindAnyObjectByType<TunnelStreamer>();
            if (tunnel == null)
                throw new InvalidOperationException("Missing tunnel geometry.");
            BakeWall(tunnel);
            CalibrateFeet();
            EditorSceneManager.MarkSceneDirty(tunnel.gameObject.scene);
            EditorSceneManager.SaveScene(tunnel.gameObject.scene);
            var cab = UnityEngine.Object.FindAnyObjectByType<CabScreenMenu>().transform;
            foreach (var panel in new[] { "Tools Console", "Door Console" })
            {
                var part = cab.Find(panel);
                if (Mathf.Abs(part.localPosition.x) > .39f)
                    throw new InvalidOperationException("Control row still outside comfortable reach.");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DriveThrough] Updated cab prefab, main menu and Metro; controls centred.");
        }

        static void BakeWall(TunnelStreamer tunnel)
        {
            var prefab = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith("Tunnel Segment (graybox).prefab", StringComparison.Ordinal));
            var section = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));
            try
            {
                section.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var filters = section.GetComponentsInChildren<MeshFilter>(true)
                    .Where(f => f.name.StartsWith("LOD0", StringComparison.OrdinalIgnoreCase) && f.name.IndexOf("wall", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                if (filters.Length == 0)
                    throw new InvalidOperationException("Tube wall mesh not found.");
                var colliders = filters.Select(f => { var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; return c; }).ToArray();
                Physics.SyncTransforms();
                var so = new SerializedObject(tunnel);
                var samples = so.FindProperty("wallProfile");
                samples.arraySize = 9;
                for (int i = 0; i < samples.arraySize; i++)
                {
                    float height = .6f + .3f * i;
                    var item = samples.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("height").floatValue = height;
                    foreach (int side in new[] { -1, 1 })
                    {
                        RaycastHit nearest = default;
                        bool found = false;
                        foreach (var collider in colliders)
                        {
                            var ray = new Ray(new Vector3(0f, height, collider.bounds.center.z), Vector3.right * side);
                            if (collider.Raycast(ray, out var hit, 10f) && (!found || hit.distance < nearest.distance))
                            { nearest = hit; found = true; }
                        }
                        if (!found)
                            throw new InvalidOperationException("No tube wall at height " + height);
                        string key = side < 0 ? "left" : "right";
                        item.FindPropertyRelative(key).vector2Value = new Vector2(nearest.point.x, nearest.point.y);
                        item.FindPropertyRelative(key + "Normal").vector2Value = new Vector2(nearest.normal.x, nearest.normal.y).normalized;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[DriveThrough] Wall contact profile baked from imported tube triangles.");
            }
            finally { UnityEngine.Object.DestroyImmediate(section); }
        }

        static void CalibrateFeet()
        {
            const string path = "Assets/_Project/Prefabs/Crawler (graybox).prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var body = root.transform.Find("Body");
                float min = float.PositiveInfinity;
                foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh);
                    foreach (var vertex in mesh.vertices)
                        min = Mathf.Min(min, body.InverseTransformPoint(skin.transform.TransformPoint(vertex)).y);
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
                if (float.IsInfinity(min))
                    throw new InvalidOperationException("Crawler feet mesh missing.");
                // У прежнего выравнивания ноги были на .6 м выше корня: убираем зазор и на крыше, и на стене.
                var art = body.Find("Art (Animated)");
                if (art == null)
                    throw new InvalidOperationException("Crawler animated model missing.");
                art.localPosition -= Vector3.up * min;
                var so = new SerializedObject(root.GetComponent<MonsterController>());
                so.FindProperty("calibratedWallSole").boolValue = true;
                so.FindProperty("wallSoleHeight").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[DriveThrough] Crawler foot plane: " + min);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        public static void Release()
        {
            string result = WindowsBuild.Build(false);
            Debug.Log("[DriveThrough Release] " + result);
            if (!result.StartsWith("Succeeded", StringComparison.Ordinal))
                throw new InvalidOperationException(result);
        }
    }
}
