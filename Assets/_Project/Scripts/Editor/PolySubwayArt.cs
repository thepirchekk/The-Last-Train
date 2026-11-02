using System;
using System.IO;
using LastTrain.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Сторонние модели: круглый тоннель из ArtSource/Blender/metro_tube.py и набор POLY - Survival Subway.
    /// Повторный запуск безопасен.
    /// </summary>
    public static class PolySubwayArt
    {
        public const string PolyRoot = "Assets/POLY - Survival Subway";
        const string TubeFolder = ProjectPaths.Root + "/Art/MetroTube";
        const string SegmentPrefabPath = ProjectPaths.Prefabs + "/Tunnel Segment (graybox).prefab";
        const string TubeArtName = "Art (Blender)";
        static readonly string[] DetailParts = { "Detail Passage", "Detail Lab" };

        /// <summary>На сколько метров сдвинуть боковые детали к стене: свод круглый, стены дальше старых ±2.4.</summary>
        const float DetailWallShift = 0.3f;

        /// <summary>Низ вентшахты на своде: старый потолок был 3.9, внутренний свод круглого тоннеля 3.69.</summary>
        const float VentDrop = -0.22f;

        [Serializable]
        class TubeMaterial
        {
            public string name, baseMap, normalMap, maskMap, emissionMap;
        }

        [Serializable]
        class TubeSpec
        {
            public string fbx;
            public TubeMaterial[] materials;
        }

        /// <summary>Материалы набора написаны под встроенный Standard: переводит их на URP Lit, текстуры и цвета сохраняет.</summary>
        [MenuItem("Last Train/Art/Convert POLY Materials")]
        public static void ConvertMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var converted = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { PolyRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == lit)
                    continue;
                var map = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                var color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                var metallic = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f;
                var smoothness = material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : 0.3f;
                var normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
                var emissionMap = material.HasProperty("_EmissionMap") ? material.GetTexture("_EmissionMap") : null;
                var emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
                var emissive = material.IsKeywordEnabled("_EMISSION");
                var cutout = material.HasProperty("_Mode") && Mathf.Approximately(material.GetFloat("_Mode"), 1f);
                var blend = material.HasProperty("_Mode") && material.GetFloat("_Mode") >= 2f;

                material.shader = lit;
                material.enableInstancing = true;
                material.SetTexture("_BaseMap", map);
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
                if (normal != null)
                {
                    material.SetTexture("_BumpMap", normal);
                    material.EnableKeyword("_NORMALMAP");
                }
                if (emissive)
                {
                    material.SetTexture("_EmissionMap", emissionMap);
                    material.SetColor("_EmissionColor", emission);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                if (cutout)
                {
                    material.SetFloat("_AlphaClip", 1f);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                }
                else if (blend)
                {
                    material.SetFloat("_Surface", 1f);
                    material.SetFloat("_ZWrite", 0f);
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.renderQueue = (int)RenderQueue.Transparent;
                }
                EditorUtility.SetDirty(material);
                converted++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Art] POLY: переведено на URP материалов: {converted}");
        }

        /// <summary>Круглый тоннель вместо прямоугольного модуля; ближние сегменты полные, дальние упрощённые.</summary>
        [MenuItem("Last Train/Art/Apply Metro Tube")]
        public static void ApplyTube()
        {
            var spec = JsonUtility.FromJson<TubeSpec>(File.ReadAllText(TubeFolder + "/tube.json"));
            PrepareTubeModel(spec);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(TubeFolder + "/" + spec.fbx);
            var root = PrefabUtility.LoadPrefabContents(SegmentPrefabPath);
            try
            {
                var shell = root.transform.Find("Shell");
                var old = shell.Find(TubeArtName);
                if (old != null)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var art = (GameObject)PrefabUtility.InstantiatePrefab(model, shell);
                art.name = TubeArtName;
                art.transform.localPosition = Vector3.zero;
                art.transform.localRotation = Quaternion.identity;
                SetupLods(art);
                MoveDetailsToWall(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, SegmentPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Art] Тоннель: круглый модуль поставлен в префаб сегмента");
        }

        static void PrepareTubeModel(TubeSpec spec)
        {
            var modelPath = $"{TubeFolder}/{spec.fbx}";
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var m in spec.materials)
            {
                var path = $"{TubeFolder}/{m.name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(lit) { enableInstancing = true };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetTexture("_BaseMap", Texture(m.baseMap, true, false));
                material.SetColor("_BaseColor", Color.white);
                material.SetTexture("_BumpMap", Texture(m.normalMap, false, true));
                material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_MetallicGlossMap", Texture(m.maskMap, false, false));
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.SetTexture("_OcclusionMap", Texture(m.maskMap, false, false));
                material.EnableKeyword("_OCCLUSIONMAP");
                material.SetFloat("_Smoothness", 1f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                if (!string.IsNullOrEmpty(m.emissionMap))
                {
                    material.SetTexture("_EmissionMap", Texture(m.emissionMap, true, false));
                    material.SetColor("_EmissionColor", Color.white);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(material);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), material);
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
        }

        static Texture2D Texture(string file, bool srgb, bool normal)
        {
            var path = $"{TubeFolder}/{file}";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != srgb)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void SetupLods(GameObject art)
        {
            var group = art.AddComponent<LODGroup>();
            var lods = new LOD[3];
            var heights = new[] { 0.07f, 0.02f, 0.002f };
            for (var i = 0; i < 3; i++)
            {
                var renderers = new System.Collections.Generic.List<Renderer>();
                foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.name.StartsWith("LOD" + i, StringComparison.Ordinal))
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderers.Add(renderer);
                    }
                }
                lods[i] = new LOD(heights[i], renderers.ToArray());
            }
            group.SetLODs(lods);
            group.RecalculateBounds();
        }

        /// <summary>Сбойка и лаборатория стояли на старой плоской стене ±2.4; вентшахта — на старом потолке.</summary>
        static void MoveDetailsToWall(Transform root)
        {
            foreach (var name in DetailParts)
            {
                var detail = root.Find(name);
                if (detail == null)
                    continue;
                var side = name == "Detail Lab" ? -1f : 1f;
                detail.localPosition = new Vector3(side * DetailWallShift, 0f, 0f);
            }
            var vent = root.Find("Detail Vent");
            if (vent != null)
                vent.localPosition = new Vector3(0f, VentDrop, 0f);
        }

        // --- Торцы залов ---

        const float SegmentLength = 6f;
        const float TubeCenterY = 0.97f;
        const float CollarRadius = 2.62f;
        const string StationArtRoot = "Art (Blender)";

        /// <summary>
        /// Секции зала выравниваются по сегментам тоннеля: труба заканчивается ровно у торца, а не торчит в зал.
        /// В проёме торца — бетонный воротник с круглым отверстием, он закрывает край трубы.
        /// </summary>
        [MenuItem("Last Train/Art/Apply Station Portals")]
        public static void ApplyPortals()
        {
            var track = UnityEngine.Object.FindAnyObjectByType<LastTrain.Train.SplineTrack>();
            var streamer = UnityEngine.Object.FindAnyObjectByType<LastTrain.World.TunnelStreamer>();
            if (track == null || streamer == null)
            {
                Debug.LogError("[Art] Откройте сцену Metro");
                return;
            }
            track.Build();
            var padding = new SerializedObject(streamer).FindProperty("stationHallPadding").floatValue;
            var collar = CollarMesh();
            var material = CollarMaterial();
            foreach (var station in UnityEngine.Object.FindObjectsByType<LastTrain.World.StationController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var root = station.transform.Find(StationArtRoot);
                if (root == null || station.Config == null)
                    continue;
                var entry = Mathf.Ceil((station.StopDistance - station.Config.platformLength - padding) / SegmentLength) * SegmentLength;
                var exit = Mathf.Floor((station.StopLimit + padding) / SegmentLength) * SegmentLength;
                var entryZ = station.transform.InverseTransformPoint(track.EvaluatePose(entry).position).z;
                var exitZ = station.transform.InverseTransformPoint(track.EvaluatePose(exit).position).z;

                var keep = Mathf.RoundToInt((exitZ - entryZ) / SegmentLength);
                var walls = new System.Collections.Generic.List<Transform>();
                var index = 0;
                foreach (Transform child in root)
                {
                    if (child.name.StartsWith("Section ", StringComparison.Ordinal))
                    {
                        if (index >= keep)
                            walls.Add(child);
                        else
                            child.localPosition = new Vector3(child.localPosition.x, child.localPosition.y, entryZ + index * SegmentLength);
                        index++;
                    }
                }
                foreach (var extra in walls)
                    UnityEngine.Object.DestroyImmediate(extra.gameObject);

                var firstZ = float.MaxValue;
                foreach (Transform child in root)
                {
                    if (child.name.StartsWith("End Wall", StringComparison.Ordinal))
                        firstZ = Mathf.Min(firstZ, child.localPosition.z);
                }
                for (var i = root.childCount - 1; i >= 0; i--)
                {
                    var child = root.GetChild(i);
                    if (child.name == "Portal Collar")
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
                foreach (Transform child in root)
                {
                    if (!child.name.StartsWith("End Wall", StringComparison.Ordinal))
                        continue;
                    var first = Mathf.Abs(child.localPosition.z - firstZ) < 0.01f;
                    child.localPosition = new Vector3(child.localPosition.x, child.localPosition.y, first ? entryZ : exitZ);
                }
                AddCollar(root, entryZ + 0.14f, collar, material);
                AddCollar(root, exitZ - 0.14f, collar, material);
                EditorUtility.SetDirty(station.gameObject);
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            Debug.Log("[Art] Торцы станций выровнены по тоннелю");
        }

        static void AddCollar(Transform root, float z, Mesh mesh, Material material)
        {
            var go = new GameObject("Portal Collar");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Кольцо: снаружи прямоугольник проёма, внутри круг тоннеля, снизу срезано по уровню путей.</summary>
        static Mesh CollarMesh()
        {
            var path = TubeFolder + "/PortalCollar.asset";
            const int steps = 48;
            const float halfWidth = 3.1f, top = 4.2f, bottom = -1.3f;
            var vertices = new Vector3[(steps + 1) * 2];
            var triangles = new int[steps * 6];
            for (var i = 0; i <= steps; i++)
            {
                var a = Mathf.PI * 2f * i / steps;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var inner = new Vector2(dir.x * CollarRadius, TubeCenterY + dir.y * CollarRadius);
                inner.y = Mathf.Max(inner.y, bottom);
                var sx = Mathf.Abs(dir.x) > 0.0001f ? halfWidth / Mathf.Abs(dir.x) : float.MaxValue;
                var sy = dir.y > 0.0001f ? (top - TubeCenterY) / dir.y : dir.y < -0.0001f ? (TubeCenterY - bottom) / -dir.y : float.MaxValue;
                var s = Mathf.Min(sx, sy);
                vertices[i * 2] = inner;
                vertices[i * 2 + 1] = new Vector2(dir.x * s, TubeCenterY + dir.y * s);
                if (i == steps)
                    break;
                var t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = i * 2 + 1;
                triangles[t + 2] = i * 2 + 3;
                triangles[t + 3] = i * 2;
                triangles[t + 4] = i * 2 + 3;
                triangles[t + 5] = i * 2 + 2;
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "PortalCollar" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            var normals = new Vector3[vertices.Length];
            for (var i = 0; i < normals.Length; i++)
                normals[i] = Vector3.back;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        static Material CollarMaterial()
        {
            var path = TubeFolder + "/M_PortalCollar.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.29f));
            material.SetFloat("_Smoothness", 0.1f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(material);
            return material;
        }

        // --- Пропсы на платформах ---

        static readonly string[] PlatformProps =
        {
            "Interiors/SM_Bench", "Exteriors/SM_Trash_Can_01", "Exteriors/SM_Vending_Machine_Soda", "Exteriors/SM_Payphone",
            "Props/SM_Cardboard_Box_01", "Interiors/SM_Bench", "Exteriors/SM_Trash_Can_03", "Exteriors/SM_Ticket_Vending_Machine",
            "Props/SM_Suitcase_01", "Exteriors/SM_Trash_Bag_01", "Interiors/SM_Bench", "Exteriors/SM_Vending_Machine_Food",
            "Props/SM_Cardboard_Box_02", "Exteriors/SM_Mailbox", "Props/SM_Barrel_01", "Props/SM_Open_Suitcase_01",
            "Exteriors/SM_ATM_Machne", "Exteriors/SM_Trash_Bag_03", "Props/SM_Newspaper_01", "Props/SM_Shopping_Cart"
        };

        /// <summary>Длина зоны платформы перед точкой остановки, где у дверей вагона ждут пассажиры.</summary>
        const float QueueZone = 26f;

        /// <summary>Детали POLY вдоль платформ: за зоной, где ждут пассажиры, не задевая колонны и пилоны.</summary>
        [MenuItem("Last Train/Art/Apply Station Props")]
        public static void ApplyProps()
        {
            var placed = 0;
            foreach (var station in UnityEngine.Object.FindObjectsByType<LastTrain.World.StationController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var art = station.transform.Find(StationArtRoot);
                if (art == null || station.Config == null)
                    continue;
                var old = station.transform.Find("Decor (POLY)");
                if (old != null)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var root = new GameObject("Decor (POLY)").transform;
                root.SetParent(station.transform, false);

                var temp = new System.Collections.Generic.List<MeshCollider>();
                foreach (var filter in art.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.sharedMesh != null && filter.GetComponent<Collider>() == null)
                        temp.Add(filter.gameObject.AddComponent<MeshCollider>());
                }
                Physics.SyncTransforms();
                var random = new System.Random(station.Config.order * 4099 + 17);
                var kind = station.Config.order * 3;
                for (var along = -station.Config.platformLength + 4f; along < -3f; along += 3.5f + (float)random.NextDouble() * 3f)
                {
                    var name = PlatformProps[kind++ % PlatformProps.Length];
                    if (PlaceProp(station.transform, root, name, along, temp, random))
                        placed++;
                }
                foreach (var collider in temp)
                    UnityEngine.Object.DestroyImmediate(collider);
                EditorUtility.SetDirty(station.gameObject);
            }
            Physics.SyncTransforms();
            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[Art] POLY: на платформах расставлено деталей: {placed}");
        }

        static bool PlaceProp(Transform station, Transform root, string name, float along, System.Collections.Generic.List<MeshCollider> hall, System.Random random)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PolyRoot}/Prefab/{name}.prefab");
            if (prefab == null)
            {
                Debug.LogWarning("[Art] В POLY нет " + name);
                return false;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var collider in go.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);

            // Платформа слева, край -1.45. Пассажиры ждут у дверей в зоне остановки, до 3.4 м от края:
            // там детали стоят за ними, на остальной платформе — ближе к краю, чтобы их было видно из кабины.
            var spots = along > -QueueZone ? new[] { -5.3f, -5.9f, -6.6f, -4.95f } : new[] { -3.1f, -3.6f, -2.75f, -4.3f, -5.3f };
            foreach (var x in spots)
            {
                go.transform.localPosition = new Vector3(x, 0f, along);
                go.transform.localRotation = Quaternion.Euler(0f, 90f + (float)random.NextDouble() * 6f - 3f, 0f);
                var bounds = Bounds(go);
                go.transform.position += Vector3.up * (station.TransformPoint(Vector3.zero).y - bounds.min.y);
                bounds = Bounds(go);
                if (!FloorUnder(bounds.center) || Blocked(bounds, hall))
                    continue;
                return true;
            }
            UnityEngine.Object.DestroyImmediate(go);
            return false;
        }

        static Bounds Bounds(GameObject go)
        {
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static bool FloorUnder(Vector3 point)
        {
            return Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 4f) && hit.point.y > point.y - 3f && Mathf.Abs(hit.normal.y) > 0.9f;
        }

        static bool Blocked(Bounds bounds, System.Collections.Generic.List<MeshCollider> hall)
        {
            var center = bounds.center + Vector3.up * 0.1f;
            var half = bounds.extents + new Vector3(0.15f, -0.08f, 0.15f);
            foreach (var hit in Physics.OverlapBox(center, half))
            {
                if (hit is MeshCollider mesh && hall.Contains(mesh))
                    return true;
            }
            return false;
        }

        // --- Шрифт экранов ---

        const string CabPrefabPath = ProjectPaths.Prefabs + "/Train Cab (graybox).prefab";
        const string FontPath = ProjectPaths.Root + "/Fonts/Tiny5.ttf";
        const string ScreenTextMaterialPath = ProjectPaths.Root + "/Fonts/M_ScreenText.mat";
        const string PanelFontPath = ProjectPaths.Root + "/Fonts/LaborUnion.ttf";
        const string PanelTextMaterialPath = ProjectPaths.Root + "/Fonts/M_PanelText.mat";

        /// <summary>Шрифты кабины: Tiny5 на экранах, Labor Union на пультах. После Apply Cab Console запускать заново: тот сбрасывает размеры текста.</summary>
        [MenuItem("Last Train/Art/Apply Screen Font")]
        public static void ApplyFont()
        {
            var root = PrefabUtility.LoadPrefabContents(CabPrefabPath);
            try
            {
                ApplyScreenFont(root.transform);
                ApplyPanelFont(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Art] Кабина: шрифты экранов и пультов");
        }

        const string FontCharacters = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?%/-—+()[]<>«»№";
        const int FontPixelSize = 40;
        const int PanelFontPixelSize = 64;

        static readonly string[] ScreenRoots = { "Main Instruments", "Station Display", "Passenger Display", "Hint Display", "Status Screen" };
        static readonly string[] PanelRoots = { "Startup Console", "Tools Console", "Door Console", "Informant Panel", "Throttle Pedestal" };

        /// <summary>Размер символов на экранах по именам объектов TextMesh.</summary>
        static readonly System.Collections.Generic.Dictionary<string, float> ScreenTextSizes = new()
        {
            { "Speed", 0.019f }, { "Speed Unit", 0.0052f }, { "Notch", 0.0068f }, { "Hull Label", 0.0052f }, { "Track Label", 0.0068f },
            { "Text", 0.0056f }, { "Passenger Display", 0.0056f }, { "Hint Display", 0.0052f }, { "Status Screen", 0.0072f }
        };

        /// <summary>Зелёный электронный цвет текста экранов.</summary>
        static readonly Color ScreenGreen = new(0.25f, 1f, 0.4f);

        /// <summary>Отступ левого края текста от центра экрана: длинные строки не должны упираться в рамку.</summary>
        const float ScreenTextInset = 0.115f;
        const float CenterScreenTextInset = 0.135f;

        /// <summary>Подпись как краска на плите: матовый приглушённый цвет вместо светлого.</summary>
        static readonly Color PanelPaint = new(0.42f, 0.41f, 0.37f, 0.9f);

        /// <summary>Верх плиты пульта относительно кнопки: плита в центре -0.022, половина толщины 0.01; плюс зазор от мерцания.</summary>
        const float SlabSurfaceY = -0.0115f;

        const float PanelTextSize = 0.0015f;

        static void ApplyScreenFont(Transform cab)
        {
            var font = PrepareFont(FontPath, FontPixelSize, FontRenderingMode.HintedRaster);
            var material = TextMaterial(ScreenTextMaterialPath, font, FilterMode.Point);
            StationArtLibrary.PlaceScreenText(cab, CenterScreenTextInset, ScreenTextInset, 0.03f, -0.03f, -0.058f);
            // Ступень контроллера красит текст сама: на экране все её состояния тоже зелёные, смысл несёт надпись.
            var instruments = cab.GetComponentInChildren<LastTrain.Cockpit.DriverInstruments>(true);
            if (instruments != null)
            {
                var so = new SerializedObject(instruments);
                foreach (var field in new[] { "tractionColor", "coastColor", "brakeColor", "emergencyColor" })
                    so.FindProperty(field).colorValue = ScreenGreen;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var name in ScreenRoots)
            {
                var screen = cab.Find(name);
                if (screen == null)
                    continue;
                foreach (var text in screen.GetComponentsInChildren<TextMesh>(true))
                {
                    if (ScreenTextSizes.TryGetValue(text.name, out var size))
                        text.characterSize = size;
                    if (text.name == "Status Screen")
                        text.lineSpacing = 1f;
                    text.color = ScreenGreen;
                    text.font = font;
                    text.fontSize = 0;
                    text.GetComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
        }

        static void ApplyPanelFont(Transform cab)
        {
            var font = PrepareFont(PanelFontPath, PanelFontPixelSize, FontRenderingMode.Smooth);
            var material = TextMaterial(PanelTextMaterialPath, font, FilterMode.Bilinear);
            foreach (var name in PanelRoots)
            {
                var panel = cab.Find(name);
                if (panel == null)
                    continue;
                foreach (var text in panel.GetComponentsInChildren<TextMesh>(true))
                {
                    text.font = font;
                    text.fontSize = 0;
                    text.characterSize = PanelTextSize;
                    text.color = PanelPaint;
                    text.GetComponent<MeshRenderer>().sharedMaterial = material;
                    // Подпись кнопки висела над плитой на высоте колпачка: кладём на поверхность, чтобы не плавала при движении головы.
                    if (name != "Throttle Pedestal")
                    {
                        var p = text.transform.localPosition;
                        text.transform.localPosition = new Vector3(p.x, SlabSurfaceY, p.z);
                    }
                }
            }
        }

        static Font PrepareFont(string path, int pixelSize, FontRenderingMode mode)
        {
            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(path);
            if (importer.fontTextureCase != FontTextureCase.CustomSet || importer.customCharacters != FontCharacters || importer.fontSize != pixelSize || importer.fontRenderingMode != mode)
            {
                importer.fontTextureCase = FontTextureCase.CustomSet;
                importer.customCharacters = FontCharacters;
                importer.fontSize = pixelSize;
                importer.fontRenderingMode = mode;
                importer.SaveAndReimport();
            }
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            var missing = new System.Text.StringBuilder();
            foreach (var c in FontCharacters)
            {
                if (!font.HasCharacter(c))
                    missing.Append(c);
            }
            if (missing.Length > 0)
                Debug.LogWarning($"[Art] В шрифте {font.name} нет символов: {missing}");
            return font;
        }

        static Material TextMaterial(string path, Font font, FilterMode filter)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("LastTrain/Text3D"));
                AssetDatabase.CreateAsset(material, path);
            }
            var texture = font.material.mainTexture;
            texture.filterMode = filter;
            material.mainTexture = texture;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
