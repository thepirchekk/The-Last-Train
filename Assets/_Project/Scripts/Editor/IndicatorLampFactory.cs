using LastTrain.Cockpit;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>Графбокс-лампа пульта: колпачок на корпусе. Локальная +Y родителя — наружу от панели.</summary>
    static class IndicatorLampFactory
    {
        public static IndicatorLamp Create(Transform parent, string name, Vector3 localPosition, Color color, float diameter = 0.018f)
        {
            var root = GrayboxKit.Empty($"Lamp_{name}", parent, localPosition);
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Bezel", root.transform, new Vector3(0f, 0.001f, 0f),
                new Vector3(diameter * 1.4f, 0.002f, diameter * 1.4f), GrayboxKit.HousingMaterial);
            var bulb = GrayboxKit.Primitive(PrimitiveType.Sphere, "Bulb", root.transform, new Vector3(0f, 0.002f, 0f),
                new Vector3(diameter, diameter * 0.6f, diameter), GrayboxKit.LampMaterial);
            bulb.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lamp = root.AddComponent<IndicatorLamp>();
            var so = new SerializedObject(lamp);
            so.FindProperty("lampRenderer").objectReferenceValue = bulb.GetComponent<MeshRenderer>();
            so.FindProperty("color").colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
            return lamp;
        }
    }
}
