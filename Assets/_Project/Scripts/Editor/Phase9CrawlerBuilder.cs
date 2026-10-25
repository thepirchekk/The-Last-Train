using System.Collections.Generic;
using System.Linq;
using LastTrain.Cockpit;
using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Monsters;
using LastTrain.Passengers;
using LastTrain.Pooling;
using LastTrain.Train;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 9: префаб Ползуна, пул, точки спавна вдоль линии, спавнер и монитор крыши в Metro;
    /// в кабине — дрожание пультов, пробоина крыши и лампы «КРЫША».
    /// </summary>
    static class Phase9CrawlerBuilder
    {
        const string CrawlerPrefabPath = ProjectPaths.Prefabs + "/Crawler (graybox).prefab";
        const string CrawlerConfigPath = ProjectPaths.Monsters + "/Monster_Crawler.asset";
        const string BodyMaterialPath = ProjectPaths.Materials + "/M_Crawler_Body.mat";
        const string EyeMaterialPath = ProjectPaths.Materials + "/M_Crawler_Eyes.mat";
        static readonly Color RoofLampColor = new(1f, 0.15f, 0.1f);

        public static void Build()
        {
            var prefab = GetOrCreateCrawlerPrefab();
            UpgradeCab();

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            if (Object.FindAnyObjectByType<CrawlerSpawner>() == null)
            {
                var config = AssetDatabase.LoadAssetAtPath<MonsterConfig>(CrawlerConfigPath);
                var train = Object.FindAnyObjectByType<TrainController>();
                var track = Object.FindAnyObjectByType<SplineTrack>();
                track.Build();

                var root = new GameObject("Monsters").transform;
                var poolGo = new GameObject("Pool crawler");
                poolGo.transform.SetParent(root, false);
                var pool = poolGo.AddComponent<GameObjectPool>();
                var poolSo = new SerializedObject(pool);
                poolSo.FindProperty("prefab").objectReferenceValue = prefab;
                poolSo.FindProperty("prewarm").intValue = 3;
                poolSo.ApplyModifiedPropertiesWithoutUndo();

                var pointsGo = new GameObject("Monster Spawn Points");
                pointsGo.transform.SetParent(root, false);
                var points = pointsGo.AddComponent<MonsterSpawnPoints>();
                points.SetPoints(track, GeneratePoints(track));
                EditorUtility.SetDirty(points);

                var spawnerGo = new GameObject("Crawler Spawner");
                spawnerGo.transform.SetParent(root, false);
                var spawner = spawnerGo.AddComponent<CrawlerSpawner>();
                var spawnerSo = new SerializedObject(spawner);
                spawnerSo.FindProperty("train").objectReferenceValue = train;
                spawnerSo.FindProperty("pool").objectReferenceValue = pool;
                spawnerSo.FindProperty("crawlerConfig").objectReferenceValue = config;
                spawnerSo.FindProperty("spawnPoints").objectReferenceValue = points;
                spawnerSo.ApplyModifiedPropertiesWithoutUndo();

                var monitorGo = new GameObject("Roof Threat Monitor");
                monitorGo.transform.SetParent(root, false);
                var monitor = monitorGo.AddComponent<RoofThreatMonitor>();
                var monitorSo = new SerializedObject(monitor);
                monitorSo.FindProperty("passengers").objectReferenceValue = Object.FindAnyObjectByType<PassengerSystem>();
                monitorSo.FindProperty("doors").objectReferenceValue = train.GetComponentInChildren<TrainDoors>();
                monitorSo.FindProperty("crawlerConfig").objectReferenceValue = config;
                monitorSo.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[Setup] Ползуны: точек спавна {points.Count}");
            }

            // Тестовая цель Фазы 7 на крыше больше не нужна: на крышу садятся настоящие Ползуны.
            var roofDummy = Object.FindAnyObjectByType<LastTrain.DebugTools.TestRoofTarget>(FindObjectsInactive.Include);
            if (roofDummy != null)
                roofDummy.gameObject.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Каждые ~90 м, по очереди у левой и правой стены, каждая четвёртая — вентшахта; без депо и залов станций.</summary>
        static MonsterSpawnPoints.Point[] GeneratePoints(SplineTrack track)
        {
            var halls = Object.FindObjectsByType<StationController>(FindObjectsSortMode.None)
                .Select(s => (from: s.StopDistance - s.Config.platformLength - 12f, to: s.StopLimit + 12f)).ToArray();
            var random = new System.Random(9);
            var result = new List<MonsterSpawnPoints.Point>();
            var index = 0;
            for (var d = 80f; d < track.Length - 60f; d += 90f + (float)random.NextDouble() * 40f - 20f)
            {
                if (halls.Any(h => d > h.from && d < h.to))
                    continue;
                result.Add(new MonsterSpawnPoints.Point { distance = d, side = index % 2 == 0 ? -1f : 1f, ceiling = index % 4 == 3 });
                index++;
            }
            return result.ToArray();
        }

        static GameObject GetOrCreateCrawlerPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CrawlerPrefabPath);
            if (existing != null)
                return existing;

            var bodyMaterial = GetOrCreateMaterial(BodyMaterialPath, new Color(0.08f, 0.05f, 0.07f), 0.85f, null);
            var eyeMaterial = GetOrCreateMaterial(EyeMaterialPath, new Color(0.4f, 1f, 0.4f), 0.5f, new Color(1.5f, 4f, 1.2f));

            var root = new GameObject("Crawler (graybox)");
            root.layer = LayerMask.NameToLayer("Monster");
            var body = GrayboxKit.Empty("Body", root.transform, Vector3.zero).transform;
            Part(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.3f, 0f), new Vector3(0.45f, 0.6f, 0.35f), bodyMaterial, Quaternion.Euler(90f, 0f, 0f));
            Part(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 0.38f, 0.62f), new Vector3(0.32f, 0.26f, 0.36f), bodyMaterial);
            foreach (var x in new[] { -0.3f, 0.3f })
            {
                foreach (var z in new[] { -0.35f, 0.3f })
                    Part(PrimitiveType.Cube, "Leg", body, new Vector3(x, 0.15f, z), new Vector3(0.06f, 0.06f, 0.42f), bodyMaterial, Quaternion.Euler(35f, x > 0f ? 50f : -50f, 0f));
            }
            foreach (var x in new[] { -0.08f, 0.08f })
                Part(PrimitiveType.Sphere, "Eye", body, new Vector3(x, 0.44f, 0.78f), Vector3.one * 0.05f, eyeMaterial);

            var voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 2f;
            voice.maxDistance = 50f;
            var loop = root.AddComponent<AudioSource>();
            loop.playOnAwake = false;
            loop.loop = true;
            loop.spatialBlend = 1f;
            loop.minDistance = 1.5f;
            loop.maxDistance = 35f;

            var health = root.AddComponent<HealthComponent>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("kind").enumValueIndex = (int)HealthKind.Monster;
            healthSo.FindProperty("maxHealth").floatValue = 1f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<PooledObject>();

            var monster = root.AddComponent<MonsterController>();
            var so = new SerializedObject(monster);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("voice").objectReferenceValue = voice;
            so.FindProperty("loop").objectReferenceValue = loop;
            so.FindProperty("rustleLoop").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.CrawlerRustle);
            so.FindProperty("stepsLoop").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.CrawlerSteps);
            so.FindProperty("landClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.CrawlerLand);
            so.FindProperty("shriekClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.CrawlerShriek);
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CrawlerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            var go = GrayboxKit.Primitive(type, name, parent, position, scale, null, rotation);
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

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var cab = root.transform;
                if (cab.GetComponent<CabShaker>() != null)
                    return;

                // Дрожат пульты и табло; камера и рукоятка остаются на месте.
                var shaker = cab.gameObject.AddComponent<CabShaker>();
                var shakerSo = new SerializedObject(shaker);
                var shaken = new[] { "Startup Console", "Tools Console", "Door Console", "Informant Panel", "Station Display", "Passenger Display", "Debug Readout" }
                    .Select(n => cab.Find(n)).Where(t => t != null).ToArray();
                var array = shakerSo.FindProperty("shaken");
                array.arraySize = shaken.Length;
                for (var i = 0; i < shaken.Length; i++)
                    array.GetArrayElementAtIndex(i).objectReferenceValue = shaken[i];
                shakerSo.FindProperty("flickerLight").objectReferenceValue = cab.Find("Cab Light").GetComponent<Light>();
                shakerSo.ApplyModifiedPropertiesWithoutUndo();

                // Пробоина: рваные края металла и тёмная дыра в потолке над сиденьем.
                var shell = cab.Find("Shell");
                var breach = GrayboxKit.Empty("Roof Breach", shell, new Vector3(0f, 2.05f, 0.15f));
                GrayboxKit.Primitive(PrimitiveType.Cube, "Hole", breach.transform, Vector3.zero, new Vector3(0.6f, 0.06f, 0.5f), GrayboxKit.HousingMaterial);
                var random = new System.Random(3);
                for (var i = 0; i < 7; i++)
                {
                    var angle = i / 7f * Mathf.PI * 2f;
                    var position = new Vector3(Mathf.Cos(angle) * 0.32f, -0.08f, Mathf.Sin(angle) * 0.27f);
                    GrayboxKit.Primitive(PrimitiveType.Cube, "Shard", breach.transform, position, new Vector3(0.05f, 0.18f + (float)random.NextDouble() * 0.1f, 0.12f), GrayboxKit.MetalMaterial, Quaternion.Euler((float)random.NextDouble() * 50f - 25f, angle * Mathf.Rad2Deg, 25f));
                }
                var breachAudio = breach.AddComponent<AudioSource>();
                breachAudio.playOnAwake = false;
                breachAudio.spatialBlend = 0.8f;
                var breachVisual = cab.gameObject.AddComponent<CabBreachVisual>();
                var breachSo = new SerializedObject(breachVisual);
                breachSo.FindProperty("breach").objectReferenceValue = breach;
                breachSo.FindProperty("audioSource").objectReferenceValue = breachAudio;
                breachSo.FindProperty("breachClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.RoofBreach);
                breachSo.ApplyModifiedPropertiesWithoutUndo();

                // Лампы «КРЫША» слева над приборной доской, не загораживают лобовое стекло.
                var panel = GrayboxKit.Empty("Roof Threat Panel", cab, new Vector3(-0.3f, 0.95f, 0.74f), Quaternion.Euler(-62f, 22f, 0f)).transform;
                GrayboxKit.Primitive(PrimitiveType.Cube, "Slab", panel, new Vector3(0f, -0.012f, 0f), new Vector3(0.16f, 0.012f, 0.07f), GrayboxKit.PanelMaterial);
                GrayboxKit.Primitive(PrimitiveType.Cube, "Stand", cab, new Vector3(-0.3f, 0.9f, 0.76f), new Vector3(0.05f, 0.09f, 0.05f), GrayboxKit.PanelMaterial);
                var lamps = new IndicatorLamp[3];
                var labels = new[] { "TAIL", "MID", "CAB" };
                for (var i = 0; i < 3; i++)
                {
                    var x = -0.05f + i * 0.05f;
                    lamps[i] = IndicatorLampFactory.Create(panel, $"Roof{labels[i]}", new Vector3(x, 0f, 0.008f), RoofLampColor, 0.018f);
                    GrayboxKit.Label($"{labels[i]} Label", panel, new Vector3(x, 0.001f, -0.018f), Quaternion.Euler(90f, 0f, 0f), labels[i], 0.0014f, new Color(0.85f, 0.85f, 0.8f));
                }
                GrayboxKit.Label("Roof Title", panel, new Vector3(0f, 0.001f, 0.03f), Quaternion.Euler(90f, 0f, 0f), "ROOF", 0.0016f, new Color(1f, 0.6f, 0.5f));
                var roofLamps = panel.gameObject.AddComponent<RoofThreatLamps>();
                var lampsSo = new SerializedObject(roofLamps);
                lampsSo.FindProperty("tailLamp").objectReferenceValue = lamps[0];
                lampsSo.FindProperty("middleLamp").objectReferenceValue = lamps[1];
                lampsSo.FindProperty("cabLamp").objectReferenceValue = lamps[2];
                lampsSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
