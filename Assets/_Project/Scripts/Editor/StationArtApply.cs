using System.Collections.Generic;
using System.Linq;
using LastTrain.Core;
using LastTrain.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Заменяет черновую геометрию станции моделью из Blender (ArtSource/Blender/station_*.py → FBX).
    /// Секции по 6 м раскладываются по длине зала, торцы закрываются стенами с порталом тоннеля.
    /// Логика станции (StationController, знак «СТОП», свет, таблички) не трогается. Повторный запуск безопасен.
    /// </summary>
    public static class StationArtApply
    {
        const string ArtRootName = "Art (Blender)";
        const float Section = 6f;

        // Габариты модели «Бульвара Рокоссовского» в локальных координатах станции (см. скрипт Blender).
        const float FarWall = -15.3f;
        const float TunnelHalfWidth = 2.4f;
        const float TunnelHeight = 3.9f;
        const float HallTop = 4.4f;
        const float HallBottom = -1.3f;

        static readonly string[] GrayboxParts =
        {
            "Platform", "Edge Stripe", "Track Bed", "Wall Track Side", "Wall Platform Side", "Ceiling",
            "Hall End Side", "Hall End Top", "Column", "Pylon", "Ceiling Lamp", "Decor (Phase 15)",
            "Name Platform Wall", "Name Platform Wall Plate", "Name Track Wall Plate"
        };

        static readonly Dictionary<string, (Color color, float metallic, float smoothness, Color? emission)> Materials = new()
        {
            { "M_BR_Marble", (new Color(0.86f, 0.85f, 0.80f), 0f, 0.65f, null) },
            { "M_BR_FloorGranite", (new Color(0.55f, 0.50f, 0.42f), 0f, 0.65f, null) },
            { "M_BR_DarkGranite", (new Color(0.22f, 0.22f, 0.23f), 0f, 0.5f, null) },
            { "M_BR_EdgeLine", (new Color(0.9f, 0.88f, 0.82f), 0f, 0.6f, null) },
            { "M_BR_CorrugatedGold", (new Color(0.62f, 0.55f, 0.24f), 0.85f, 0.55f, null) },
            { "M_BR_CeilingPanel", (new Color(0.88f, 0.86f, 0.80f), 0.3f, 0.4f, new Color(0.35f, 0.34f, 0.31f)) },
            { "M_BR_CeilingRibbed", (new Color(0.36f, 0.36f, 0.37f), 0.6f, 0.6f, null) },
            { "M_BR_Beam", (new Color(0.10f, 0.10f, 0.11f), 0.2f, 0.7f, null) },
            { "M_BR_Lamp", (Color.white, 0f, 0.5f, new Color(2.4f, 2.35f, 2.2f)) },
            { "M_BR_SignBrown", (new Color(0.20f, 0.13f, 0.09f), 0f, 0.6f, null) },
            { "M_BR_TrackBed", (new Color(0.12f, 0.11f, 0.10f), 0f, 0.1f, null) },
            { "M_BR_Rail", (new Color(0.45f, 0.45f, 0.47f), 0.9f, 0.5f, null) },
        };

        const string ModelPath = ProjectPaths.Root + "/Art/Stations/BulvarRokossovskogo/BulvarRokossovskogo.fbx";
        const string MaterialFolder = ProjectPaths.Root + "/Art/Stations/BulvarRokossovskogo";
        static readonly Color SignTextColor = new(0.96f, 0.78f, 0.2f);
        const float SignTextX = 2.28f;
        const float BarCenterY = 2.6f;
        const float SignCharacterSize = 0.05f;

        [MenuItem("Last Train/Art/Apply Bulvar Rokossovskogo Model")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            RemapMaterials();
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var station = Object.FindObjectsByType<StationController>(FindObjectsSortMode.None).FirstOrDefault(s => s.Config != null && s.Config.order == 1);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (station == null || model == null)
            {
                Debug.LogError("[Art] Не найдена станция №1 или модель " + ModelPath);
                return;
            }

            Apply(station, model);
            var stationSo = new SerializedObject(station);
            stationSo.FindProperty("upperCaseSigns").boolValue = true;
            stationSo.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Art] {station.DisplayName}: черновая геометрия заменена моделью из Blender");
        }

        /// <summary>Материалы FBX заменяются URP-материалами проекта с теми же именами.</summary>
        static void RemapMaterials()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            foreach (var (name, spec) in Materials)
            {
                var path = $"{MaterialFolder}/{name}.mat";
                GrayboxKit.GetOrCreateMaterial(path, spec.color, spec.metallic, spec.smoothness, spec.emission.HasValue, spec.emission);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), AssetDatabase.LoadAssetAtPath<Material>(path));
            }
            importer.SaveAndReimport();
        }

        static void Apply(StationController station, GameObject model)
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
                Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(ArtRootName).transform;
            root.SetParent(t, false);

            // Зал как в Phase5RouteBuilder: от начала платформы с запасом до зоны переката.
            var hallStart = -config.platformLength - 6f;
            var hallEnd = config.overrunAllowance + 6f;
            var sections = Mathf.CeilToInt((hallEnd - hallStart) / Section);
            var sectionPrefab = model;
            for (var i = 0; i < sections; i++)
            {
                var section = (GameObject)PrefabUtility.InstantiatePrefab(sectionPrefab, root);
                section.name = $"Section {i:00}";
                section.transform.localPosition = new Vector3(0f, 0f, hallStart + i * Section);
                section.transform.localRotation = Quaternion.identity;
                // Брус под название нужен только там, где висят таблички.
                var bar = section.transform.Find("BR_NameBar");
                if (bar != null)
                    bar.gameObject.SetActive(false);
                foreach (var renderer in section.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(section, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            var hallLength = sections * Section;
            BuildEndWall(root, hallStart);
            BuildEndWall(root, hallStart + hallLength);

            // Таблички: брус из модели за каждой надписью на путевой стене, буквы жёлтые, как на станции.
            foreach (Transform child in t)
            {
                if (child.name != "Name Track Wall")
                    continue;
                var text = child.GetComponent<TextMesh>();
                if (text != null)
                {
                    text.color = SignTextColor;
                    text.text = station.DisplayName.ToUpperInvariant();
                    // Крупные буквы на всю высоту бруса, как на станции.
                    text.characterSize = SignCharacterSize;
                }
                // Текст перед лицевой стороной бруса (брус: x 2.31…2.34 от оси пути), иначе брус и гофр его закрывают.
                child.localPosition = new Vector3(SignTextX, BarCenterY, child.localPosition.z);
                var barSource = model.transform.Find("BR_NameBar");
                if (barSource == null)
                    continue;
                var bar = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                bar.name = "Name Bar";
                foreach (Transform part in bar.transform)
                    part.gameObject.SetActive(part.name == "BR_NameBar");
                // Брус в модели стоит посередине секции (z = 3): сдвигаем к надписи.
                bar.transform.localPosition = new Vector3(0f, 0f, child.localPosition.z - Section * 0.5f);
            }
        }

        static void BuildEndWall(Transform root, float z)
        {
            var material = GrayboxKit.Material($"{MaterialFolder}/M_BR_DarkGranite.mat");
            var path = AssetDatabase.GetAssetPath(material);
            var height = HallTop - HallBottom;
            Wall(root, "End Wall Side", new Vector3((FarWall - TunnelHalfWidth) * 0.5f, (HallTop + HallBottom) * 0.5f, z), new Vector3(Mathf.Abs(FarWall + TunnelHalfWidth), height, 0.4f), path);
            Wall(root, "End Wall Top", new Vector3(0f, (TunnelHeight + HallTop) * 0.5f, z), new Vector3(TunnelHalfWidth * 2f + 0.6f, HallTop - TunnelHeight, 0.4f), path);
        }

        static void Wall(Transform root, string name, Vector3 position, Vector3 size, string materialPath)
        {
            var go = GrayboxKit.Primitive(PrimitiveType.Cube, name, root, position, size, materialPath);
            go.isStatic = true;
        }
    }
}
