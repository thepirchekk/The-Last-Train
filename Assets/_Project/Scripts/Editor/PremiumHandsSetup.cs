using System;
using System.IO;
using System.Linq;
using LastTrain.XR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastTrain.EditorTools
{
    /// <summary>Install and check the glove meshes; all tracking, grip and poke points remain on the original rig.</summary>
    public static class PremiumHandsSetup
    {
        const string RigPath = ProjectPaths.Prefabs + "/XR Rig (Seated).prefab";
        const string Output = ".tmp/hands-premium";

        [MenuItem("Last Train/Art/Apply Premium Gloves")]
        public static void Run()
        {
            PremiumCabSetup.Run(); // Also removes both right-door buttons and updates the menu cab.
            StationArtLibrary.ApplyHands();
            var rig = PrefabUtility.LoadPrefabContents(RigPath);
            try
            {
                foreach (var hand in rig.GetComponentsInChildren<HandController>(true)) Validate(hand);
            }
            finally { PrefabUtility.UnloadPrefabContents(rig); }
            AssetDatabase.SaveAssets();
            Preview();
            Debug.Log("[PremiumHands] Both hands installed, no sleeves; tip positions and pose references validated.");
        }

        static void Validate(HandController hand)
        {
            var visual = hand.transform.Find("Hand Visual");
            var art = visual.Find("Hand Art");
            if (art.childCount != 2) throw new InvalidOperationException("Expected pointing and grip meshes only, without sleeves.");
            var prefix = hand.Side == HandSide.Left ? "HandLeft_" : "HandRight_";
            var point = art.Find(prefix + "Point");
            var fist = art.Find(prefix + "Fist");
            if (point == null || fist == null) throw new InvalidOperationException("Missing glove pose.");
            if (!point.gameObject.activeSelf || fist.gameObject.activeSelf)
                throw new InvalidOperationException("Incorrect default hand pose.");
            var pose = new SerializedObject(visual.GetComponent<HandPose>());
            if (pose.FindProperty("point").objectReferenceValue != point.gameObject ||
                pose.FindProperty("fist").objectReferenceValue != fist.gameObject)
                throw new InvalidOperationException("Pose switching lost its mesh references.");
            var tip = visual.GetComponentInChildren<PokeTip>(true);
            var mesh = point.GetComponent<MeshFilter>().sharedMesh;
            var nearest = mesh.vertices.Min(v => Vector3.Distance(point.TransformPoint(v), tip.Position));
            if (nearest > tip.Radius + .005f)
                throw new InvalidOperationException($"{hand.Side} fingertip does not match its interaction point: {nearest:0.000} m");
            foreach (var child in new[] { point, fist })
            {
                var vertices = child.GetComponent<MeshFilter>().sharedMesh.vertices;
                var minForward = vertices.Min(v => visual.InverseTransformPoint(child.TransformPoint(v)).z);
                if (minForward < -.116f) throw new InvalidOperationException("A sleeve or forearm is still present.");
            }
            Debug.Log($"[PremiumHands] {hand.Side}: fingertip distance {nearest * 1000f:0.0} mm, two poses, no forearm.");
        }

        public static void Preview()
        {
            Directory.CreateDirectory(Output);
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));
            PrefabUtility.UnpackPrefabInstance(rig, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var hands = rig.GetComponentsInChildren<HandController>(true);
            var roots = hands.Select(h => h.transform.Find("Hand Visual/Hand Art")).ToArray();
            // A tabletop-style inspection of both exact imported meshes, independent of XR tracking.
            for (var i = 0; i < roots.Length; i++)
            {
                roots[i].SetParent(null, false);
                roots[i].SetPositionAndRotation(new Vector3(i == 0 ? -.065f : .065f, 0, 0), Quaternion.identity);
            }
            Object.DestroyImmediate(rig);
            var light = new GameObject("Glove preview key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.0f;
            light.transform.rotation = Quaternion.Euler(45, -25, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .4f, .42f);
            RenderSettings.fog = false;
            var camera = new GameObject("Glove preview camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.11f, .125f, .14f);
            camera.nearClipPlane = .005f;
            camera.fieldOfView = 42;
            camera.transform.position = new Vector3(.04f, .25f, .23f);
            camera.transform.LookAt(new Vector3(0, -.005f, -.005f));
            Capture(camera, "unity-point.png");
            foreach (var art in roots)
                foreach (Transform child in art)
                    child.gameObject.SetActive(child.name.EndsWith("Fist", StringComparison.Ordinal));
            Capture(camera, "unity-grip.png");
            foreach (var root in roots) Object.DestroyImmediate(root.gameObject);
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? ProjectPaths.Scene("Metro") : previous);
        }

        static void Capture(Camera camera, string filename)
        {
            var rt = new RenderTexture(1400, 1000, 24);
            camera.targetTexture = rt; camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = rt;
            var pixels = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(Output, filename), pixels.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            Object.DestroyImmediate(pixels); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
