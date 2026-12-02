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
            public string normal;
            public float normalStrength;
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

        // Экраны лежат на наклонной панели пульта (ArtSource/Blender/cab_console.py): центр на высоте 0.945 и глубине 0.825, наклон 40°.
        static Vector3 ScreenPoint(float x, float along) => new(x, 0.945f + 0.766f * along + 0.643f * 0.012f, 0.825f + 0.643f * along - 0.766f * 0.012f);
        static readonly Quaternion ScreenTilt = Quaternion.Euler(40f, 0f, 0f);
        const float LeftScreenX = -0.35f;
        const float CenterScreenX = 0f;
        const float RightScreenX = 0.35f;
        const float ScreenTextInset = 0.135f;

        /// <summary>Текст центрального и правого экранов: отступ от центра экрана и высоты строк на центральном.</summary>
        public static void PlaceScreenText(Transform cab, float centerInset, float rightInset, float stationAlong, float passengersAlong, float hintAlong)
        {
            var station = cab.Find("Station Display");
            if (station != null)
                station.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - centerInset, stationAlong), ScreenTilt);
            var passengers = cab.Find("Passenger Display");
            if (passengers != null)
                passengers.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - centerInset, passengersAlong), ScreenTilt);
            var hint = cab.Find("Hint Display");
            if (hint != null)
                hint.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - centerInset, hintAlong), ScreenTilt);
            var status = cab.Find("Status Screen");
            if (status != null)
                status.SetLocalPositionAndRotation(ScreenPoint(RightScreenX - rightInset, 0f), ScreenTilt);
            var menu = cab.Find("Screen Menu");
            if (menu != null)
                menu.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - centerInset, 0f), ScreenTilt);
        }

        static readonly string[] CabHidden =
        {
            "Shell/Dash", "Shell/Seat", "Throttle Pedestal/Body", "Debug Readout", "Roof Threat Panel",
            "Station Display/Lamp_BrakeHint", "Main Instruments/Backplate",
            "Tools Console/Lamp_Charge1", "Tools Console/Lamp_Charge2", "Tools Console/Lamp_Charge3", "Tools Console/Battery Label",
            "Tools Console/Air Gauge", "Tools Console/Air Label",
            "Door Console/Lamp_DoorsLeft", "Door Console/Lamp_DoorsRight", "Door Console/DOORS L Label", "Door Console/DOORS R Label",
            "Throttle Pedestal/Notch E", "Throttle Pedestal/Notch B3", "Throttle Pedestal/Notch B2", "Throttle Pedestal/Notch B1",
            "Throttle Pedestal/Notch N", "Throttle Pedestal/Notch 1", "Throttle Pedestal/Notch 2", "Throttle Pedestal/Notch 3"
        };

        /// <summary>
        /// Кабина в стиле поезда «Москва»: модель пульта из cab_console.py, кнопки и рукоятка на столе,
        /// вся информация на трёх экранах. Логика приборов не меняется, переставляются только их объекты.
        /// </summary>
        [MenuItem("Last Train/Art/Apply Cab Console")]
        public static void ApplyCab()
        {
            const string folder = ProjectPaths.Root + "/Art/Cab";
            var spec = JsonUtility.FromJson<StationSpec>(File.ReadAllText(folder + "/console.json"));
            PrepareModel(folder, spec);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + spec.fbx);

            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var cab = root.transform;
                var old = cab.Find("Console Art");
                if (old != null)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var art = (GameObject)PrefabUtility.InstantiatePrefab(model, cab);
                art.name = "Console Art";
                art.transform.localPosition = Vector3.zero;
                art.transform.localRotation = model.transform.localRotation;

                foreach (var path in CabHidden)
                {
                    var part = cab.Find(path);
                    if (part != null)
                        part.gameObject.SetActive(false);
                }
                foreach (Transform child in cab)
                {
                    if (child.name == "Stand")
                        child.gameObject.SetActive(false);
                }

                // Органы управления на столе, в зоне досягаемости рук.
                Place(cab, "Throttle Pedestal", new Vector3(-0.34f, 0f, 0.46f), Quaternion.identity);
                FaceDriver(cab, "Startup Console", 0.04f, 0.42f, 0f, ConsoleElevation);
                FaceDriver(cab, "Tools Console", 0.49f, 0.475f, SideConsoleYaw, ConsoleElevation, 0.08f);
                FaceDriver(cab, "Door Console", 0.39f, 0.33f, SideConsoleYaw, FrontTierElevation);
                FaceDriver(cab, "Informant Panel", -0.52f, 0.28f, -SideConsoleYaw, FrontTierElevation);
                var guardRing = cab.Find("Tools Console/Button_shock/Guard Ring");
                if (guardRing != null)
                {
                    guardRing.localPosition = new Vector3(0f, -0.0125f, 0f);
                    guardRing.localScale = new Vector3(0.1f, 0.002f, 0.1f);
                }
                var shockLabel = cab.Find("Tools Console/Button_shock/Label");
                if (shockLabel != null)
                    shockLabel.localPosition = new Vector3(shockLabel.localPosition.x, shockLabel.localPosition.y, -0.058f);
                TranslateLabels(cab);

                // Левый экран: скорость, ступень, прочность, лампа «ПУТИ».
                Place(cab, "Main Instruments", ScreenPoint(LeftScreenX, 0f), ScreenTilt);

                // Центральный экран: станция, пассажиры, шаги запуска.
                var stationText = cab.Find("Station Display/Text");
                var stationRoot = cab.Find("Station Display");
                stationRoot.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - ScreenTextInset, 0.04f), ScreenTilt);
                stationText.localPosition = Vector3.zero;
                ScreenText(stationText.GetComponent<TextMesh>(), 0.0021f, new Color(0.6f, 0.95f, 1f));
                var passengers = cab.Find("Passenger Display");
                passengers.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - ScreenTextInset, -0.03f), ScreenTilt);
                foreach (var text in passengers.GetComponentsInChildren<TextMesh>(true))
                    ScreenText(text, 0.0021f, new Color(0.6f, 1f, 0.7f));
                var hint = cab.Find("Startup Console/Hint Display") ?? cab.Find("Hint Display");
                if (hint != null)
                {
                    hint.SetParent(cab, false);
                    hint.SetLocalPositionAndRotation(ScreenPoint(CenterScreenX - ScreenTextInset, -0.068f), ScreenTilt);
                    ScreenText(hint.GetComponent<TextMesh>(), 0.0019f, new Color(1f, 0.85f, 0.4f));
                }

                // Правый экран: заряды, воздух, двери, крыша.
                var oldStatus = cab.Find("Status Screen");
                if (oldStatus != null)
                    UnityEngine.Object.DestroyImmediate(oldStatus.gameObject);
                var status = GrayboxKit.Label("Status Screen", cab, ScreenPoint(RightScreenX - ScreenTextInset, 0f), ScreenTilt, "РАЗРЯД", 0.003f, new Color(0.6f, 1f, 0.7f));
                ScreenText(status, 0.003f, new Color(0.6f, 1f, 0.7f));
                status.lineSpacing = 1.25f;
                var screen = status.gameObject.AddComponent<LastTrain.Cockpit.CabStatusScreen>();
                var so = new SerializedObject(screen);
                so.FindProperty("label").objectReferenceValue = status;
                so.FindProperty("shock").objectReferenceValue = root.GetComponentInChildren<LastTrain.Tools.ShockSystem>(true);
                so.FindProperty("horn").objectReferenceValue = root.GetComponentInChildren<LastTrain.Tools.HornSystem>(true);
                so.FindProperty("doors").objectReferenceValue = root.GetComponentInChildren<LastTrain.Train.TrainDoors>(true);
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Art] Кабина: пульт и экраны поставлены");
        }

        const float DeskHeight = 0.735f;
        const float ConsoleElevation = 40f;
        const float FrontTierElevation = 65f;
        const float SideConsoleYaw = 35f;

        /// <summary>
        /// Пульт к машинисту: боковые повёрнуты на один угол, поэтому края идут ровно, а не вразнобой.
        /// Передний ярус лежит почти плоско, чтобы не заслонять задний.
        /// Ближний край касается стола, под плитой — основание, чтобы пульт не висел в воздухе.
        /// </summary>
        static void FaceDriver(Transform cab, string name, float x, float z, float yaw, float elevation, float raise = 0f)
        {
            var part = cab.Find(name);
            if (part == null)
            {
                Debug.LogWarning("[Art] В кабине нет " + name);
                return;
            }
            var slab = part.Find("Slab");
            var depth = slab != null ? slab.localScale.z : 0.2f;
            var rotation = Quaternion.Euler(elevation - 90f, yaw, 0f);
            var normal = rotation * Vector3.up;
            var lift = raise + 0.012f + depth * 0.5f * Mathf.Sqrt(1f - normal.y * normal.y);
            part.SetLocalPositionAndRotation(new Vector3(x, DeskHeight + lift, z), rotation);

            var oldBase = part.Find("Base");
            if (oldBase != null)
                UnityEngine.Object.DestroyImmediate(oldBase.gameObject);
            if (slab != null)
            {
                // Длина основания: от плиты вдоль её нормали до стола под дальним, самым высоким краем.
                var length = (lift + depth * 0.5f * Mathf.Sqrt(1f - normal.y * normal.y)) / normal.y + 0.02f;
                GrayboxKit.Primitive(PrimitiveType.Cube, "Base", part, slab.localPosition + new Vector3(0f, -0.01f - length * 0.5f, 0f), new Vector3(slab.localScale.x, length, slab.localScale.z), GrayboxKit.HousingMaterial);
            }
        }

        static readonly System.Collections.Generic.Dictionary<string, string> LabelTranslations = new()
        {
            { "MAIN POWER", "ПИТАНИЕ" },
            { "CONTROL CIRCUITS", "ЦЕПИ\nУПРАВЛЕНИЯ" },
            { "BRAKE REL READY", "ТОРМОЗ\nГОТОВ" },
            { "READY", "ГОТОВ" },
            { "TRACTION", "ТЯГА" },
            { "DEADMAN", "БДИТЕЛЬНОСТЬ" },
            { "SHOCK", "РАЗРЯД" },
            { "HORN (HOLD)", "ГУДОК" },
            { "INFORM", "ИНФОРМАТОР" },
            { "OPEN L", "ОТКР. Л" },
            { "CLOSE L", "ЗАКР. Л" },
            { "OPEN R", "ОТКР. П" },
            { "CLOSE R", "ЗАКР. П" },
            { "DOORS L", "ДВЕРИ Л" },
            { "DOORS R", "ДВЕРИ П" },
            { "BATTERY", "БАТАРЕЯ" },
            { "AIR", "ВОЗДУХ" },
            { "TAIL", "ХВОСТ" },
            { "MID", "СЕРЕДИНА" },
            { "CAB", "КАБИНА" },
        };

        static readonly string[] StartupTitles = { "ПИТАНИЕ", "ЦЕПИ УПРАВЛЕНИЯ", "ТОРМОЗ ГОТОВ" };

        /// <summary>Русские надписи кнопок и шагов запуска. Сравнение без учёта переносов строк в старых подписях.</summary>
        static void TranslateLabels(Transform cab)
        {
            foreach (var text in cab.GetComponentsInChildren<TextMesh>(true))
            {
                if (LabelTranslations.TryGetValue(text.text.Replace('\n', ' ').Trim(), out var russian))
                    text.text = russian;
            }
            var startup = cab.GetComponentInChildren<LastTrain.Cockpit.StartupSequenceController>(true);
            if (startup == null)
                return;
            var so = new SerializedObject(startup);
            var steps = so.FindProperty("steps");
            for (var i = 0; i < steps.arraySize && i < StartupTitles.Length; i++)
                steps.GetArrayElementAtIndex(i).FindPropertyRelative("title").stringValue = StartupTitles[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Place(Transform cab, string name, Vector3 position, Quaternion rotation)
        {
            var part = cab.Find(name);
            if (part != null)
                part.SetLocalPositionAndRotation(position, rotation);
            else
                Debug.LogWarning("[Art] В кабине нет " + name);
        }

        static void ScreenText(TextMesh text, float size, Color color)
        {
            if (text == null)
                return;
            text.characterSize = size;
            text.color = color;
            text.anchor = TextAnchor.MiddleLeft;
            text.alignment = TextAlignment.Left;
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
        static readonly string[] HandGraybox = { "Palm", "Knuckles", "Thumb", "Index Finger", "Cuff", "Poke Tip/Tip" };

        /// <summary>Руки в перчатках из ArtSource/Blender/driver_hands.py вместо кубиков: поза «палец» и кулак при захвате.</summary>
        [MenuItem("Last Train/Art/Apply Driver Hands")]
        public static void ApplyHands()
        {
            const string folder = ProjectPaths.Root + "/Art/Hands";
            var spec = JsonUtility.FromJson<StationSpec>(File.ReadAllText(folder + "/hands.json"));
            PrepareModel(folder, spec);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + spec.fbx);
            const string rigPath = ProjectPaths.Prefabs + "/XR Rig (Seated).prefab";
            var root = PrefabUtility.LoadPrefabContents(rigPath);
            try
            {
                foreach (var hand in root.GetComponentsInChildren<LastTrain.XR.HandController>(true))
                {
                    var visual = hand.transform.Find("Hand Visual");
                    foreach (var name in HandGraybox)
                    {
                        var part = visual.Find(name);
                        var renderer = part != null ? part.GetComponent<Renderer>() : null;
                        if (renderer != null)
                            renderer.enabled = false;
                    }
                    var old = visual.Find("Hand Art");
                    if (old != null)
                        UnityEngine.Object.DestroyImmediate(old.gameObject);
                    var art = (GameObject)PrefabUtility.InstantiatePrefab(model, visual);
                    PrefabUtility.UnpackPrefabInstance(art, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    art.name = "Hand Art";
                    art.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var prefix = hand.Side == LastTrain.XR.HandSide.Left ? "HandLeft_" : "HandRight_";
                    for (var i = art.transform.childCount - 1; i >= 0; i--)
                    {
                        var child = art.transform.GetChild(i);
                        if (!child.name.StartsWith(prefix, StringComparison.Ordinal))
                            UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                    foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var point = art.transform.Find(prefix + "Point");
                    var fist = art.transform.Find(prefix + "Fist");
                    fist.gameObject.SetActive(false);
                    var pose = visual.GetComponent<LastTrain.XR.HandPose>() ?? visual.gameObject.AddComponent<LastTrain.XR.HandPose>();
                    var so = new SerializedObject(pose);
                    so.FindProperty("hand").objectReferenceValue = hand;
                    so.FindProperty("point").objectReferenceValue = point.gameObject;
                    so.FindProperty("fist").objectReferenceValue = fist.gameObject;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, rigPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Art] Руки машиниста в перчатках поставлены на контроллеры");
        }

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
                if (!string.IsNullOrEmpty(m.normal))
                {
                    var normalPath = $"{folder}/{m.normal}";
                    var textureImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                    if (textureImporter != null && textureImporter.textureType != TextureImporterType.NormalMap)
                    {
                        textureImporter.textureType = TextureImporterType.NormalMap;
                        textureImporter.SaveAndReimport();
                    }
                    material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                    material.SetFloat("_BumpScale", m.normalStrength > 0f ? m.normalStrength : .35f);
                    material.EnableKeyword("_NORMALMAP");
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
