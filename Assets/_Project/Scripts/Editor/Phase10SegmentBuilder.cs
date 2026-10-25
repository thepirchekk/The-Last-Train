using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Monsters;
using LastTrain.Pooling;
using LastTrain.Train;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 10: префаб Громилы и его пул, SegmentManager и директор ужаса в Metro.
    /// Выпуском Ползунов теперь управляет SegmentManager, тестовая цель Фазы 7 на путях отключается.
    /// </summary>
    static class Phase10SegmentBuilder
    {
        const string BrutePrefabPath = ProjectPaths.Prefabs + "/Brute (graybox).prefab";
        const string BruteConfigPath = ProjectPaths.Monsters + "/Monster_Brute.asset";
        const string RoutePath = ProjectPaths.Routes + "/Route_Sokolnicheskaya.asset";
        const string BodyMaterialPath = ProjectPaths.Materials + "/M_Brute_Body.mat";
        const string EyeMaterialPath = ProjectPaths.Materials + "/M_Brute_Eyes.mat";

        public static void Build()
        {
            var prefab = GetOrCreateBrutePrefab();
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var monsters = GameObject.Find("Monsters").transform;

            if (Object.FindAnyObjectByType<SegmentManager>() == null)
            {
                var train = Object.FindAnyObjectByType<TrainController>();
                var spawner = Object.FindAnyObjectByType<CrawlerSpawner>();
                var spawnerSo = new SerializedObject(spawner);
                spawnerSo.FindProperty("autoSpawn").boolValue = false;
                spawnerSo.ApplyModifiedPropertiesWithoutUndo();

                var poolGo = new GameObject("Pool brute");
                poolGo.transform.SetParent(monsters, false);
                var pool = poolGo.AddComponent<GameObjectPool>();
                var poolSo = new SerializedObject(pool);
                poolSo.FindProperty("prefab").objectReferenceValue = prefab;
                poolSo.FindProperty("prewarm").intValue = 2;
                poolSo.ApplyModifiedPropertiesWithoutUndo();

                var managerGo = new GameObject("Segment Manager");
                managerGo.transform.SetParent(monsters, false);
                var manager = managerGo.AddComponent<SegmentManager>();
                var managerSo = new SerializedObject(manager);
                managerSo.FindProperty("route").objectReferenceValue = Object.FindAnyObjectByType<RouteManager>();
                managerSo.FindProperty("train").objectReferenceValue = train;
                managerSo.FindProperty("crawlers").objectReferenceValue = spawner;
                managerSo.FindProperty("brutePool").objectReferenceValue = pool;
                managerSo.FindProperty("bruteConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MonsterConfig>(BruteConfigPath);
                managerSo.ApplyModifiedPropertiesWithoutUndo();

                var directorGo = new GameObject("Horror Director");
                directorGo.transform.SetParent(monsters, false);
                var emitters = new AudioSource[2];
                for (var i = 0; i < emitters.Length; i++)
                {
                    var emitterGo = new GameObject($"Scare Emitter {i + 1}");
                    emitterGo.transform.SetParent(directorGo.transform, false);
                    emitters[i] = emitterGo.AddComponent<AudioSource>();
                    emitters[i].playOnAwake = false;
                    emitters[i].spatialBlend = 1f;
                    emitters[i].minDistance = 3f;
                    emitters[i].maxDistance = 60f;
                }
                var director = directorGo.AddComponent<HorrorDirector>();
                var directorSo = new SerializedObject(director);
                directorSo.FindProperty("segments").objectReferenceValue = manager;
                directorSo.FindProperty("train").objectReferenceValue = train;
                SetArray(directorSo.FindProperty("emitters"), emitters);
                SetArray(directorSo.FindProperty("clips"), new Object[]
                {
                    PlaceholderAudio.Load(PlaceholderAudio.TunnelKnock), PlaceholderAudio.Load(PlaceholderAudio.TunnelGrowl),
                    PlaceholderAudio.Load(PlaceholderAudio.TunnelScrape), PlaceholderAudio.Load(PlaceholderAudio.CrawlerSteps),
                    PlaceholderAudio.Load(PlaceholderAudio.CrawlerRustle)
                });
                directorSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Тестовая цель Фазы 7 на путях больше не нужна: на пути выходит настоящий Громила.
            var phase7 = GameObject.Find("[Dev] Phase 7 Test Targets");
            if (phase7 != null)
                phase7.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            LogComposition();
        }

        static void LogComposition()
        {
            var route = AssetDatabase.LoadAssetAtPath<RouteConfig>(RoutePath);
            var lines = new System.Text.StringBuilder("[Setup] Перегоны:");
            for (var i = 0; i < route.LegCount; i++)
            {
                var s = route.GetLeg(i).segment;
                lines.Append($" {s.index}:{(s.isQuiet ? "тихий" : $"{s.crawlerCount}П+{s.bruteCount}Г")}(эт.{s.stage})");
            }
            Debug.Log(lines.ToString());
        }

        static GameObject GetOrCreateBrutePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BrutePrefabPath);
            if (existing != null)
                return existing;

            var bodyMaterial = GetOrCreateMaterial(BodyMaterialPath, new Color(0.07f, 0.06f, 0.06f), 0.3f, null);
            var eyeMaterial = GetOrCreateMaterial(EyeMaterialPath, new Color(0.6f, 0.1f, 0.05f), 0.4f, new Color(1.2f, 0.2f, 0.1f));

            // Тяжёлый силуэт ~2.7 м: виден только в свете фар (тёмный матовый материал, тусклые глаза).
            var root = new GameObject("Brute (graybox)");
            root.layer = LayerMask.NameToLayer("Monster");
            var body = GrayboxKit.Empty("Body", root.transform, Vector3.zero).transform;
            Part(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 1.45f, 0f), new Vector3(1.25f, 0.85f, 0.9f), bodyMaterial);
            Part(PrimitiveType.Cube, "Shoulders", body, new Vector3(0f, 2.05f, 0f), new Vector3(1.7f, 0.5f, 0.8f), bodyMaterial);
            Part(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 2.45f, 0.18f), new Vector3(0.55f, 0.5f, 0.55f), bodyMaterial);
            foreach (var x in new[] { -0.95f, 0.95f })
                Part(PrimitiveType.Capsule, "Arm", body, new Vector3(x, 1.25f, 0.1f), new Vector3(0.35f, 0.75f, 0.35f), bodyMaterial);
            foreach (var x in new[] { -0.35f, 0.35f })
                Part(PrimitiveType.Capsule, "Leg", body, new Vector3(x, 0.5f, 0f), new Vector3(0.45f, 0.5f, 0.45f), bodyMaterial);
            foreach (var x in new[] { -0.12f, 0.12f })
                Part(PrimitiveType.Sphere, "Eye", body, new Vector3(x, 2.5f, 0.42f), Vector3.one * 0.06f, eyeMaterial);

            var voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 4f;
            voice.maxDistance = 90f;
            var loop = root.AddComponent<AudioSource>();
            loop.playOnAwake = false;
            loop.spatialBlend = 1f;

            var health = root.AddComponent<HealthComponent>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("kind").enumValueIndex = (int)HealthKind.Monster;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<PooledObject>();

            var monster = root.AddComponent<MonsterController>();
            var so = new SerializedObject(monster);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("voice").objectReferenceValue = voice;
            so.FindProperty("loop").objectReferenceValue = loop;
            so.FindProperty("roarClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.BruteRoar);
            so.FindProperty("stunnedClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.BruteStunned);
            so.FindProperty("impactClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.BruteImpact);
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, BrutePrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GrayboxKit.Primitive(type, name, parent, position, scale, null);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = LayerMask.NameToLayer("Monster");
        }

        static Material GetOrCreateMaterial(string path, Color color, float smoothness, Color? emission)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
