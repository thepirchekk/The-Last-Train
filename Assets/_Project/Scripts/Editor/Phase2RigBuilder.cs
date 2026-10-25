using LastTrain.XR;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Добавляет в сидячий XR-риг контроллеры с руками машиниста, кончиками пальцев и XRInputService.
    /// Сцены используют префаб, поэтому руки появляются во всех сценах сразу.
    /// </summary>
    static class Phase2RigBuilder
    {
        public const string RigPrefabPath = ProjectPaths.Prefabs + "/XR Rig (Seated).prefab";

        // Поза без гарнитуры (в редакторе): руки лежат перед сидящим игроком.
        static readonly Vector3 LeftRestPosition = new(-0.2f, -0.42f, 0.3f);
        static readonly Vector3 RightRestPosition = new(0.2f, -0.42f, 0.3f);

        public static void UpgradeRig()
        {
            var root = PrefabUtility.LoadPrefabContents(RigPrefabPath);
            try
            {
                if (root.GetComponent<XRInputService>() == null)
                    root.AddComponent<XRInputService>();

                var offset = root.transform.Find("Camera Offset");
                if (offset.Find("Left Controller") == null)
                    CreateController(offset, HandSide.Left, LeftRestPosition);
                if (offset.Find("Right Controller") == null)
                    CreateController(offset, HandSide.Right, RightRestPosition);

                PrefabUtility.SaveAsPrefabAsset(root, RigPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void CreateController(Transform parent, HandSide side, Vector3 restPosition)
        {
            var hand = side == HandSide.Left ? "LeftHand" : "RightHand";
            var controller = GrayboxKit.Empty($"{side} Controller", parent, restPosition);
            controller.layer = LayerMask.NameToLayer("Hands");

            var poseDriver = controller.AddComponent<TrackedPoseDriver>();
            poseDriver.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, $"<XRController>{{{hand}}}/devicePosition", expectedControlType: "Vector3"));
            poseDriver.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, $"<XRController>{{{hand}}}/deviceRotation", expectedControlType: "Quaternion"));
            poseDriver.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, $"<XRController>{{{hand}}}/trackingState", expectedControlType: "Integer"));

            var grabPoint = GrayboxKit.Empty("Grab Point", controller.transform, new Vector3(0f, -0.015f, -0.01f));
            var visual = BuildGlove(controller.transform, side);

            var handController = controller.AddComponent<HandController>();
            var so = new SerializedObject(handController);
            so.FindProperty("side").enumValueIndex = (int)side;
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("grabPoint").objectReferenceValue = grabPoint.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Графбокс-перчатка: кулак на рукояти контроллера и вытянутый указательный палец для нажатия кнопок.
        /// +Z — вперёд от кулака (OpenXR grip pose), +Y — тыльная сторона ладони.
        /// </summary>
        static Transform BuildGlove(Transform controller, HandSide side)
        {
            var mirror = side == HandSide.Left ? -1f : 1f;
            var glove = GrayboxKit.Empty("Hand Visual", controller, Vector3.zero).transform;
            SetLayer(glove.gameObject);

            Part(PrimitiveType.Cube, "Palm", glove, new Vector3(0f, 0.005f, -0.025f), new Vector3(0.075f, 0.032f, 0.085f));
            Part(PrimitiveType.Cube, "Knuckles", glove, new Vector3(0.008f * mirror, -0.012f, 0.025f), new Vector3(0.055f, 0.03f, 0.03f));
            Part(PrimitiveType.Cube, "Thumb", glove, new Vector3(-0.042f * mirror, -0.004f, 0.0f), new Vector3(0.02f, 0.02f, 0.05f), Quaternion.Euler(0f, 30f * mirror, 0f));
            Part(PrimitiveType.Cube, "Index Finger", glove, new Vector3(-0.024f * mirror, -0.004f, 0.055f), new Vector3(0.018f, 0.018f, 0.07f));
            Part(PrimitiveType.Cube, "Cuff", glove, new Vector3(0f, 0.004f, -0.085f), new Vector3(0.07f, 0.045f, 0.04f));

            var tip = GrayboxKit.Empty("Poke Tip", glove, new Vector3(-0.024f * mirror, -0.004f, 0.094f));
            SetLayer(tip);
            Part(PrimitiveType.Sphere, "Tip", tip.transform, Vector3.zero, Vector3.one * 0.018f);
            tip.AddComponent<PokeTip>();
            return glove;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Quaternion? rotation = null)
        {
            var part = GrayboxKit.Primitive(type, name, parent, position, scale, GrayboxKit.GloveMaterial, rotation);
            part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetLayer(part);
        }

        static void SetLayer(GameObject go)
        {
            go.layer = LayerMask.NameToLayer("Hands");
        }
    }
}
