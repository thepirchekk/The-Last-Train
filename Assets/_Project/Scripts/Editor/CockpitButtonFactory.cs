using LastTrain.Cockpit;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Создаёт графбокс-кнопку пульта. Используется тестовой панелью Фазы 2 и кабиной следующих фаз.
    /// </summary>
    static class CockpitButtonFactory
    {
        public struct Spec
        {
            public string id;
            public string label;
            public ButtonMode mode;
            public float radius;
            public Color color;
        }

        const float PressDepth = 0.01f;
        const float CapHeight = 0.014f;

        /// <summary>Локальная +Y родителя — наружу от панели, к игроку.</summary>
        public static CockpitButton Create(Transform parent, Spec spec, Vector3 localPosition)
        {
            var root = GrayboxKit.Empty($"Button_{spec.id}", parent, localPosition);
            root.layer = LayerMask.NameToLayer("Interactable");

            var diameter = spec.radius * 2f;
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Housing", root.transform,
                new Vector3(0f, -PressDepth - 0.004f, 0f), new Vector3(diameter * 1.35f, 0.004f, diameter * 1.35f), GrayboxKit.HousingMaterial);
            var cap = GrayboxKit.Primitive(PrimitiveType.Cylinder, "Cap", root.transform,
                new Vector3(0f, -CapHeight * 0.5f, 0f), new Vector3(diameter, CapHeight * 0.5f, diameter), GrayboxKit.CapMaterial);

            // Коллайдер только для отладочного нажатия мышью; пальцы работают без физики.
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, -CapHeight * 0.5f, 0f);
            trigger.size = new Vector3(diameter, CapHeight, diameter);

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 0.3f;
            audio.maxDistance = 5f;
            audio.rolloffMode = AudioRolloffMode.Linear;

            // Подпись растёт вниз от кнопки, поэтому многострочные подписи («CONTROL\nCIRCUITS») не наезжают на колпачок.
            var label = GrayboxKit.Label("Label", root.transform, new Vector3(0f, 0.001f, -(spec.radius + 0.006f)),
                Quaternion.Euler(90f, 0f, 0f), spec.label, 0.0022f, new Color(0.85f, 0.85f, 0.8f));
            label.anchor = TextAnchor.UpperCenter;

            var button = root.AddComponent<CockpitButton>();
            var so = new SerializedObject(button);
            so.FindProperty("buttonId").stringValue = spec.id;
            so.FindProperty("mode").enumValueIndex = (int)spec.mode;
            so.FindProperty("cap").objectReferenceValue = cap.transform;
            so.FindProperty("capRenderer").objectReferenceValue = cap.GetComponent<MeshRenderer>();
            so.FindProperty("radius").floatValue = spec.radius;
            so.FindProperty("pressDepth").floatValue = PressDepth;
            so.FindProperty("color").colorValue = spec.color;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("pressClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ButtonPress);
            so.FindProperty("releaseClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ButtonRelease);
            so.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }
    }
}
