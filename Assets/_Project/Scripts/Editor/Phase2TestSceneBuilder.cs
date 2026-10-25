using System.Linq;
using LastTrain.Cockpit;
using LastTrain.DebugTools;
using LastTrain.XR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Тестовая сцена Фазы 2: сиденье, панель кнопок справа, заготовка рукоятки слева и табло со счётчиками.
    /// </summary>
    static class Phase2TestSceneBuilder
    {
        public const string ScenePath = ProjectPaths.Scenes + "/Tests/Phase2_CockpitTest.unity";

        static readonly Color Green = new(0.2f, 0.75f, 0.3f);
        static readonly Color Yellow = new(0.95f, 0.8f, 0.2f);
        static readonly Color Blue = new(0.25f, 0.5f, 0.95f);
        static readonly Color Red = new(0.9f, 0.15f, 0.1f);
        static readonly Color Orange = new(0.95f, 0.5f, 0.1f);

        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                return;
            if (!AssetDatabase.IsValidFolder(ProjectPaths.Scenes + "/Tests"))
                AssetDatabase.CreateFolder(ProjectPaths.Scenes, "Tests");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Phase2RigBuilder.RigPrefabPath));

            var light = new GameObject("Directional Light", typeof(Light));
            light.transform.rotation = Quaternion.Euler(55f, -20f, 0f);
            light.GetComponent<Light>().type = LightType.Directional;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.isStatic = true;

            var seat = GrayboxKit.Empty("Seat (graybox)", null, Vector3.zero).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Cushion", seat, new Vector3(0f, 0.45f, -0.05f), new Vector3(0.5f, 0.1f, 0.5f), GrayboxKit.PanelMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Backrest", seat, new Vector3(0f, 0.8f, -0.3f), new Vector3(0.5f, 0.6f, 0.08f), GrayboxKit.PanelMaterial);

            var buttons = BuildPanel();
            var lever = BuildLeverStub();

            var reportLabel = GrayboxKit.Label("[Cockpit Test Report]", null, new Vector3(0f, 1.35f, 1.1f), Quaternion.identity, "PHASE 2", 0.01f, new Color(0.9f, 0.95f, 1f));
            var report = reportLabel.gameObject.AddComponent<CockpitTestReport>();
            var reportSo = new SerializedObject(report);
            reportSo.FindProperty("label").objectReferenceValue = reportLabel;
            SetArray(reportSo.FindProperty("buttons"), buttons.Cast<Object>().ToArray());
            SetArray(reportSo.FindProperty("handles"), new Object[] { lever });
            reportSo.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("[Debug Mouse Poker]", typeof(DebugMousePoker));

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettingsDisabled();
            Debug.Log($"[Setup] Тестовая сцена создана: {ScenePath}");
        }

        static CockpitButton[] BuildPanel()
        {
            // Справа от сиденья на высоте стола, наклонена к игроку: +Y панели смотрит вверх и на машиниста.
            var panel = GrayboxKit.Empty("Test Panel", null, new Vector3(0.18f, 0.84f, 0.36f), Quaternion.Euler(-35f, -15f, 0f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Slab", panel, new Vector3(0f, -0.022f, 0f), new Vector3(0.36f, 0.02f, 0.2f), GrayboxKit.PanelMaterial);

            return new[]
            {
                CockpitButtonFactory.Create(panel, new CockpitButtonFactory.Spec { id = "main_power", label = "MAIN POWER", radius = 0.022f, color = Green }, new Vector3(-0.11f, 0f, 0.05f)),
                CockpitButtonFactory.Create(panel, new CockpitButtonFactory.Spec { id = "control", label = "CONTROL", radius = 0.022f, color = Yellow }, new Vector3(0f, 0f, 0.05f)),
                CockpitButtonFactory.Create(panel, new CockpitButtonFactory.Spec { id = "ready", label = "READY", radius = 0.022f, color = Blue }, new Vector3(0.11f, 0f, 0.05f)),
                CockpitButtonFactory.Create(panel, new CockpitButtonFactory.Spec { id = "shock", label = "SHOCK", radius = 0.034f, color = Red }, new Vector3(-0.07f, 0f, -0.045f)),
                CockpitButtonFactory.Create(panel, new CockpitButtonFactory.Spec { id = "horn", label = "HORN (HOLD)", mode = ButtonMode.Hold, radius = 0.028f, color = Orange }, new Vector3(0.08f, 0f, -0.045f)),
            };
        }

        static GrabHandle BuildLeverStub()
        {
            var lever = GrayboxKit.Empty("Throttle Lever (stub)", null, new Vector3(-0.22f, 0.76f, 0.34f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Base", lever, new Vector3(0f, 0f, 0f), new Vector3(0.09f, 0.04f, 0.14f), GrayboxKit.HousingMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Shaft", lever, new Vector3(0f, 0.06f, 0f), new Vector3(0.016f, 0.05f, 0.016f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Sphere, "Knob", lever, new Vector3(0f, 0.12f, 0f), Vector3.one * 0.045f, GrayboxKit.HousingMaterial);
            var attach = GrayboxKit.Empty("Attach Point", lever, new Vector3(0f, 0.13f, 0f));

            var audio = lever.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 0.3f;

            var handle = lever.gameObject.AddComponent<GrabHandle>();
            var so = new SerializedObject(handle);
            so.FindProperty("attachPoint").objectReferenceValue = attach.transform;
            // GDD 7.2: рукоятку держит левая рука.
            so.FindProperty("allowRightHand").boolValue = false;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("grabClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.LeverGrab);
            so.ApplyModifiedPropertiesWithoutUndo();
            return handle;
        }

        static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        static void AddToBuildSettingsDisabled()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
                return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, false));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
