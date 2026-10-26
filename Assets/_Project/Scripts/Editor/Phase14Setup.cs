using LastTrain.Core;
using LastTrain.Score;
using LastTrain.Train;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 14 RoadMap: ScoreManager, экран результатов с кнопкой «В МЕНЮ» и лучи меню на контроллерах в Metro.
    /// Повторный запуск пересобирает экран.
    /// </summary>
    public static class Phase14Setup
    {
        const string ScreenName = "Results Screen";
        static readonly Color BodyColor = new(0.9f, 0.9f, 0.85f);

        [MenuItem("Last Train/Setup/Phase 14 — Results & Record")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            FixAllTextDepth();
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var train = Object.FindAnyObjectByType<TrainController>();
            if (train == null)
            {
                Debug.LogError("[Setup] В Metro нет поезда");
                return;
            }

            var score = Object.FindAnyObjectByType<ScoreManager>();
            if (score == null)
                score = new GameObject("Score").AddComponent<ScoreManager>();

            var existing = train.transform.Find(ScreenName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);
            BuildScreen(train.transform, score);

            Phase13Setup.SetupPointers();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Setup] Фаза 14 готова: статистика поездки, экран результатов и рекорд.");
        }

        /// <summary>Все надписи проекта — на материал с глубиной (см. GrayboxKit.GetOrCreateTextMaterial).</summary>
        static void FixAllTextDepth()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { ProjectPaths.Prefabs }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (GrayboxKit.FixTextDepth(root) > 0)
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { ProjectPaths.Scenes }))
            {
                var scene = EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(guid));
                var changed = 0;
                foreach (var root in scene.GetRootGameObjects())
                    changed += GrayboxKit.FixTextDepth(root);
                if (changed > 0)
                    EditorSceneManager.SaveScene(scene);
            }
        }

        static void BuildScreen(Transform train, ScoreManager score)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerFactory.MixerPath);
            // Экран — дочерний объект поезда: при торможении после разрушения он едет вместе с машинистом.
            var root = GrayboxKit.Empty(ScreenName, train, Vector3.zero).transform;
            var panel = GrayboxKit.Empty("Panel", root, new Vector3(0f, 1.2f, 1f)).transform;
            panel.localScale = Vector3.one * 0.55f;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Backdrop", panel, new Vector3(0f, 0f, 0.02f), new Vector3(0.9f, 0.62f, 0.02f), GrayboxKit.PanelMaterial);

            var title = GrayboxKit.Label("Title", panel, new Vector3(0f, 0.24f, 0f), Quaternion.identity, "ПОЕЗД РАЗРУШЕН", 0.0065f, Color.white);
            var body = GrayboxKit.Label("Body", panel, new Vector3(-0.4f, 0.17f, 0f), Quaternion.identity, "", 0.0028f, BodyColor);
            body.anchor = TextAnchor.UpperLeft;
            body.alignment = TextAlignment.Left;
            body.lineSpacing = 1.15f;

            var click = panel.gameObject.AddComponent<AudioSource>();
            click.playOnAwake = false;
            click.spatialBlend = 0f;
            click.clip = PlaceholderAudio.Load(PlaceholderAudio.ButtonPress);
            if (mixer != null)
                click.outputAudioMixerGroup = AudioMixerFactory.Group(mixer, "SFX");
            var menu = Phase13Setup.Button(panel, "Menu", "В МЕНЮ", new Vector3(0f, -0.24f, 0f), new Vector2(0.32f, 0.09f), click);

            var screen = root.gameObject.AddComponent<ResultsScreen>();
            var so = new SerializedObject(screen);
            so.FindProperty("score").objectReferenceValue = score;
            so.FindProperty("panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("title").objectReferenceValue = title;
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("menuButton").objectReferenceValue = menu;
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
        }
    }
}
