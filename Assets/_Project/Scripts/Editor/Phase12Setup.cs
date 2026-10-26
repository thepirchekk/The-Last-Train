using LastTrain.Cockpit;
using LastTrain.Core;
using LastTrain.Monsters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 12 RoadMap: главный прибор (скорость, ступень, прочность, лампа «ПУТИ») в кабине
    /// и экран коротких сообщений у камеры. Повторный запуск безопасен.
    /// </summary>
    public static class Phase12Setup
    {
        static readonly Color SpeedColor = new(1f, 0.85f, 0.4f);
        static readonly Color CaptionColor = new(0.85f, 0.85f, 0.8f);
        static readonly Color TrackLampColor = new(1f, 0.15f, 0.1f);
        static readonly Color MessageColor = new(1f, 0.95f, 0.85f, 0.95f);
        // Над пультом запуска, под нижним краем лобового стекла.
        static readonly Vector3 PanelPosition = new(0.02f, 1.0f, 0.87f);
        static readonly Quaternion PanelRotation = Quaternion.Euler(10f, 0f, 0f);

        [MenuItem("Last Train/Setup/Phase 12 — Cab Instruments")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            UpgradeCab();
            SetupMetro();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 12 готова: главный прибор в кабине, сообщения «ПЕРЕГОН N» и станций.");
        }

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var panel = root.transform.Find("Main Instruments");
                if (panel == null)
                    panel = BuildMainInstruments(root.transform);
                panel.SetLocalPositionAndRotation(PanelPosition, PanelRotation);
                // Отладочное табло Фазы 4 закрывало лампы «КРЫША»: уносим его в верхний левый угол стекла.
                var debugReadout = root.transform.Find("Debug Readout");
                if (debugReadout != null)
                    debugReadout.SetLocalPositionAndRotation(new Vector3(-0.45f, 1.3f, 0.85f), Quaternion.Euler(-5f, -12f, 0f));
                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Transform BuildMainInstruments(Transform cab)
        {
            // По центру под лобовым стеклом, между табло станции и лампами крыши.
            var panel = GrayboxKit.Empty("Main Instruments", cab, PanelPosition, PanelRotation).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Backplate", panel, new Vector3(0f, 0f, 0.008f), new Vector3(0.3f, 0.12f, 0.01f), GrayboxKit.PanelMaterial);

            var speed = GrayboxKit.Label("Speed", panel, new Vector3(-0.07f, 0.018f, 0f), Quaternion.identity, "0", 0.0065f, SpeedColor);
            GrayboxKit.Label("Speed Unit", panel, new Vector3(-0.07f, -0.016f, 0f), Quaternion.identity, "км/ч", 0.0018f, CaptionColor);
            var notch = GrayboxKit.Label("Notch", panel, new Vector3(-0.07f, -0.038f, 0f), Quaternion.identity, "ВЫБЕГ", 0.0024f, CaptionColor);

            var hullLabel = GrayboxKit.Label("Hull Label", panel, new Vector3(0.07f, 0.038f, 0f), Quaternion.identity, "ПРОЧНОСТЬ 100%", 0.0018f, CaptionColor);
            var gaugeRoot = GrayboxKit.Empty("Hull Gauge", panel, new Vector3(0.07f, 0.018f, -0.002f), Quaternion.Euler(-90f, 0f, 0f)).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Frame", gaugeRoot, new Vector3(0f, 0.001f, 0f), new Vector3(0.12f, 0.004f, 0.016f), GrayboxKit.HousingMaterial);
            var fill = GrayboxKit.Primitive(PrimitiveType.Cube, "Fill", gaugeRoot, new Vector3(0f, 0.003f, 0f), new Vector3(0.116f, 0.004f, 0.011f), GrayboxKit.LampMaterial);
            var gauge = gaugeRoot.gameObject.AddComponent<BarGauge>();
            var gaugeSo = new SerializedObject(gauge);
            gaugeSo.FindProperty("fill").objectReferenceValue = fill.transform;
            gaugeSo.FindProperty("fillRenderer").objectReferenceValue = fill.GetComponent<MeshRenderer>();
            gaugeSo.FindProperty("lowThreshold").floatValue = 0.3f;
            gaugeSo.ApplyModifiedPropertiesWithoutUndo();

            var trackLamp = IndicatorLampFactory.Create(panel, "Track Threat", new Vector3(0.025f, -0.025f, -0.002f), TrackLampColor, 0.022f);
            trackLamp.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var trackLabel = GrayboxKit.Label("Track Label", panel, new Vector3(0.04f, -0.025f, 0f), Quaternion.identity, "ПУТИ —", 0.0024f, CaptionColor);
            trackLabel.anchor = TextAnchor.MiddleLeft;
            trackLabel.alignment = TextAlignment.Left;

            var instruments = panel.gameObject.AddComponent<DriverInstruments>();
            var so = new SerializedObject(instruments);
            so.FindProperty("speedLabel").objectReferenceValue = speed;
            so.FindProperty("notchLabel").objectReferenceValue = notch;
            so.FindProperty("hullGauge").objectReferenceValue = gauge;
            so.FindProperty("hullLabel").objectReferenceValue = hullLabel;
            so.ApplyModifiedPropertiesWithoutUndo();

            var track = panel.gameObject.AddComponent<TrackThreatDisplay>();
            var trackSo = new SerializedObject(track);
            trackSo.FindProperty("lamp").objectReferenceValue = trackLamp;
            trackSo.FindProperty("label").objectReferenceValue = trackLabel;
            trackSo.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        static void SetupMetro()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("[Setup] В Metro нет камеры MainCamera");
                return;
            }
            if (camera.GetComponentInChildren<CabMessageDisplay>(true) == null)
            {
                var screen = GrayboxKit.Empty("Cab Message Display", camera.transform, new Vector3(0f, -0.08f, 0.8f), Quaternion.identity);
                var label = GrayboxKit.Label("Text", screen.transform, Vector3.zero, Quaternion.identity, "", 0.006f, MessageColor);
                var display = screen.AddComponent<CabMessageDisplay>();
                var so = new SerializedObject(display);
                so.FindProperty("label").objectReferenceValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (Object.FindAnyObjectByType<RunMessages>() == null)
            {
                var segments = Object.FindAnyObjectByType<SegmentManager>();
                var go = new GameObject("Run Messages");
                if (segments != null)
                    go.transform.SetParent(segments.transform.parent, false);
                go.AddComponent<RunMessages>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
