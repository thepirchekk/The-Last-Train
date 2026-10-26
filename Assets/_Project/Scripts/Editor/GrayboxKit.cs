using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Графбокс-примитивы и общие материалы URP Lit для временной геометрии.
    /// </summary>
    static class GrayboxKit
    {
        public const string PanelMaterial = ProjectPaths.Materials + "/M_Graybox_Panel.mat";
        public const string HousingMaterial = ProjectPaths.Materials + "/M_Graybox_Housing.mat";
        public const string CapMaterial = ProjectPaths.Materials + "/M_Graybox_ButtonCap.mat";
        public const string GloveMaterial = ProjectPaths.Materials + "/M_Graybox_Glove.mat";
        public const string MetalMaterial = ProjectPaths.Materials + "/M_Graybox_Metal.mat";
        public const string LampMaterial = ProjectPaths.Materials + "/M_Graybox_Lamp.mat";
        public const string ConcreteMaterial = ProjectPaths.Materials + "/M_Graybox_Concrete.mat";
        public const string GateMaterial = ProjectPaths.Materials + "/M_Graybox_Gate.mat";
        public const string TunnelLampMaterial = ProjectPaths.Materials + "/M_Graybox_TunnelLamp.mat";
        public const string MarbleMaterial = ProjectPaths.Materials + "/M_Graybox_Marble.mat";
        public const string GraniteMaterial = ProjectPaths.Materials + "/M_Graybox_Granite.mat";
        public const string StationLampMaterial = ProjectPaths.Materials + "/M_Graybox_StationLamp.mat";
        public const string StopBoardMaterial = ProjectPaths.Materials + "/M_Graybox_StopBoard.mat";
        public const string CarBodyMaterial = ProjectPaths.Materials + "/M_Graybox_CarBody.mat";
        public const string CarDoorMaterial = ProjectPaths.Materials + "/M_Graybox_CarDoor.mat";

        public static void CreateMaterials()
        {
            GetOrCreateMaterial(MarbleMaterial, new Color(0.86f, 0.84f, 0.79f), 0f, 0.75f);
            GetOrCreateMaterial(GraniteMaterial, new Color(0.42f, 0.4f, 0.38f), 0f, 0.45f);
            GetOrCreateMaterial(StationLampMaterial, new Color(1f, 0.97f, 0.9f), 0f, 0.5f, emissive: true, emission: new Color(2.2f, 2.1f, 1.9f));
            GetOrCreateMaterial(StopBoardMaterial, new Color(0.8f, 0.08f, 0.06f), 0f, 0.4f, emissive: true, emission: new Color(0.6f, 0.04f, 0.02f));
            GetOrCreateMaterial(CarBodyMaterial, new Color(0.18f, 0.32f, 0.36f), 0.4f, 0.45f);
            GetOrCreateMaterial(CarDoorMaterial, new Color(0.62f, 0.64f, 0.66f), 0.6f, 0.5f);
            GetOrCreateMaterial(TunnelLampMaterial, new Color(0.3f, 0.2f, 0.1f), 0f, 0.5f, emissive: true, emission: new Color(1.2f, 0.55f, 0.2f));
            GetOrCreateMaterial(LampMaterial, Color.white, 0f, 0.8f, emissive: true);
            GetOrCreateMaterial(ConcreteMaterial, new Color(0.32f, 0.31f, 0.29f), 0f, 0.15f);
            GetOrCreateMaterial(GateMaterial, new Color(0.35f, 0.28f, 0.12f), 0.6f, 0.35f);
            GetOrCreateMaterial(PanelMaterial, new Color(0.22f, 0.24f, 0.26f), 0.3f, 0.4f);
            GetOrCreateMaterial(HousingMaterial, new Color(0.06f, 0.06f, 0.07f), 0.2f, 0.3f);
            GetOrCreateMaterial(CapMaterial, Color.white, 0f, 0.5f);
            GetOrCreateMaterial(GloveMaterial, new Color(0.12f, 0.11f, 0.10f), 0f, 0.25f);
            GetOrCreateMaterial(MetalMaterial, new Color(0.55f, 0.56f, 0.58f), 0.9f, 0.6f);
        }

        public static Material Material(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        public const string TextMaterial = ProjectPaths.Materials + "/M_Text3D.mat";

        /// <summary>
        /// Материал TextMesh, который учитывает глубину. Встроенный материал шрифта рисуется с ZTest Always,
        /// и надписи кабины просвечивали сквозь пульты, стены и экран результатов.
        /// </summary>
        public static Material GetOrCreateTextMaterial()
        {
            var shader = Shader.Find("LastTrain/Text3D");
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var material = AssetDatabase.LoadAssetAtPath<Material>(TextMaterial);
            if (material == null)
            {
                material = new Material(shader) { name = "M_Text3D" };
                AssetDatabase.CreateAsset(material, TextMaterial);
            }
            if (material.shader != shader)
                material.shader = shader;
            material.mainTexture = font.material.mainTexture;
            return material;
        }

        /// <summary>Переводит все TextMesh под корнем на материал с глубиной. Возвращает число изменённых.</summary>
        public static int FixTextDepth(GameObject root)
        {
            var material = GetOrCreateTextMaterial();
            var changed = 0;
            foreach (var text in root.GetComponentsInChildren<TextMesh>(true))
            {
                var renderer = text.GetComponent<MeshRenderer>();
                if (renderer == null || renderer.sharedMaterial == material)
                    continue;
                renderer.sharedMaterial = material;
                changed++;
            }
            return changed;
        }

        /// <summary>Материал фирменного цвета станции (полоса у края платформы, таблички).</summary>
        public static string AccentMaterial(int order, Color color)
        {
            var folder = ProjectPaths.Materials + "/Stations";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(ProjectPaths.Materials, "Stations");
            var path = $"{folder}/M_Accent_{order:00}.mat";
            GetOrCreateMaterial(path, color, 0f, 0.6f, emissive: true, emission: color * 0.35f);
            return path;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, string materialPath, Quaternion? localRotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation ?? Quaternion.identity;
            go.transform.localScale = localScale;
            if (materialPath != null)
                go.GetComponent<MeshRenderer>().sharedMaterial = Material(materialPath);
            return go;
        }

        public static GameObject Empty(string name, Transform parent, Vector3 localPosition, Quaternion? localRotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation ?? Quaternion.identity;
            return go;
        }

        public static TextMesh Label(string name, Transform parent, Vector3 localPosition, Quaternion localRotation, string text, float characterSize, Color color)
        {
            var go = Empty(name, parent, localPosition, localRotation);
            var label = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = GetOrCreateTextMaterial();
            label.fontSize = 64;
            label.characterSize = characterSize;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = color;
            label.text = text;
            return label;
        }

        internal static void GetOrCreateMaterial(string path, Color color, float metallic, float smoothness, bool emissive = false, Color? emission = null)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission ?? Color.black);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            material.enableInstancing = true;
            AssetDatabase.CreateAsset(material, path);
        }
    }
}
