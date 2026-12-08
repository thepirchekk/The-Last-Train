using LastTrain.Cockpit;
using LastTrain.Core;
using LastTrain.Pooling;
using LastTrain.Train;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 16 RoadMap: звук хода (колёса, стыки, тормоза), предупреждения кабины (сирена, тикание Громилы,
    /// аварийный свет) и лимит одновременно активных эффектов. Повторный запуск безопасен.
    /// </summary>
    public static class Phase16Setup
    {
        const int EffectPoolLimit = 6;

        [MenuItem("Last Train/Setup/Phase 16 — Lighting, SFX & Haptics")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            PlaceholderAudio.CreateAll();
            UpgradeCab();

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerFactory.MixerPath);
            var sfx = mixer != null ? AudioMixerFactory.Group(mixer, "SFX") : null;
            var train = Object.FindAnyObjectByType<TrainController>();
            if (train == null)
            {
                Debug.LogError("[Setup] В Metro нет поезда");
                return;
            }
            BuildTrainSounds(train, sfx);
            LimitEffectPools();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Setup] Фаза 16 готова: звук хода, сигналы кабины, аварийный свет, лимит эффектов.");
        }

        static void BuildTrainSounds(TrainController train, AudioMixerGroup sfx)
        {
            var old = train.transform.Find("Train Sounds");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            // Под полом за кабиной: там, где первая тележка.
            var root = GrayboxKit.Empty("Train Sounds", train.transform, new Vector3(0f, -0.6f, -2f)).transform;
            var wheels = Source(root, "Wheels", ProjectPaths.Audio + "/wheel-clatter.mp3", sfx, 0.7f);
            var departure = Source(root, "Departure", ProjectPaths.Audio + "/departure.mp3", sfx, 0.7f);
            var brakes = Source(root, "Brakes", null, sfx, 0.7f);
            wheels.volume = 0.55f;
            brakes.volume = 0.65f;

            var sounds = root.gameObject.AddComponent<TrainSounds>();
            var so = new SerializedObject(sounds);
            so.FindProperty("train").objectReferenceValue = train;
            so.FindProperty("wheels").objectReferenceValue = wheels;
            so.FindProperty("departure").objectReferenceValue = departure;
            so.FindProperty("brakes").objectReferenceValue = brakes;
            so.FindProperty("brakeStart").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectPaths.Audio + "/brake-start.mp3");
            so.FindProperty("cruiseLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectPaths.Audio + "/train-running.mp3");
            so.FindProperty("stationaryLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectPaths.Audio + "/train-stationary.mp3");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static AudioSource Source(Transform parent, string name, string clipPath, AudioMixerGroup group, float spatialBlend)
        {
            var source = GrayboxKit.Empty(name, parent, Vector3.zero).AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clipPath != null ? PlaceholderAudio.Load(clipPath) : null;
            source.spatialBlend = spatialBlend;
            source.minDistance = 2f;
            source.maxDistance = 30f;
            source.outputAudioMixerGroup = group;
            return source;
        }

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerFactory.MixerPath);
                var alarms = root.GetComponent<CabAlarms>();
                if (alarms == null)
                    alarms = root.AddComponent<CabAlarms>();
                var speaker = root.transform.Find("Alarm Speaker");
                if (speaker == null)
                    speaker = GrayboxKit.Empty("Alarm Speaker", root.transform, new Vector3(0f, 1.3f, 0.7f)).transform;
                var source = speaker.GetComponent<AudioSource>();
                if (source == null)
                    source = speaker.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0.5f;
                if (mixer != null)
                    source.outputAudioMixerGroup = AudioMixerFactory.Group(mixer, "SFX");

                var so = new SerializedObject(alarms);
                so.FindProperty("hull").objectReferenceValue = root.GetComponent<TrainHull>();
                so.FindProperty("trackThreat").objectReferenceValue = root.GetComponentInChildren<TrackThreatDisplay>(true);
                so.FindProperty("alarmSource").objectReferenceValue = source;
                so.FindProperty("lowHullAlarm").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.AlarmBeep);
                so.FindProperty("proximityTick").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ProximityTick);
                var cabLight = root.transform.Find("Cab Light");
                so.FindProperty("cabLight").objectReferenceValue = cabLight != null ? cabLight.GetComponent<Light>() : null;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Пулы эффектов не растут бесконечно: лишний эффект при перегрузке просто не появляется.</summary>
        static void LimitEffectPools()
        {
            var library = Object.FindAnyObjectByType<EffectLibrary>();
            if (library == null)
                return;
            foreach (var pool in library.GetComponentsInChildren<GameObjectPool>(true))
            {
                var so = new SerializedObject(pool);
                so.FindProperty("maxActive").intValue = EffectPoolLimit;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
