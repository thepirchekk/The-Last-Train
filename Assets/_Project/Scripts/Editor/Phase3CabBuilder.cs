using LastTrain.Cockpit;
using LastTrain.Train;
using LastTrain.XR;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Графбокс-кабина машиниста: корпус, пульт запуска с лампами, рукоятка слева, блокировка тяги
    /// и StartupSequenceController. Начало координат — пол кабины под сиденьем, игрок смотрит в +Z.
    /// </summary>
    static class Phase3CabBuilder
    {
        public const string CabPrefabPath = ProjectPaths.Prefabs + "/Train Cab (graybox).prefab";

        static readonly Color StepLampColor = new(0.3f, 1f, 0.35f);
        static readonly Color ReadyLampColor = new(0.2f, 0.6f, 1f);
        static readonly Color TractionLampColor = new(1f, 0.75f, 0.2f);

        public static GameObject GetOrCreatePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CabPrefabPath);
            if (existing != null)
                return existing;

            var root = new GameObject("Train Cab (graybox)");
            BuildShell(root.transform);

            var interlock = root.AddComponent<TractionInterlock>();
            var lever = BuildLever(root.transform, interlock);
            BuildStartupConsole(root.transform, interlock, lever);

            var cabLight = GrayboxKit.Empty("Cab Light", root.transform, new Vector3(0f, 2.0f, 0.1f));
            var light = cabLight.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 2.5f;
            light.intensity = 0.6f;
            light.color = new Color(1f, 0.85f, 0.65f);
            light.shadows = LightShadows.None;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CabPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void BuildShell(Transform root)
        {
            var shell = GrayboxKit.Empty("Shell", root, Vector3.zero).transform;
            var m = GrayboxKit.PanelMaterial;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Floor", shell, new Vector3(0f, -0.025f, 0.1f), new Vector3(1.6f, 0.05f, 1.8f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Underframe", shell, new Vector3(0f, -0.5f, 0.1f), new Vector3(1.5f, 0.9f, 1.8f), GrayboxKit.HousingMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Left", shell, new Vector3(-0.8f, 1.05f, 0.1f), new Vector3(0.05f, 2.1f, 1.8f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Right", shell, new Vector3(0.8f, 1.05f, 0.1f), new Vector3(0.05f, 2.1f, 1.8f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Back", shell, new Vector3(0f, 1.05f, -0.8f), new Vector3(1.6f, 2.1f, 0.05f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Roof", shell, new Vector3(0f, 2.1f, 0.1f), new Vector3(1.6f, 0.05f, 1.8f), m);
            // Лобовая часть: приборная тумба, стойки и верхняя балка вокруг проёма лобового стекла.
            GrayboxKit.Primitive(PrimitiveType.Cube, "Dash", shell, new Vector3(0f, 0.425f, 0.82f), new Vector3(1.6f, 0.85f, 0.35f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Pillar Left", shell, new Vector3(-0.74f, 1.475f, 0.98f), new Vector3(0.12f, 1.25f, 0.05f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Pillar Right", shell, new Vector3(0.74f, 1.475f, 0.98f), new Vector3(0.12f, 1.25f, 0.05f), m);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Windshield Header", shell, new Vector3(0f, 1.975f, 0.98f), new Vector3(1.6f, 0.25f, 0.05f), m);

            var seat = GrayboxKit.Empty("Seat", shell, Vector3.zero).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Cushion", seat, new Vector3(0f, 0.45f, -0.05f), new Vector3(0.5f, 0.1f, 0.5f), GrayboxKit.HousingMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Backrest", seat, new Vector3(0f, 0.8f, -0.3f), new Vector3(0.5f, 0.6f, 0.08f), GrayboxKit.HousingMaterial);
        }

        static GrabHandle BuildLever(Transform root, TractionInterlock interlock)
        {
            var pedestal = GrayboxKit.Empty("Throttle Pedestal", root, new Vector3(-0.26f, 0f, 0.36f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Body", pedestal, new Vector3(0f, 0.37f, 0f), new Vector3(0.14f, 0.74f, 0.22f), GrayboxKit.PanelMaterial);

            var lever = GrayboxKit.Empty("Throttle Lever", pedestal, new Vector3(0f, 0.76f, 0f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Base", lever, Vector3.zero, new Vector3(0.09f, 0.04f, 0.14f), GrayboxKit.HousingMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Shaft", lever, new Vector3(0f, 0.06f, 0f), new Vector3(0.016f, 0.05f, 0.016f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Sphere, "Knob", lever, new Vector3(0f, 0.12f, 0f), Vector3.one * 0.045f, GrayboxKit.HousingMaterial);
            var attach = GrayboxKit.Empty("Attach Point", lever, new Vector3(0f, 0.13f, 0f));

            var tractionLamp = IndicatorLampFactory.Create(pedestal, "Traction", new Vector3(0.045f, 0.74f, -0.085f), TractionLampColor);
            GrayboxKit.Label("Traction Label", pedestal, new Vector3(-0.015f, 0.741f, -0.085f), Quaternion.Euler(90f, 0f, 0f), "TRACTION", 0.0018f, new Color(0.85f, 0.85f, 0.8f));
            var interlockLamp = pedestal.gameObject.AddComponent<InterlockLamp>();
            var lampSo = new SerializedObject(interlockLamp);
            lampSo.FindProperty("interlock").objectReferenceValue = interlock;
            lampSo.FindProperty("lamp").objectReferenceValue = tractionLamp;
            lampSo.ApplyModifiedPropertiesWithoutUndo();

            var audio = lever.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 0.3f;

            var handle = lever.gameObject.AddComponent<GrabHandle>();
            var so = new SerializedObject(handle);
            so.FindProperty("attachPoint").objectReferenceValue = attach.transform;
            so.FindProperty("interactable").boolValue = false;
            so.FindProperty("allowRightHand").boolValue = false;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("grabClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.LeverGrab);
            so.ApplyModifiedPropertiesWithoutUndo();
            return handle;
        }

        static void BuildStartupConsole(Transform root, TractionInterlock interlock, GrabHandle lever)
        {
            // Пульт над передней кромкой тумбы, наклонён к машинисту, в зоне досягаемости сидя.
            var console = GrayboxKit.Empty("Startup Console", root, new Vector3(0.06f, 0.9f, 0.47f), Quaternion.Euler(-35f, 0f, 0f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Slab", console, new Vector3(0f, -0.022f, 0.03f), new Vector3(0.44f, 0.02f, 0.26f), GrayboxKit.PanelMaterial);

            var mainPower = CockpitButtonFactory.Create(console, new CockpitButtonFactory.Spec { id = "main_power", label = "MAIN POWER", radius = 0.022f, color = new Color(0.9f, 0.2f, 0.15f) }, new Vector3(-0.13f, 0f, 0f));
            var circuits = CockpitButtonFactory.Create(console, new CockpitButtonFactory.Spec { id = "control_circuits", label = "CONTROL\nCIRCUITS", radius = 0.022f, color = new Color(0.95f, 0.8f, 0.2f) }, new Vector3(0f, 0f, 0f));
            var ready = CockpitButtonFactory.Create(console, new CockpitButtonFactory.Spec { id = "brake_release_ready", label = "BRAKE REL\nREADY", radius = 0.022f, color = new Color(0.25f, 0.75f, 0.35f) }, new Vector3(0.13f, 0f, 0f));

            var lamps = new[]
            {
                IndicatorLampFactory.Create(console, "MainPower", new Vector3(-0.13f, 0f, 0.07f), StepLampColor),
                IndicatorLampFactory.Create(console, "ControlCircuits", new Vector3(0f, 0f, 0.07f), StepLampColor),
                IndicatorLampFactory.Create(console, "BrakeRelease", new Vector3(0.13f, 0f, 0.07f), StepLampColor),
            };
            var readyLamp = IndicatorLampFactory.Create(console, "Ready", new Vector3(0.185f, 0f, 0.125f), ReadyLampColor, 0.026f);
            GrayboxKit.Label("Ready Label", console, new Vector3(0.185f, 0.001f, 0.095f), Quaternion.Euler(90f, 0f, 0f), "READY", 0.002f, new Color(0.85f, 0.85f, 0.8f));
            var hint = GrayboxKit.Label("Hint Display", console, new Vector3(-0.02f, 0.001f, 0.125f), Quaternion.Euler(90f, 0f, 0f), "STARTUP", 0.0024f, new Color(0.55f, 1f, 0.6f));

            var audio = console.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 0.4f;

            var controller = root.gameObject.AddComponent<StartupSequenceController>();
            var so = new SerializedObject(controller);
            var steps = so.FindProperty("steps");
            var titles = new[] { "MAIN POWER", "CONTROL CIRCUITS", "BRAKE RELEASE / READY" };
            var buttons = new[] { mainPower, circuits, ready };
            steps.arraySize = 3;
            for (var i = 0; i < 3; i++)
            {
                var step = steps.GetArrayElementAtIndex(i);
                step.FindPropertyRelative("title").stringValue = titles[i];
                step.FindPropertyRelative("button").objectReferenceValue = buttons[i];
                step.FindPropertyRelative("lamp").objectReferenceValue = lamps[i];
            }
            so.FindProperty("readyLamp").objectReferenceValue = readyLamp;
            so.FindProperty("tractionInterlock").objectReferenceValue = interlock;
            so.FindProperty("throttleHandle").objectReferenceValue = lever;
            so.FindProperty("hintLabel").objectReferenceValue = hint;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("stepClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.StartupStep);
            so.FindProperty("readyClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.StartupReady);
            so.FindProperty("errorClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ErrorBuzz);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
