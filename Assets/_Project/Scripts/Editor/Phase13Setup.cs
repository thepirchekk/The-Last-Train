using LastTrain.Core;
using LastTrain.DebugTools;
using LastTrain.Menu;
using LastTrain.XR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 13 RoadMap: главное меню Play / Settings / Quit с лучом контроллера, MainMixer (Master, SFX, Music)
    /// и маршрутизация всех источников звука в группы. Повторный запуск безопасен.
    /// </summary>
    public static class Phase13Setup
    {
        const string RayMaterialPath = ProjectPaths.Materials + "/M_MenuRay.mat";
        const string MenuRootName = "Main Menu";

        static readonly Color TitleColor = new(0.95f, 0.3f, 0.2f);
        static readonly Color TextColor = new(0.9f, 0.9f, 0.85f);
        static readonly Color DimColor = new(0.6f, 0.6f, 0.58f);

        [MenuItem("Last Train/Setup/Phase 13 — Main Menu & Settings")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PlaceholderAudio.CreateAll();
            var mixer = AudioMixerFactory.GetOrCreate();
            if (mixer == null)
            {
                Debug.LogError("[Setup] Не удалось создать MainMixer");
                return;
            }
            RoutePrefabs(mixer);
            SetupMainMenu();
            SetupMetro();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Фаза 13 готова: меню с лучом контроллера (или мышью), громкости Master/SFX/Music в MainMixer.");
        }

        // ---------- Звук ----------

        /// <summary>Всё, что не музыка, идёт в SFX. Уже назначенные группы не трогаем.</summary>
        static int Route(GameObject root, AudioMixer mixer)
        {
            var sfx = AudioMixerFactory.Group(mixer, "SFX");
            var changed = 0;
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.outputAudioMixerGroup != null)
                    continue;
                source.outputAudioMixerGroup = sfx;
                changed++;
            }
            return changed;
        }

        static void RoutePrefabs(AudioMixer mixer)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { ProjectPaths.Prefabs }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // Повторная загрузка: ассет микшера мог выгрузиться вместе с прошлым содержимым префаба.
                    mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerFactory.MixerPath);
                    if (Route(root, mixer) > 0)
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        static AudioVolumeApplier EnsureVolumeApplier(AudioMixer mixer)
        {
            var applier = Object.FindAnyObjectByType<AudioVolumeApplier>();
            if (applier == null)
                applier = new GameObject("Audio Settings").AddComponent<AudioVolumeApplier>();
            var so = new SerializedObject(applier);
            so.FindProperty("mixer").objectReferenceValue = mixer;
            so.ApplyModifiedPropertiesWithoutUndo();
            return applier;
        }

        // ---------- Метро ----------

        static void SetupMetro()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerFactory.MixerPath);
            EnsureVolumeApplier(mixer);
            foreach (var root in scene.GetRootGameObjects())
                Route(root, mixer);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ---------- Меню ----------

        static void SetupMainMenu()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.MainMenu));
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerFactory.MixerPath);

            // Временная навигация Фазы 1 больше не нужна: в меню есть настоящие кнопки.
            var navigator = Object.FindAnyObjectByType<DebugSceneNavigator>(FindObjectsInactive.Include);
            if (navigator != null)
                navigator.gameObject.SetActive(false);

            var existing = GameObject.Find(MenuRootName);
            if (existing != null)
                Object.DestroyImmediate(existing);
            BuildMenu(mixer);

            EnsureVolumeApplier(mixer);
            SetupPointers();
            foreach (var root in scene.GetRootGameObjects())
                Route(root, mixer);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void BuildMenu(AudioMixer mixer)
        {
            var root = GrayboxKit.Empty(MenuRootName, null, new Vector3(0f, 1.15f, 1.6f)).transform;

            var click = root.gameObject.AddComponent<AudioSource>();
            click.playOnAwake = false;
            click.spatialBlend = 0f;
            click.clip = PlaceholderAudio.Load(PlaceholderAudio.ButtonPress);
            click.outputAudioMixerGroup = AudioMixerFactory.Group(mixer, "SFX");

            var musicGo = GrayboxKit.Empty("Menu Music", root, Vector3.zero);
            var music = musicGo.AddComponent<AudioSource>();
            music.clip = PlaceholderAudio.Load(PlaceholderAudio.MenuMusic);
            music.loop = true;
            music.playOnAwake = true;
            music.spatialBlend = 0f;
            music.volume = 0.6f;
            music.outputAudioMixerGroup = AudioMixerFactory.Group(mixer, "Music");

            GrayboxKit.Primitive(PrimitiveType.Cube, "Backdrop", root, new Vector3(0f, 0f, 0.03f), new Vector3(1.1f, 0.95f, 0.02f), GrayboxKit.PanelMaterial);

            // Главная панель
            var main = GrayboxKit.Empty("Main Panel", root, Vector3.zero).transform;
            GrayboxKit.Label("Title", main, new Vector3(0f, 0.33f, 0f), Quaternion.identity, "ПОСЛЕДНИЙ РЕЙС", 0.009f, TitleColor);
            GrayboxKit.Label("Subtitle", main, new Vector3(0f, 0.255f, 0f), Quaternion.identity, "Moscow Underground Horror", 0.0035f, DimColor);
            var play = Button(main, "Play", "ИГРАТЬ", new Vector3(0f, 0.12f, 0f), new Vector2(0.42f, 0.1f), click);
            var settings = Button(main, "Settings", "НАСТРОЙКИ", new Vector3(0f, -0.005f, 0f), new Vector2(0.42f, 0.1f), click);
            var quit = Button(main, "Quit", "ВЫХОД", new Vector3(0f, -0.13f, 0f), new Vector2(0.42f, 0.1f), click);
            var record = GrayboxKit.Label("Record", main, new Vector3(0f, -0.3f, 0f), Quaternion.identity, "РЕКОРДА ПОКА НЕТ", 0.003f, DimColor);

            // Настройки
            var settingsPanel = GrayboxKit.Empty("Settings Panel", root, Vector3.zero).transform;
            GrayboxKit.Label("Title", settingsPanel, new Vector3(0f, 0.33f, 0f), Quaternion.identity, "НАСТРОЙКИ", 0.007f, TitleColor);
            VolumeRowFor(settingsPanel, VolumeRow.Channel.Master, "ОБЩАЯ ГРОМКОСТЬ", 0.17f, click);
            VolumeRowFor(settingsPanel, VolumeRow.Channel.Sfx, "ЭФФЕКТЫ", 0.04f, click);
            VolumeRowFor(settingsPanel, VolumeRow.Channel.Music, "МУЗЫКА", -0.09f, click);
            var back = Button(settingsPanel, "Back", "НАЗАД", new Vector3(0f, -0.27f, 0f), new Vector2(0.3f, 0.09f), click);
            settingsPanel.gameObject.SetActive(false);

            var controller = root.gameObject.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("mainPanel").objectReferenceValue = main.gameObject;
            so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel.gameObject;
            so.FindProperty("playButton").objectReferenceValue = play;
            so.FindProperty("settingsButton").objectReferenceValue = settings;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.FindProperty("backButton").objectReferenceValue = back;
            so.FindProperty("recordLabel").objectReferenceValue = record;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void VolumeRowFor(Transform panel, VolumeRow.Channel channel, string caption, float y, AudioSource click)
        {
            var row = GrayboxKit.Empty($"Volume {channel}", panel, new Vector3(0f, y, 0f)).transform;
            var label = GrayboxKit.Label("Caption", row, new Vector3(-0.42f, 0f, 0f), Quaternion.identity, caption, 0.0035f, TextColor);
            label.anchor = TextAnchor.MiddleLeft;
            label.alignment = TextAlignment.Left;
            var minus = Button(row, "Minus", "−", new Vector3(0.08f, 0f, 0f), new Vector2(0.09f, 0.09f), click);
            var value = GrayboxKit.Label("Value", row, new Vector3(0.22f, 0f, 0f), Quaternion.identity, "100%", 0.0045f, TextColor);
            var plus = Button(row, "Plus", "+", new Vector3(0.36f, 0f, 0f), new Vector2(0.09f, 0.09f), click);

            var component = row.gameObject.AddComponent<VolumeRow>();
            var so = new SerializedObject(component);
            so.FindProperty("channel").enumValueIndex = (int)channel;
            so.FindProperty("minus").objectReferenceValue = minus;
            so.FindProperty("plus").objectReferenceValue = plus;
            so.FindProperty("valueLabel").objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static MenuButton Button(Transform parent, string name, string text, Vector3 position, Vector2 size, AudioSource click)
        {
            var root = GrayboxKit.Empty($"Button {name}", parent, position);
            root.layer = LayerMask.NameToLayer("Interactable");
            var plate = GrayboxKit.Primitive(PrimitiveType.Cube, "Plate", root.transform, Vector3.zero, new Vector3(size.x, size.y, 0.02f), GrayboxKit.HousingMaterial);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, size.y, 0.03f);
            var label = GrayboxKit.Label("Label", root.transform, new Vector3(0f, 0f, -0.012f), Quaternion.identity, text, 0.0045f, TextColor);

            var button = root.AddComponent<MenuButton>();
            var so = new SerializedObject(button);
            so.FindProperty("background").objectReferenceValue = plate.GetComponent<MeshRenderer>();
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("clickSound").objectReferenceValue = click;
            so.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        // ---------- Указатели ----------

        internal static void SetupPointers()
        {
            var mask = 1 << LayerMask.NameToLayer("Interactable");
            var rayMaterial = GetOrCreateRayMaterial();
            foreach (var hand in Object.FindObjectsByType<HandController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var pointer = hand.GetComponent<MenuPointer>();
                if (pointer == null)
                    pointer = hand.gameObject.AddComponent<MenuPointer>();
                var line = hand.GetComponent<LineRenderer>();
                if (line == null)
                    line = hand.gameObject.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.startWidth = 0.004f;
                line.endWidth = 0.002f;
                line.sharedMaterial = rayMaterial;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.enabled = false;

                var reticle = hand.transform.Find("Menu Reticle");
                if (reticle == null)
                    reticle = GrayboxKit.Primitive(PrimitiveType.Sphere, "Menu Reticle", hand.transform, Vector3.zero, Vector3.one * 0.012f, GrayboxKit.LampMaterial).transform;
                reticle.gameObject.SetActive(false);

                var so = new SerializedObject(pointer);
                so.FindProperty("source").enumValueIndex = (int)MenuPointer.Source.Controller;
                so.FindProperty("hand").enumValueIndex = (int)hand.Side;
                so.FindProperty("line").objectReferenceValue = line;
                so.FindProperty("reticle").objectReferenceValue = reticle;
                so.FindProperty("layers").intValue = mask;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var camera = Camera.main;
            if (camera != null)
            {
                var mouse = camera.GetComponent<MenuPointer>();
                if (mouse == null)
                    mouse = camera.gameObject.AddComponent<MenuPointer>();
                var so = new SerializedObject(mouse);
                so.FindProperty("source").enumValueIndex = (int)MenuPointer.Source.Mouse;
                so.FindProperty("viewCamera").objectReferenceValue = camera;
                so.FindProperty("layers").intValue = mask;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static Material GetOrCreateRayMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(RayMaterialPath);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.35f, 0.2f) };
            AssetDatabase.CreateAsset(material, RayMaterialPath);
            return material;
        }
    }
}
