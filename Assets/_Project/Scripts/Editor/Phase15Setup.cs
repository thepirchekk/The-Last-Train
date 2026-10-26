using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Train;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 15 RoadMap: обстановка депо, детали тоннеля (боковые проходы, вентшахты, следы лаборатории)
    /// и отделка станций по трём модулям. Надстройка над готовым маршрутом: станции, монстры и пассажиры не пересобираются.
    /// Повторный запуск пересобирает только декор.
    /// </summary>
    public static class Phase15Setup
    {
        const string DecorName = "Decor (Phase 15)";
        const string SegmentPrefabPath = ProjectPaths.Prefabs + "/Tunnel Segment (graybox).prefab";

        const string TileMaterial = ProjectPaths.Materials + "/M_Graybox_Tile.mat";
        const string VoidMaterial = ProjectPaths.Materials + "/M_Graybox_Void.mat";
        const string HazardMaterial = ProjectPaths.Materials + "/M_Graybox_Hazard.mat";
        const string BronzeMaterial = ProjectPaths.Materials + "/M_Graybox_Bronze.mat";
        const string LabGlowMaterial = ProjectPaths.Materials + "/M_Graybox_LabGlow.mat";
        const string WoodMaterial = ProjectPaths.Materials + "/M_Graybox_Wood.mat";

        // Геометрия зала из Phase5RouteBuilder (локальные координаты станции).
        const float PlatformEdge = 1.45f;
        const float PlatformWidth = 5f;

        [MenuItem("Last Train/Setup/Phase 15 — Depot, Tunnels & Stations")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            CreateMaterials();
            UpgradeTunnelSegment();

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            DecorateDepot();
            var stations = Object.FindObjectsByType<StationController>(FindObjectsSortMode.None);
            foreach (var station in stations)
                DecorateStation(station);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Setup] Фаза 15 готова: депо, детали тоннеля, отделка {stations.Length} станций.");
        }

        static void CreateMaterials()
        {
            GrayboxKit.GetOrCreateMaterial(TileMaterial, new Color(0.88f, 0.86f, 0.78f), 0f, 0.85f);
            GrayboxKit.GetOrCreateMaterial(VoidMaterial, new Color(0.01f, 0.01f, 0.012f), 0f, 0f);
            GrayboxKit.GetOrCreateMaterial(HazardMaterial, new Color(0.95f, 0.72f, 0.08f), 0f, 0.35f);
            GrayboxKit.GetOrCreateMaterial(BronzeMaterial, new Color(0.55f, 0.38f, 0.18f), 0.85f, 0.55f);
            GrayboxKit.GetOrCreateMaterial(LabGlowMaterial, new Color(0.1f, 0.4f, 0.15f), 0f, 0.8f, emissive: true, emission: new Color(0.3f, 1.6f, 0.45f));
            GrayboxKit.GetOrCreateMaterial(WoodMaterial, new Color(0.36f, 0.22f, 0.12f), 0f, 0.35f);
        }

        // ---------- Тоннель ----------

        static void UpgradeTunnelSegment()
        {
            var root = PrefabUtility.LoadPrefabContents(SegmentPrefabPath);
            try
            {
                var t = root.transform;
                foreach (var name in new[] { "Detail Passage", "Detail Vent", "Detail Lab" })
                {
                    var old = t.Find(name);
                    if (old != null)
                        Object.DestroyImmediate(old.gameObject);
                }
                var shell = t.Find("Shell");
                var cables = shell.Find("Cables");
                if (cables != null)
                    Object.DestroyImmediate(cables.gameObject);

                BuildCables(shell);
                BuildPassage(t);
                BuildVent(t);
                BuildLab(t);

                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, SegmentPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Кабельные лотки по левой стене во всех сегментах: тоннель перестаёт быть гладкой трубой.</summary>
        static void BuildCables(Transform shell)
        {
            var cables = GrayboxKit.Empty("Cables", shell, Vector3.zero).transform;
            const float length = 6.08f;
            for (var i = 0; i < 3; i++)
                GrayboxKit.Primitive(PrimitiveType.Cylinder, $"Cable {i}", cables, new Vector3(-2.33f, 1.55f + i * 0.13f, 0f), new Vector3(0.05f, length * 0.5f, 0.05f), GrayboxKit.HousingMaterial, Quaternion.Euler(90f, 0f, 0f));
            GrayboxKit.Primitive(PrimitiveType.Cube, "Bracket", cables, new Vector3(-2.33f, 1.62f, 0f), new Vector3(0.12f, 0.45f, 0.05f), GrayboxKit.MetalMaterial);
            // Контактный рельс сбоку от путей.
            GrayboxKit.Primitive(PrimitiveType.Cube, "Third Rail", cables, new Vector3(1.55f, -0.85f, 0f), new Vector3(0.08f, 0.1f, length), GrayboxKit.MetalMaterial);
        }

        /// <summary>Боковой проход в правой стене: тёмный проём с рамой и табличкой.</summary>
        static void BuildPassage(Transform root)
        {
            var d = GrayboxKit.Empty("Detail Passage", root, Vector3.zero).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Opening", d, new Vector3(2.39f, 0.25f, 0f), new Vector3(0.03f, 2.3f, 1.4f), VoidMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Frame Top", d, new Vector3(2.37f, 1.45f, 0f), new Vector3(0.08f, 0.12f, 1.65f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Frame Front", d, new Vector3(2.37f, 0.25f, 0.76f), new Vector3(0.08f, 2.4f, 0.12f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Frame Back", d, new Vector3(2.37f, 0.25f, -0.76f), new Vector3(0.08f, 2.4f, 0.12f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Step", d, new Vector3(2.2f, -0.95f, 0f), new Vector3(0.4f, 0.1f, 1.4f), GrayboxKit.ConcreteMaterial);
            GrayboxKit.Label("Sign", d, new Vector3(2.34f, 1.75f, 0f), Quaternion.Euler(0f, 90f, 0f), "СБОЙКА 14", 0.006f, new Color(0.85f, 0.85f, 0.7f));
            d.gameObject.SetActive(false);
        }

        /// <summary>Вентшахта в своде: чёрный колодец, решётка и тусклый свет сверху.</summary>
        static void BuildVent(Transform root)
        {
            var d = GrayboxKit.Empty("Detail Vent", root, Vector3.zero).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Shaft", d, new Vector3(0f, 3.89f, 0f), new Vector3(1.8f, 0.02f, 1.8f), VoidMaterial);
            for (var i = -3; i <= 3; i++)
                GrayboxKit.Primitive(PrimitiveType.Cube, $"Grille {i}", d, new Vector3(i * 0.25f, 3.86f, 0f), new Vector3(0.04f, 0.04f, 1.8f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Rim", d, new Vector3(0f, 3.85f, 0f), new Vector3(2f, 0.05f, 0.08f), GrayboxKit.MetalMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Fan", d, new Vector3(0f, 3.75f, 0f), new Vector3(1.2f, 0.02f, 1.2f), GrayboxKit.HousingMaterial);
            d.gameObject.SetActive(false);
        }

        /// <summary>Следы лаборатории: гермодверь с зелёным окном, предупреждения, трубы и банки с мутным свечением.</summary>
        static void BuildLab(Transform root)
        {
            var d = GrayboxKit.Empty("Detail Lab", root, Vector3.zero).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Door", d, new Vector3(-2.38f, 0.3f, 0f), new Vector3(0.06f, 2.3f, 1.3f), GrayboxKit.GateMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Window", d, new Vector3(-2.34f, 0.9f, 0f), new Vector3(0.02f, 0.35f, 0.35f), LabGlowMaterial);
            for (var i = 0; i < 6; i++)
                GrayboxKit.Primitive(PrimitiveType.Cube, $"Hazard {i}", d, new Vector3(-2.36f, -0.95f + i * 0.44f, 0.75f), new Vector3(0.04f, 0.22f, 0.12f), HazardMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Pipe A", d, new Vector3(-2.3f, 2.6f, 0f), new Vector3(0.12f, 3.04f, 0.12f), GrayboxKit.MetalMaterial, Quaternion.Euler(90f, 0f, 0f));
            GrayboxKit.Primitive(PrimitiveType.Cylinder, "Pipe B", d, new Vector3(-2.3f, 2.85f, 0f), new Vector3(0.08f, 3.04f, 0.08f), GrayboxKit.HousingMaterial, Quaternion.Euler(90f, 0f, 0f));
            for (var i = 0; i < 3; i++)
                GrayboxKit.Primitive(PrimitiveType.Cylinder, $"Jar {i}", d, new Vector3(-2.1f, -0.75f, -1.2f - i * 0.35f), new Vector3(0.22f, 0.22f, 0.22f), LabGlowMaterial);
            GrayboxKit.Label("Sign", d, new Vector3(-2.34f, 1.75f, 0f), Quaternion.Euler(0f, -90f, 0f), "ЛАБ-7  ДОСТУП ЗАПРЕЩЁН", 0.005f, new Color(1f, 0.35f, 0.25f));
            var lightGo = GrayboxKit.Empty("Lab Glow", d, new Vector3(-1.9f, 0.9f, 0f));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 4f;
            light.intensity = 1.5f;
            light.color = new Color(0.35f, 1f, 0.45f);
            light.shadows = LightShadows.None;
            d.gameObject.SetActive(false);
        }

        // ---------- Депо ----------

        static void DecorateDepot()
        {
            var depot = GameObject.Find("Depot (graybox)");
            if (depot == null)
            {
                Debug.LogWarning("[Setup] Депо не найдено, пропуск");
                return;
            }
            var old = depot.transform.Find(DecorName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var d = GrayboxKit.Empty(DecorName, depot.transform, Vector3.zero).transform;
            var random = new System.Random(15);

            // Сплошные блоки-«полки» Фазы 3 заменены стеллажами ниже.
            foreach (Transform child in depot.transform)
            {
                if (child.name.StartsWith("Shelf L"))
                    child.gameObject.SetActive(false);
            }

            // Осмотровая канава под поездом и жёлтые края безопасности.
            foreach (var x in new[] { -1.9f, 1.9f })
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Safety Edge", d, new Vector3(x, 0.01f, 3f), new Vector3(0.15f, 0.02f, 29f), HazardMaterial));

            // Стеллажи: стойки, три полки, ящики разного размера.
            for (var z = -10f; z <= 12f; z += 5.5f)
            {
                foreach (var post in new[] { -1.4f, 1.4f })
                    Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Rack Post", d, new Vector3(-3.4f, 1.4f, z + post), new Vector3(0.06f, 2.8f, 0.06f), GrayboxKit.MetalMaterial));
                for (var level = 0; level < 3; level++)
                {
                    var y = 0.35f + level * 0.95f;
                    Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Rack Shelf", d, new Vector3(-3.7f, y, z), new Vector3(0.7f, 0.04f, 2.9f), GrayboxKit.MetalMaterial));
                    for (var b = 0; b < 3; b++)
                    {
                        if (random.NextDouble() < 0.3)
                            continue;
                        var size = new Vector3(0.4f + (float)random.NextDouble() * 0.2f, 0.25f + (float)random.NextDouble() * 0.35f, 0.5f + (float)random.NextDouble() * 0.3f);
                        Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Box", d, new Vector3(-3.7f, y + 0.02f + size.y * 0.5f, z - 0.95f + b * 0.95f), size, b % 2 == 0 ? WoodMaterial : GrayboxKit.HousingMaterial));
                    }
                }
            }

            // Верстак, баллоны и бочки у правой стены.
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Workbench", d, new Vector3(3.8f, 0.85f, -6f), new Vector3(0.9f, 0.08f, 2.6f), WoodMaterial));
            foreach (var z in new[] { -7.2f, -4.8f })
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Bench Leg", d, new Vector3(3.8f, 0.42f, z), new Vector3(0.8f, 0.84f, 0.08f), GrayboxKit.MetalMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Toolbox", d, new Vector3(3.8f, 1.0f, -6.5f), new Vector3(0.35f, 0.22f, 0.6f), StationAccent(new Color(0.7f, 0.1f, 0.08f))));
            for (var i = 0; i < 4; i++)
                Static(GrayboxKit.Primitive(PrimitiveType.Cylinder, "Gas Cylinder", d, new Vector3(4.1f, 0.75f, 9f + i * 0.4f), new Vector3(0.3f, 0.75f, 0.3f), i % 2 == 0 ? GrayboxKit.GateMaterial : GrayboxKit.MetalMaterial));
            for (var i = 0; i < 3; i++)
                Static(GrayboxKit.Primitive(PrimitiveType.Cylinder, "Drum", d, new Vector3(3.6f - i * 0.1f, 0.45f, 13f + i * 0.7f), new Vector3(0.6f, 0.45f, 0.6f), HazardMaterial));

            // Кран-балка под крышей.
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Crane Beam", d, new Vector3(0f, 5.6f, -2f), new Vector3(8.8f, 0.35f, 0.3f), HazardMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Crane Hoist", d, new Vector3(-1.2f, 5.2f, -2f), new Vector3(0.5f, 0.5f, 0.5f), GrayboxKit.HousingMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cylinder, "Crane Chain", d, new Vector3(-1.2f, 4.3f, -2f), new Vector3(0.03f, 0.9f, 0.03f), GrayboxKit.MetalMaterial));

            // Надписи: над воротами и предупреждение о контактном рельсе.
            GrayboxKit.Label("Gate Sign", d, new Vector3(0f, 5.5f, 17.75f), Quaternion.identity, "ВЫЕЗД НА ЛИНИЮ", 0.02f, new Color(0.95f, 0.8f, 0.3f));
            GrayboxKit.Label("Warning", d, new Vector3(4.33f, 2.2f, 4f), Quaternion.Euler(0f, 90f, 0f), "ОСТОРОЖНО!\nКОНТАКТНЫЙ РЕЛЬС\n825 В", 0.012f, new Color(1f, 0.3f, 0.2f));
            GrayboxKit.Label("Depot Name", d, new Vector3(-4.33f, 3.8f, 2f), Quaternion.Euler(0f, -90f, 0f), "ЭЛЕКТРОДЕПО", 0.03f, new Color(0.8f, 0.8f, 0.75f));
        }

        // ---------- Станции ----------

        static void DecorateStation(StationController station)
        {
            var config = station.Config;
            if (config == null)
                return;
            var t = station.transform;
            var old = t.Find(DecorName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var d = GrayboxKit.Empty(DecorName, t, Vector3.zero).transform;

            var s = config.platformSide == DoorSide.Right ? 1f : -1f;
            var length = config.platformLength;
            var hallStart = -length - 6f;
            var hallEnd = config.overrunAllowance + 6f;
            var hallCenter = (hallStart + hallEnd) * 0.5f;
            var hallLength = hallEnd - hallStart;
            var trackWallFace = -s * 2.4f;
            var farWallFace = s * (PlatformEdge + PlatformWidth + 0.1f);
            var accent = GrayboxKit.AccentMaterial(config.order, config.accentColor);

            // Отделка стен по модулю: мрамор (0), плитка (1), гранит (2).
            var wallMaterial = config.moduleVariant switch
            {
                1 => TileMaterial,
                2 => GrayboxKit.GraniteMaterial,
                _ => GrayboxKit.MarbleMaterial
            };
            var wall = GrayboxKit.Material(wallMaterial);
            foreach (var name in new[] { "Wall Track Side", "Wall Platform Side" })
            {
                var part = t.Find(name);
                if (part != null)
                    part.GetComponent<MeshRenderer>().sharedMaterial = wall;
            }

            // Фриз фирменного цвета и тёмный цоколь на обеих стенах.
            foreach (var face in new[] { trackWallFace, farWallFace })
            {
                var inward = -Mathf.Sign(face) * 0.02f;
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Frieze", d, new Vector3(face + inward, 3.6f, hallCenter), new Vector3(0.03f, 0.25f, hallLength), accent));
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Dado", d, new Vector3(face + inward, face == trackWallFace ? -0.3f : 0.4f, hallCenter), new Vector3(0.03f, 0.8f, hallLength), GrayboxKit.HousingMaterial));
            }

            switch (config.moduleVariant)
            {
                case 1:
                    // Плитка: швы сеткой на путевой стене.
                    for (var y = 0.6f; y < 3.4f; y += 0.45f)
                        Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Tile Joint", d, new Vector3(trackWallFace + s * 0.015f, y, hallCenter), new Vector3(0.01f, 0.015f, hallLength), GrayboxKit.ConcreteMaterial));
                    break;
                case 2:
                    // Гранит: бронзовые светильники-бра на дальней стене.
                    for (var z = -length + 4f; z < 2f; z += 8f)
                        Static(GrayboxKit.Primitive(PrimitiveType.Cylinder, "Sconce", d, new Vector3(farWallFace - s * 0.1f, 2.9f, z), new Vector3(0.18f, 0.25f, 0.18f), BronzeMaterial));
                    break;
                default:
                    // Мрамор: ниши-панно с подсветкой между колоннами.
                    for (var z = -length + 10f; z < 2f; z += 16f)
                        Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Panel", d, new Vector3(farWallFace - s * 0.03f, 2.2f, z), new Vector3(0.03f, 1.6f, 3f), accent));
                    break;
            }

            // Скамейки посередине платформы.
            var benchX = s * (PlatformEdge + PlatformWidth * 0.62f);
            for (var z = -length + 14f; z < -4f; z += 16f)
            {
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Bench Seat", d, new Vector3(benchX, 0.45f, z), new Vector3(0.5f, 0.08f, 2.4f), WoodMaterial));
                foreach (var dz in new[] { -1f, 1f })
                    Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Bench Leg", d, new Vector3(benchX, 0.22f, z + dz), new Vector3(0.45f, 0.44f, 0.08f), BronzeMaterial));
            }

            if (config.isFinal)
            {
                // Финал читается издалека: большое панно и надпись «КОНЕЧНАЯ».
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Final Mosaic", d, new Vector3(trackWallFace + s * 0.03f, 2.2f, -length * 0.5f), new Vector3(0.03f, 2.2f, 12f), accent));
                GrayboxKit.Label("Final Sign", d, new Vector3(trackWallFace + s * 0.06f, 2.2f, -length * 0.5f), Quaternion.Euler(0f, -90f * s, 0f), "КОНЕЧНАЯ", 0.06f, Color.white);
            }
        }

        static string StationAccent(Color color) => GrayboxKit.AccentMaterial(99, color);

        static void Static(GameObject go)
        {
            go.isStatic = true;
        }
    }
}
