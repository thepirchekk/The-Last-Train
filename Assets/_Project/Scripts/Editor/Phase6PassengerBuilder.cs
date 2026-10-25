using System.Collections.Generic;
using LastTrain.Cockpit;
using LastTrain.Core;
using LastTrain.Passengers;
using LastTrain.Train;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 6: графбокс-пассажир (капсула и голова, 4 цвета одежды), счётчик в кабине и PassengerSystem в Metro.
    /// </summary>
    static class Phase6PassengerBuilder
    {
        const string PrefabPath = ProjectPaths.Prefabs + "/Passenger (graybox).prefab";
        const string SkinMaterial = ProjectPaths.Materials + "/M_Passenger_Skin.mat";

        static readonly Color[] CoatColors =
        {
            new(0.25f, 0.27f, 0.32f), new(0.45f, 0.33f, 0.22f), new(0.2f, 0.32f, 0.28f), new(0.5f, 0.18f, 0.16f)
        };

        public static void Build()
        {
            var prefab = GetOrCreatePrefab();
            UpgradeCab();

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            if (Object.FindAnyObjectByType<PassengerSystem>() == null)
            {
                var train = GameObject.Find("Train");
                var carBody = train.GetComponentInChildren<TrainDoors>().transform.Find("Car Body");
                var go = new GameObject("Passenger System");
                var system = go.AddComponent<PassengerSystem>();
                var so = new SerializedObject(system);
                so.FindProperty("route").objectReferenceValue = Object.FindAnyObjectByType<RouteManager>();
                so.FindProperty("train").objectReferenceValue = train.GetComponent<TrainController>();
                so.FindProperty("doors").objectReferenceValue = train.GetComponentInChildren<TrainDoors>();
                so.FindProperty("carBody").objectReferenceValue = carBody;
                so.FindProperty("prefab").objectReferenceValue = prefab.GetComponent<Passenger>();
                var slots = SeatSlots(carBody);
                var array = so.FindProperty("seatSlots");
                array.arraySize = slots.Count;
                for (var i = 0; i < slots.Count; i++)
                    array.GetArrayElementAtIndex(i).vector3Value = slots[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[Setup] PassengerSystem: мест в вагоне {slots.Count}");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Места: по 5 на каждой скамье, остальные — стоя в проходе (локальные координаты кузова).</summary>
        static List<Vector3> SeatSlots(Transform carBody)
        {
            var slots = new List<Vector3>();
            foreach (Transform child in carBody)
            {
                if (child.name != "Bench")
                    continue;
                var bench = child.localPosition;
                for (var k = -2; k <= 2; k++)
                    slots.Add(new Vector3(bench.x, 0f, bench.z + k * 0.6f));
            }
            for (var z = -2f; z > -18.5f; z -= 0.9f)
            {
                slots.Add(new Vector3(-0.35f, 0f, z));
                slots.Add(new Vector3(0.35f, 0f, z));
            }
            return slots;
        }

        static GameObject GetOrCreatePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
                return existing;

            var variants = new Material[CoatColors.Length];
            for (var i = 0; i < CoatColors.Length; i++)
                variants[i] = GetOrCreateMaterial($"{ProjectPaths.Materials}/M_Passenger_{i}.mat", CoatColors[i]);
            var skin = GetOrCreateMaterial(SkinMaterial, new Color(0.78f, 0.62f, 0.52f));

            var root = new GameObject("Passenger (graybox)");
            root.layer = LayerMask.NameToLayer("Passenger");
            var body = GrayboxKit.Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.78f, 0f), new Vector3(0.45f, 0.78f, 0.36f), null);
            body.GetComponent<MeshRenderer>().sharedMaterial = variants[0];
            var head = GrayboxKit.Primitive(PrimitiveType.Sphere, "Head", root.transform, new Vector3(0f, 1.64f, 0.02f), Vector3.one * 0.22f, null);
            head.GetComponent<MeshRenderer>().sharedMaterial = skin;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.gameObject.layer = root.layer;
            }

            var passenger = root.AddComponent<Passenger>();
            var so = new SerializedObject(passenger);
            var renderers = so.FindProperty("renderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<MeshRenderer>();
            var variantArray = so.FindProperty("variants");
            variantArray.arraySize = variants.Length;
            for (var i = 0; i < variants.Length; i++)
                variantArray.GetArrayElementAtIndex(i).objectReferenceValue = variants[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                if (root.transform.Find("Passenger Display") != null)
                    return;
                var label = GrayboxKit.Label("Passenger Display", root.transform, new Vector3(0.36f, 0.875f, 0.82f), Quaternion.Euler(12f, 10f, 0f), "PASSENGERS 0", 0.0028f, new Color(0.75f, 1f, 0.7f));
                label.anchor = TextAnchor.MiddleLeft;
                label.alignment = TextAlignment.Left;
                var display = label.gameObject.AddComponent<PassengerCounterDisplay>();
                var so = new SerializedObject(display);
                so.FindProperty("label").objectReferenceValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Material GetOrCreateMaterial(string path, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
