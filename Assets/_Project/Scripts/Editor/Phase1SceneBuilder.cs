using LastTrain.Core;
using LastTrain.DebugTools;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Собирает пустые сцены Фазы 1: Bootstrap, MainMenu, Metro и сидячий XR-риг.
    /// Существующие сцены не пересобираются.
    /// </summary>
    static class Phase1SceneBuilder
    {
        const string RigPrefabPath = ProjectPaths.Prefabs + "/XR Rig (Seated).prefab";
        const float SeatedEyeHeight = 1.2f;

        public static void BuildAll()
        {
            var rig = GetOrCreateRigPrefab();
            BuildIfMissing(SceneNames.Bootstrap, () => BuildBootstrap(rig));
            BuildIfMissing(SceneNames.MainMenu, () => BuildMainMenu(rig));
            BuildIfMissing(SceneNames.Metro, () => BuildMetro(rig));

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ProjectPaths.Scene(SceneNames.Bootstrap), true),
                new EditorBuildSettingsScene(ProjectPaths.Scene(SceneNames.MainMenu), true),
                new EditorBuildSettingsScene(ProjectPaths.Scene(SceneNames.Metro), true),
            };
        }

        static void BuildIfMissing(string sceneName, System.Action build)
        {
            var path = ProjectPaths.Scene(sceneName);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Setup] Сцена создана: {path}");
        }

        static void BuildBootstrap(GameObject rig)
        {
            var camera = InstantiateRig(rig).GetComponentInChildren<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            new GameObject("[AppBootstrap]", typeof(AppBootstrap));
        }

        static void BuildMainMenu(GameObject rig)
        {
            InstantiateRig(rig);
            CreateLight(new Color(0.8f, 0.85f, 1f), 0.6f);
            CreateFloor("Floor", new Vector3(4f, 1f, 4f));
            CreateNavigator(DebugSceneNavigator.Mode.MainMenu);
        }

        static void BuildMetro(GameObject rig)
        {
            InstantiateRig(rig);
            CreateLight(new Color(1f, 0.85f, 0.7f), 0.25f);
            CreateFloor("Depot Floor (graybox)", new Vector3(6f, 1f, 20f));

            var track = new GameObject("Depot Track (graybox)");
            foreach (var x in new[] { -0.76f, 0.76f })
            {
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "Rail";
                rail.transform.SetParent(track.transform);
                rail.transform.localPosition = new Vector3(x, 0.08f, 40f);
                rail.transform.localScale = new Vector3(0.08f, 0.16f, 160f);
            }

            CreateNavigator(DebugSceneNavigator.Mode.Metro);
        }

        static GameObject GetOrCreateRigPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
            if (existing != null)
                return existing;

            var root = new GameObject("XR Rig (Seated)");
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);
            offset.transform.localPosition = new Vector3(0f, SeatedEyeHeight, 0f);

            var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetParent(offset.transform, false);
            var camera = cameraGo.GetComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;

            var poseDriver = cameraGo.AddComponent<TrackedPoseDriver>();
            poseDriver.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            poseDriver.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            poseDriver.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState", expectedControlType: "Integer"));

            // Игрок сидит: Device-режим отсчитывает высоту от точки рецентра гарнитуры, а не от пола.
            var origin = root.AddComponent<XROrigin>();
            origin.Origin = root;
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = camera;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = SeatedEyeHeight;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, RigPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject InstantiateRig(GameObject prefab)
        {
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        static void CreateLight(Color color, float intensity)
        {
            var go = new GameObject("Directional Light", typeof(Light));
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = go.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        static void CreateFloor(string name, Vector3 scale)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = name;
            floor.transform.localScale = scale;
            floor.isStatic = true;
        }

        static void CreateNavigator(DebugSceneNavigator.Mode mode)
        {
            var go = new GameObject("[Debug Navigator]");
            go.transform.position = new Vector3(0f, SeatedEyeHeight + 0.1f, 2f);

            var label = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            label.fontSize = 64;
            label.characterSize = 0.012f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(0.9f, 0.95f, 1f);
            label.text = mode.ToString();

            var navigator = go.AddComponent<DebugSceneNavigator>();
            var serialized = new SerializedObject(navigator);
            serialized.FindProperty("mode").enumValueIndex = (int)mode;
            serialized.FindProperty("label").objectReferenceValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
