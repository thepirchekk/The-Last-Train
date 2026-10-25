using System.Collections.Generic;
using LastTrain.Config;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Создаёт конфиги со стартовыми значениями из GDD. Существующие ассеты не перезаписываются,
    /// чтобы не затирать ручную балансировку.
    /// </summary>
    static class DefaultConfigFactory
    {
        struct StationSeed
        {
            public string id;
            public string name;
            public int passengers;
            public Color color;
        }

        struct SegmentSeed
        {
            public int stage;
            public bool quiet;
            public int crawlers;
            public int brutes;
            public int maxActive;
            public float aggression;
            public float light;
            public bool flicker;
        }

        // GDD, раздел 9: порядок станций Сокольнической линии и стартовая посадка.
        static readonly StationSeed[] Stations =
        {
            new() { id = "BulvarRokossovskogo", name = "Бульвар Рокоссовского", passengers = 4, color = new Color(0.85f, 0.75f, 0.55f) },
            new() { id = "Cherkizovskaya", name = "Черкизовская", passengers = 4, color = new Color(0.75f, 0.80f, 0.85f) },
            new() { id = "PreobrazhenskayaPloshchad", name = "Преображенская площадь", passengers = 5, color = new Color(0.90f, 0.85f, 0.80f) },
            new() { id = "Sokolniki", name = "Сокольники", passengers = 5, color = new Color(0.70f, 0.75f, 0.65f) },
            new() { id = "Krasnoselskaya", name = "Красносельская", passengers = 5, color = new Color(0.80f, 0.60f, 0.55f) },
            new() { id = "Komsomolskaya", name = "Комсомольская", passengers = 8, color = new Color(0.95f, 0.90f, 0.70f) },
            new() { id = "KrasnyeVorota", name = "Красные ворота", passengers = 5, color = new Color(0.80f, 0.35f, 0.30f) },
            new() { id = "ChistyePrudy", name = "Чистые пруды", passengers = 6, color = new Color(0.60f, 0.75f, 0.80f) },
            new() { id = "Lubyanka", name = "Лубянка", passengers = 6, color = new Color(0.85f, 0.80f, 0.70f) },
            new() { id = "OkhotnyRyad", name = "Охотный ряд", passengers = 8, color = new Color(0.90f, 0.88f, 0.85f) },
            new() { id = "BibliotekaImeniLenina", name = "Библиотека имени Ленина", passengers = 6, color = new Color(0.75f, 0.70f, 0.60f) },
            new() { id = "Kropotkinskaya", name = "Кропоткинская", passengers = 6, color = new Color(0.92f, 0.92f, 0.88f) },
            new() { id = "ParkKultury", name = "Парк культуры", passengers = 0, color = new Color(0.85f, 0.80f, 0.65f) },
        };

        // GDD, раздел 13: четыре этапа, тихие перегоны 3, 6, 10.
        static readonly SegmentSeed[] Segments =
        {
            new() { stage = 1, quiet = true, maxActive = 0, aggression = 1f, light = 0.35f },
            new() { stage = 1, crawlers = 2, maxActive = 2, aggression = 1f, light = 0.3f },
            new() { stage = 1, quiet = true, maxActive = 0, aggression = 1f, light = 0.3f },
            new() { stage = 1, crawlers = 3, maxActive = 2, aggression = 1f, light = 0.25f },
            new() { stage = 2, crawlers = 4, brutes = 1, maxActive = 3, aggression = 1.15f, light = 0.25f },
            new() { stage = 2, quiet = true, maxActive = 0, aggression = 1.15f, light = 0.25f },
            new() { stage = 2, crawlers = 5, brutes = 1, maxActive = 3, aggression = 1.2f, light = 0.2f },
            new() { stage = 3, crawlers = 5, brutes = 1, maxActive = 4, aggression = 1.3f, light = 0.15f },
            new() { stage = 3, crawlers = 6, brutes = 2, maxActive = 4, aggression = 1.35f, light = 0.15f },
            new() { stage = 3, quiet = true, maxActive = 0, aggression = 1.35f, light = 0.1f, flicker = true },
            new() { stage = 4, crawlers = 6, brutes = 2, maxActive = 4, aggression = 1.45f, light = 0.12f },
            new() { stage = 4, crawlers = 6, brutes = 2, maxActive = 4, aggression = 1.5f, light = 0.1f },
            new() { stage = 4, crawlers = 6, brutes = 2, maxActive = 4, aggression = 1.65f, light = 0.08f, flicker = true },
        };

        public static void CreateAll()
        {
            GetOrCreate<TrainConfig>($"{ProjectPaths.Configs}/TrainConfig.asset", null);
            GetOrCreate<ToolsConfig>($"{ProjectPaths.Configs}/ToolsConfig.asset", null);
            GetOrCreate<MotionConfig>($"{ProjectPaths.Configs}/MotionConfig.asset", null);
            CreateMonsters();

            var stations = CreateStations();
            var segments = CreateSegments();

            var fullRoute = GetOrCreate<RouteConfig>($"{ProjectPaths.Routes}/Route_Sokolnicheskaya.asset", route =>
            {
                for (var i = 0; i < stations.Count; i++)
                    route.legs.Add(new RouteConfig.Leg { segment = segments[i], destination = stations[i] });
            });

            // RoadMap: сначала проверять поездку на трёх станциях — начало, середина и «Парк культуры».
            GetOrCreate<RouteConfig>($"{ProjectPaths.Routes}/Route_Test3Stations.asset", route =>
            {
                route.lineName = "Тест: 3 станции";
                foreach (var i in new[] { 0, 6, 12 })
                    route.legs.Add(new RouteConfig.Leg { segment = segments[i], destination = stations[i] });
            });

            Debug.Log($"[Setup] Конфиги готовы: {fullRoute.LegCount} перегонов, посадка {fullRoute.TotalBoardingPassengers()} пассажиров");
        }

        static void CreateMonsters()
        {
            GetOrCreate<MonsterConfig>($"{ProjectPaths.Monsters}/Monster_Crawler.asset", m =>
            {
                m.kind = MonsterKind.Crawler;
                m.displayName = "Ползун";
                m.maxHealth = 1f;
                m.moveSpeed = 9f;
                m.reactionTime = 1.5f;
                m.warningLeadTime = 2f;
            });

            GetOrCreate<MonsterConfig>($"{ProjectPaths.Monsters}/Monster_Brute.asset", m =>
            {
                m.kind = MonsterKind.Brute;
                m.displayName = "Громила";
                m.maxHealth = 1f;
                m.moveSpeed = 3f;
                m.reactionTime = 2f;
                m.warningLeadTime = 3f;
                m.roofDamagePerSecond = 0f;
                m.breachDelay = 0f;
                m.breachDamage = 0f;
                m.landingDamage = 0f;
                m.roofCrawlSpeed = 0f;
            });
        }

        static List<StationConfig> CreateStations()
        {
            var result = new List<StationConfig>(Stations.Length);
            for (var i = 0; i < Stations.Length; i++)
            {
                var seed = Stations[i];
                var order = i + 1;
                var isFinal = order == Stations.Length;
                result.Add(GetOrCreate<StationConfig>($"{ProjectPaths.Stations}/Station_{order:00}_{seed.id}.asset", s =>
                {
                    s.displayName = seed.name;
                    s.order = order;
                    s.isFinal = isFinal;
                    s.moduleVariant = i % 3;
                    s.accentColor = seed.color;
                    s.passengerCount = seed.passengers;
                    // GDD 9.1: 8–12 с, на крупных станциях дольше.
                    s.boardingTime = isFinal ? 6f : 8f + Mathf.Max(0, seed.passengers - 4);
                    s.restoresTools = !isFinal;
                }));
            }
            return result;
        }

        static List<SegmentConfig> CreateSegments()
        {
            var result = new List<SegmentConfig>(Segments.Length);
            for (var i = 0; i < Segments.Length; i++)
            {
                var seed = Segments[i];
                var index = i + 1;
                result.Add(GetOrCreate<SegmentConfig>($"{ProjectPaths.Segments}/Segment_{index:00}.asset", s =>
                {
                    s.index = index;
                    s.stage = seed.stage;
                    s.plannedLength = index == 1 ? 300f : 700f;
                    s.isQuiet = seed.quiet;
                    s.crawlerCount = seed.crawlers;
                    s.bruteCount = seed.brutes;
                    s.maxActive = seed.maxActive;
                    s.aggressionMultiplier = seed.aggression;
                    s.tunnelLightLevel = seed.light;
                    s.flickeringLights = seed.flicker;
                }));
            }
            return result;
        }

        static T GetOrCreate<T>(string path, System.Action<T> initialize) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
                return existing;

            var asset = ScriptableObject.CreateInstance<T>();
            initialize?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
