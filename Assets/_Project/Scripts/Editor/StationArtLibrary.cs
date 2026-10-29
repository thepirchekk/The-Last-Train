using System;
using System.IO;
using System.Linq;
using LastTrain.Core;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Ставит на станции модели из ArtSource/Blender/metro_stations.py. Для каждой папки Art/Stations/*/station.json:
    /// URP-материалы с текстурами, секции по длине зала, торцы с порталом тоннеля, вывески по образцу станции.
    /// Черновая геометрия прячется, логика станции не трогается. Повторный запуск безопасен.
    /// </summary>
    public static class StationArtLibrary
    {
        const string StationsFolder = ProjectPaths.Root + "/Art/Stations";
        const string ArtRootName = "Art (Blender)";
        const float TunnelHalfWidth = 2.4f;
        const float HallBottom = -1.3f;

        static readonly string[] GrayboxParts =
        {
            "Platform", "Edge Stripe", "Track Bed", "Wall Track Side", "Wall Platform Side", "Ceiling",
            "Hall End Side", "Hall End Top", "Column", "Pylon", "Ceiling Lamp", "Decor (Phase 15)",
            "Name Platform Wall", "Name Platform Wall Plate", "Name Track Wall Plate"
        };

        [Serializable]
        sealed class SignSpec
        {
            public float textX;
            public float y;
            public float characterSize;
            public float[] color;
            public bool upper;
            public bool lineBreak;
            public bool noBar;
        }

        [Serializable]
        sealed class MaterialSpec
        {
            public string name;
            public float[] color;
            public float metallic;
            public float smoothness;
            public string texture;
            public float[] emission;
        }

        [Serializable]
        sealed class StationSpec
        {
            public string key;
            public int order;
            public string fbx;
            public float sectionLength;
            public float farWall;
            public float hallTop;
            public float tunnelHeight;
            public SignSpec sign;
            public MaterialSpec[] materials;
        }

        [MenuItem("Last Train/Art/Apply All Station Models")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var specs = Directory.GetDirectories(StationsFolder)
                .Select(dir => Path.Combine(dir, "station.json"))
                .Where(File.Exists)
                .Select(path => (folder: Path.GetDirectoryName(path)!.Replace('\\', '/'), spec: JsonUtility.FromJson<StationSpec>(File.ReadAllText(path))))
                .ToList();
            foreach (var (folder, spec) in specs)
                PrepareModel(folder, spec);

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var stations = UnityEngine.Object.FindObjectsByType<StationController>(FindObjectsSortMode.None);
            var applied = 0;
            foreach (var (folder, spec) in specs)
            {
                var station = stations.FirstOrDefault(s => s.Config != null && s.Config.order == spec.order);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{spec.fbx}");
                if (station == null || model == null)
                {
                    Debug.LogWarning($"[Art] {spec.key}: нет станции №{spec.order} или модели");
                    continue;
                }
                Apply(station, model, spec, folder);
                applied++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Art] Модели из Blender поставлены на {applied} станций");
        }

        /// <summary>URP-материалы с текстурами и подмена материалов FBX по именам.</summary>
        static void PrepareModel(string folder, StationSpec spec)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath($"{folder}/{spec.fbx}");
            if (importer == null)
                return;
            foreach (var m in spec.materials)
            {
                var path = $"{folder}/{m.name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetColor("_BaseColor", new Color(m.color[0], m.color[1], m.color[2]));
                material.SetFloat("_Metallic", m.metallic);
                material.SetFloat("_Smoothness", m.smoothness);
                if (!string.IsNullOrEmpty(m.texture))
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{m.texture}");
                    material.SetTexture("_BaseMap", texture);
                }
                if (m.emission != null && m.emission.Length == 3)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", new Color(m.emission[0], m.emission[1], m.emission[2]));
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                EditorUtility.SetDirty(material);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), material);
            }
            importer.SaveAndReimport();
        }

        static void Apply(StationController station, GameObject model, StationSpec spec, string folder)
        {
            var t = station.transform;
            var config = station.Config;
            foreach (Transform child in t)
            {
                if (GrayboxParts.Contains(child.name))
                    child.gameObject.SetActive(false);
            }
            var old = t.Find(ArtRootName);
            if (old != null)
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(ArtRootName).transform;
            root.SetParent(t, false);

            var hallStart = -config.platformLength - 6f;
            var hallEnd = config.overrunAllowance + 6f;
            var count = Mathf.CeilToInt((hallEnd - hallStart) / spec.sectionLength);
            for (var i = 0; i < count; i++)
            {
                var section = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                section.name = $"Section {i:00}";
                section.transform.localPosition = new Vector3(0f, 0f, hallStart + i * spec.sectionLength);
                section.transform.localRotation = Quaternion.identity;
                Only(section, "Section");
                foreach (var renderer in section.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(section, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
            var hallLength = count * spec.sectionLength;
            if (model.transform.Find("EndWall") != null)
            {
                // Торцы в отделке станции из Blender (с порталом тоннеля и панно).
                foreach (var z in new[] { hallStart, hallStart + hallLength })
                {
                    var end = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                    end.name = "End Wall";
                    Only(end, "EndWall");
                    end.transform.localPosition = new Vector3(0f, 0f, z);
                    GameObjectUtility.SetStaticEditorFlags(end, StaticEditorFlags.BatchingStatic);
                }
            }
            else
            {
                BuildEndWall(root, hallStart, spec);
                BuildEndWall(root, hallStart + hallLength, spec);
            }

            var sign = spec.sign;
            var color = new Color(sign.color[0], sign.color[1], sign.color[2]);
            foreach (Transform child in t)
            {
                if (child.name != "Name Track Wall")
                    continue;
                var text = child.GetComponent<TextMesh>();
                if (text != null)
                {
                    text.color = color;
                    text.characterSize = sign.characterSize;
                    text.text = StationController.SignText(station.DisplayName, sign.upper, sign.lineBreak);
                }
                child.localPosition = new Vector3(sign.textX, sign.y, child.localPosition.z);
                if (sign.noBar)
                    continue;
                var bar = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                bar.name = "Name Bar";
                Only(bar, "NameBar");
                bar.transform.localPosition = new Vector3(0f, 0f, child.localPosition.z - spec.sectionLength * 0.5f);
            }

            var so = new SerializedObject(station);
            so.FindProperty("upperCaseSigns").boolValue = sign.upper;
            so.FindProperty("signLineBreak").boolValue = sign.lineBreak;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Art] {station.DisplayName}: {count} секций по {spec.sectionLength} м");
        }

        static void Only(GameObject instance, string childName)
        {
            foreach (Transform part in instance.transform)
                part.gameObject.SetActive(part.name == childName);
        }

        static void BuildEndWall(Transform root, float z, StationSpec spec)
        {
            var material = GrayboxKit.ConcreteMaterial;
            var top = spec.hallTop;
            Wall(root, "End Wall Side", new Vector3((spec.farWall - TunnelHalfWidth) * 0.5f, (top + HallBottom) * 0.5f, z), new Vector3(Mathf.Abs(spec.farWall + TunnelHalfWidth), top - HallBottom, 0.4f), material);
            Wall(root, "End Wall Top", new Vector3(0f, (spec.tunnelHeight + top) * 0.5f, z), new Vector3(TunnelHalfWidth * 2f + 0.6f, top - spec.tunnelHeight, 0.4f), material);
        }

        static void Wall(Transform root, string name, Vector3 position, Vector3 size, string materialPath)
        {
            GrayboxKit.Primitive(PrimitiveType.Cube, name, root, position, size, materialPath).isStatic = true;
        }
    }
}
