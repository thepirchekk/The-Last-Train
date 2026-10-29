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

        const string TunnelFolder = ProjectPaths.Root + "/Art/Tunnel";
        const string SegmentPrefabPath = ProjectPaths.Prefabs + "/Tunnel Segment (graybox).prefab";
        static readonly string[] TunnelGraybox = { "Floor", "Wall L", "Wall R", "Ceiling", "Cables" };

        [Serializable]
        sealed class GuestSpec
        {
            public string key;
            public string name;
            public int order;
            public float height;
            public string fbx;
            public MaterialSpec[] materials;
        }

        /// <summary>
        /// Пасхалки из ArtSource/Blender/guests.py: префаб гостя (модель) и привязка к станции
        /// в PassengerSystem сцены Metro — на этой станции первый ожидающий пассажир выглядит как гость. Без подписей: узнают сами.
        /// </summary>
        [MenuItem("Last Train/Art/Apply Guest Passengers")]
        public static void ApplyGuests()
        {
            var entries = BuildFigurePrefabs(ProjectPaths.Root + "/Art/Guests", "Guests", "Guest_");

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var passengers = UnityEngine.Object.FindAnyObjectByType<LastTrain.Passengers.PassengerSystem>();
            var so = new SerializedObject(passengers);
            var array = so.FindProperty("guests");
            array.arraySize = entries.Count;
            for (var i = 0; i < entries.Count; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("stationOrder").intValue = entries[i].order;
                element.FindPropertyRelative("displayName").stringValue = entries[i].name;
                element.FindPropertyRelative("visual").objectReferenceValue = entries[i].prefab;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Art] Пасхалки: {entries.Count} гостей привязаны к станциям");
        }

        /// <summary>Обычные пассажиры из guests.py (режим crowd) вместо капсул: каждый ожидающий получает случайный облик.</summary>
        [MenuItem("Last Train/Art/Apply Crowd Passengers")]
        public static void ApplyCrowd()
        {
            var entries = BuildFigurePrefabs(ProjectPaths.Root + "/Art/Crowd", "Crowd", "Crowd_");
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var passengers = UnityEngine.Object.FindAnyObjectByType<LastTrain.Passengers.PassengerSystem>();
            var so = new SerializedObject(passengers);
            var array = so.FindProperty("crowd");
            array.arraySize = entries.Count;
            for (var i = 0; i < entries.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = entries[i].prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Art] Толпа: {entries.Count} обликов пассажиров");
        }

        /// <summary>Префабы фигур (модель FBX с поворотом осей) для каждой папки с guest.json.</summary>
        static System.Collections.Generic.List<(int order, string name, GameObject prefab)> BuildFigurePrefabs(string sourceFolder, string prefabSubfolder, string prefix)
        {
            var prefabFolder = ProjectPaths.Prefabs + "/" + prefabSubfolder;
            if (!AssetDatabase.IsValidFolder(prefabFolder))
                AssetDatabase.CreateFolder(ProjectPaths.Prefabs, prefabSubfolder);
            var entries = new System.Collections.Generic.List<(int order, string name, GameObject prefab)>();
            foreach (var dir in Directory.GetDirectories(sourceFolder))
            {
                var jsonPath = Path.Combine(dir, "guest.json");
                if (!File.Exists(jsonPath))
                    continue;
                var folder = dir.Replace('\\', '/');
                var guest = JsonUtility.FromJson<GuestSpec>(File.ReadAllText(jsonPath));
                PrepareModel(folder, new StationSpec { fbx = guest.fbx, materials = guest.materials });
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + guest.fbx);

                var root = new GameObject(prefix + guest.key);
                var art = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                art.transform.localPosition = Vector3.zero;
                art.transform.localRotation = model.transform.localRotation;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{prefabFolder}/{prefix}{guest.key}.prefab");
                UnityEngine.Object.DestroyImmediate(root);
                entries.Add((guest.order, guest.name, prefab));
            }
            return entries;
        }

        /// <summary>
        /// Модели монстров из ArtSource/Blender/monsters.py внутрь Body префабов: капсулы-заглушки выключаются,
        /// анимацию по-прежнему даёт MonsterController (он двигает Body).
        /// </summary>
        [MenuItem("Last Train/Art/Apply Monster Models")]
        public static void ApplyMonsters()
        {
            foreach (var (key, prefabName) in new[] { ("Crawler", "Crawler (graybox)"), ("Brute", "Brute (graybox)") })
            {
                var folder = ProjectPaths.Root + "/Art/Monsters/" + key;
                var spec = JsonUtility.FromJson<StationSpec>(File.ReadAllText(folder + "/monster.json"));
                PrepareModel(folder, spec);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + spec.fbx);
                var path = ProjectPaths.Prefabs + "/" + prefabName + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var body = root.transform.Find("Body");
                    var old = body.Find("Art (Blender)");
                    if (old != null)
                        UnityEngine.Object.DestroyImmediate(old.gameObject);
                    foreach (Transform part in body)
                        part.gameObject.SetActive(false);
                    var art = (GameObject)PrefabUtility.InstantiatePrefab(model, body);
                    art.name = "Art (Blender)";
                    // Поворот не трогаем: у FBX из одного объекта в корне хранится перевод осей Blender → Unity.
                    art.transform.localPosition = Vector3.zero;
                    art.transform.localRotation = model.transform.localRotation;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            Debug.Log("[Art] Монстры: модели из Blender поставлены в префабы");
        }

        /// <summary>Модуль тоннеля из ArtSource/Blender/tunnel_segment.py вместо кубов в префабе сегмента TunnelStreamer.</summary>
        [MenuItem("Last Train/Art/Apply Tunnel Model")]
        public static void ApplyTunnel()
        {
            var spec = JsonUtility.FromJson<StationSpec>(File.ReadAllText(TunnelFolder + "/tunnel.json"));
            PrepareModel(TunnelFolder, spec);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(TunnelFolder + "/" + spec.fbx);
            var root = PrefabUtility.LoadPrefabContents(SegmentPrefabPath);
            try
            {
                var shell = root.transform.Find("Shell");
                foreach (var name in TunnelGraybox)
                {
                    var part = shell.Find(name);
                    if (part != null)
                        part.gameObject.SetActive(false);
                }
                // Рельсы теперь внутри оболочки: в залах станций оболочка скрыта и рельсы дают модели станций.
                var oldRails = root.transform.Find("Rails");
                if (oldRails != null)
                    oldRails.gameObject.SetActive(false);
                var old = shell.Find("Art (Blender)");
                if (old != null)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var art = (GameObject)PrefabUtility.InstantiatePrefab(model, shell);
                art.name = "Art (Blender)";
                art.transform.localPosition = Vector3.zero;
                art.transform.localRotation = Quaternion.identity;
                foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, SegmentPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Art] Тоннель: модуль из Blender поставлен в префаб сегмента");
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
