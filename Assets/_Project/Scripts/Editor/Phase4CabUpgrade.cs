using LastTrain.Cockpit;
using LastTrain.Config;
using LastTrain.DebugTools;
using LastTrain.Train;
using LastTrain.XR;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Дорабатывает префаб кабины для Фазы 4: поворотная часть рукоятки, шкала ступеней, лампа бдительности,
    /// ThrottleLeverController, фара и отладочное табло. Повторный запуск ничего не дублирует.
    /// </summary>
    static class Phase4CabUpgrade
    {
        static readonly Color DeadmanLampColor = new(1f, 0.2f, 0.1f);

        public static void Upgrade()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var pedestal = root.transform.Find("Throttle Pedestal");
                if (pedestal.GetComponent<ThrottleLeverController>() == null)
                    BuildLever(root.transform, pedestal);
                if (root.transform.Find("Headlight") == null)
                    BuildHeadlight(root.transform);
                if (root.transform.Find("Debug Readout") == null)
                    BuildReadout(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void BuildLever(Transform cab, Transform pedestal)
        {
            var lever = pedestal.Find("Throttle Lever");
            var pivot = GrayboxKit.Empty("Lever Pivot", lever, new Vector3(0f, 0.02f, 0f)).transform;
            foreach (var part in new[] { "Shaft", "Knob", "Attach Point" })
                lever.Find(part).SetParent(pivot, true);

            // Шкала положений слева от рукоятки, напротив шара на каждой ступени.
            const float knobHeight = 0.1f;
            const float anglePerNotch = 11f;
            for (var notch = ThrottleNotch.Emergency; notch <= ThrottleNotch.MaxTraction; notch++)
            {
                var z = knobHeight * Mathf.Sin(notch * anglePerNotch * Mathf.Deg2Rad);
                var text = notch == ThrottleNotch.Emergency ? "E" : ThrottleNotch.Label(notch).Replace("T", "");
                var color = notch > 0 ? new Color(0.5f, 1f, 0.55f) : notch < 0 ? new Color(1f, 0.55f, 0.45f) : Color.white;
                GrayboxKit.Label($"Notch {text}", pedestal, new Vector3(-0.058f, 0.741f, z), Quaternion.Euler(90f, 0f, 0f), text, 0.0016f, color);
            }

            var deadmanLamp = IndicatorLampFactory.Create(pedestal, "Deadman", new Vector3(0.045f, 0.74f, 0.085f), DeadmanLampColor);
            GrayboxKit.Label("Deadman Label", pedestal, new Vector3(-0.012f, 0.741f, 0.085f), Quaternion.Euler(90f, 0f, 0f), "DEADMAN", 0.0016f, new Color(0.85f, 0.85f, 0.8f));

            var controller = pedestal.gameObject.AddComponent<ThrottleLeverController>();
            var so = new SerializedObject(controller);
            so.FindProperty("handle").objectReferenceValue = lever.GetComponent<GrabHandle>();
            so.FindProperty("pivot").objectReferenceValue = pivot;
            so.FindProperty("axisReference").objectReferenceValue = pedestal;
            so.FindProperty("config").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TrainConfig>($"{ProjectPaths.Configs}/TrainConfig.asset");
            so.FindProperty("anglePerNotch").floatValue = anglePerNotch;
            so.FindProperty("audioSource").objectReferenceValue = lever.GetComponent<AudioSource>();
            so.FindProperty("notchClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.LeverNotch);
            so.FindProperty("emergencyClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.EmergencyBrake);
            so.FindProperty("deadmanLamp").objectReferenceValue = deadmanLamp;
            so.ApplyModifiedPropertiesWithoutUndo();

            var keyboard = cab.GetComponent<DebugKeyboardInput>();
                if (keyboard == null)
                    keyboard = cab.gameObject.AddComponent<DebugKeyboardInput>();
            var keyboardSo = new SerializedObject(keyboard);
                keyboardSo.FindProperty("throttleEnabled").boolValue = true;
            keyboardSo.FindProperty("lever").objectReferenceValue = controller;
            keyboardSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildHeadlight(Transform cab)
        {
            // Главный динамический свет тоннеля (GDD, раздел 18). Яркость и конус доводятся в Фазе 16.
            var go = GrayboxKit.Empty("Headlight", cab, new Vector3(0f, 0.35f, 1.06f), Quaternion.Euler(2f, 0f, 0f));
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 80f;
            light.spotAngle = 60f;
            light.innerSpotAngle = 30f;
            light.intensity = 150f;
            light.color = new Color(1f, 0.94f, 0.82f);
            light.shadows = LightShadows.None;
        }

        static void BuildReadout(Transform cab)
        {
            var label = GrayboxKit.Label("Debug Readout", cab, new Vector3(-0.4f, 0.95f, 0.8f), Quaternion.Euler(12f, -10f, 0f), "SPEED", 0.0028f, new Color(1f, 0.85f, 0.4f));
            label.anchor = TextAnchor.MiddleLeft;
            label.alignment = TextAlignment.Left;
            var readout = label.gameObject.AddComponent<DebugTrainReadout>();
            var so = new SerializedObject(readout);
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
