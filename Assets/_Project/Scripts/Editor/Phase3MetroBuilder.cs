using LastTrain.Cockpit;
using LastTrain.Core;
using LastTrain.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Сцена Metro для Фазы 3: поезд (кабина + XR-риг) стоит в графбокс-депо перед закрытыми воротами.
    /// Готовность к отправлению открывает ворота.
    /// </summary>
    static class Phase3MetroBuilder
    {
        const float CabFloorHeight = 1.0f;
        const float GateZ = 18f;

        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            if (GameObject.Find("Train") != null)
            {
                Debug.Log("[Setup] В Metro уже есть Train — пропускаю");
                return;
            }

            var train = new GameObject("Train");
            train.transform.position = new Vector3(0f, CabFloorHeight, 0f);

            var cab = (GameObject)PrefabUtility.InstantiatePrefab(Phase3CabBuilder.GetOrCreatePrefab(), train.transform);
            cab.transform.localPosition = Vector3.zero;

            var rig = GameObject.Find("XR Rig (Seated)");
            if (rig == null)
                rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Phase2RigBuilder.RigPrefabPath));
            rig.transform.SetParent(train.transform, false);
            rig.transform.localPosition = Vector3.zero;
            rig.transform.localRotation = Quaternion.identity;

            // Отладочное табло Фазы 1 переезжает за лобовое стекло, чтобы не перекрывать пульт.
            var navigator = GameObject.Find("[Debug Navigator]");
            if (navigator != null)
                navigator.transform.position = new Vector3(0f, CabFloorHeight + 1.9f, 3.5f);

            var gate = BuildDepot();
            var startup = cab.GetComponent<StartupSequenceController>();
            UnityEventTools.AddPersistentListener(startup.onTrainReadyForDeparture, gate.Open);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Setup] Metro: поезд в депо, ворота подключены к TrainReadyForDeparture");
        }

        static DepotGate BuildDepot()
        {
            var depot = GrayboxKit.Empty("Depot (graybox)", null, Vector3.zero).transform;
            var concrete = GrayboxKit.ConcreteMaterial;

            const float length = 30f;
            const float startZ = GateZ - length;
            const float height = 6.5f;
            var centerZ = (startZ + GateZ) * 0.5f;
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Left", depot, new Vector3(-4.5f, height * 0.5f, centerZ), new Vector3(0.3f, height, length), concrete));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Right", depot, new Vector3(4.5f, height * 0.5f, centerZ), new Vector3(0.3f, height, length), concrete));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Back", depot, new Vector3(0f, height * 0.5f, startZ), new Vector3(9.3f, height, 0.3f), concrete));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Roof", depot, new Vector3(0f, height, centerZ), new Vector3(9.3f, 0.3f, length), concrete));
            // Портал ворот: проём 4.8 × 5 м.
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Portal Left", depot, new Vector3(-3.45f, height * 0.5f, GateZ), new Vector3(1.8f, height, 0.4f), concrete));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Portal Right", depot, new Vector3(3.45f, height * 0.5f, GateZ), new Vector3(1.8f, height, 0.4f), concrete));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Portal Top", depot, new Vector3(0f, 5.75f, GateZ), new Vector3(5.1f, 1.5f, 0.4f), concrete));

            // Стеллажи и оборудование вдоль стен.
            for (var i = 0; i < 4; i++)
            {
                var z = startZ + 4f + i * 6f;
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, $"Shelf L{i}", depot, new Vector3(-3.8f, 1.2f, z), new Vector3(0.9f, 2.4f, 3f), GrayboxKit.MetalMaterial));
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, $"Equipment R{i}", depot, new Vector3(3.7f, 0.6f, z + 1.5f), new Vector3(1.1f, 1.2f, 1.6f), GrayboxKit.HousingMaterial));
            }

            // Тусклые лампы депо.
            foreach (var z in new[] { startZ + 6f, GateZ - 6f })
            {
                var lampGo = GrayboxKit.Empty("Depot Lamp", depot, new Vector3(0f, height - 0.6f, z));
                var light = lampGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 14f;
                light.intensity = 1.4f;
                light.color = new Color(1f, 0.82f, 0.55f);
                light.shadows = LightShadows.None;
            }

            var gateRoot = GrayboxKit.Empty("Depot Gate", depot, new Vector3(0f, 0f, GateZ));
            var left = GrayboxKit.Primitive(PrimitiveType.Cube, "Leaf Left", gateRoot.transform, new Vector3(-1.2f, 2.5f, -0.3f), new Vector3(2.4f, 5f, 0.15f), GrayboxKit.GateMaterial);
            var right = GrayboxKit.Primitive(PrimitiveType.Cube, "Leaf Right", gateRoot.transform, new Vector3(1.2f, 2.5f, -0.3f), new Vector3(2.4f, 5f, 0.15f), GrayboxKit.GateMaterial);

            var audio = gateRoot.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 3f;
            audio.maxDistance = 40f;

            var gate = gateRoot.AddComponent<DepotGate>();
            var so = new SerializedObject(gate);
            so.FindProperty("leftLeaf").objectReferenceValue = left.transform;
            so.FindProperty("rightLeaf").objectReferenceValue = right.transform;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("openClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.GateOpen);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Солнечный свет Фазы 1 внутри закрытого депо не нужен.
            var sun = GameObject.Find("Directional Light");
            if (sun != null)
                sun.GetComponent<Light>().intensity = 0.05f;

            return gate;
        }

        static void Static(GameObject go)
        {
            go.isStatic = true;
        }
    }
}
