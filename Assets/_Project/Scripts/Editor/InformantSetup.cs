using System.IO;
using System.Linq;
using LastTrain.Cockpit;
using LastTrain.Config;
using UnityEditor;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Информатор: записи из Audio/Informant привязываются к станциям по номеру файла
    /// («N. Станция» — прибытие, «N. Станция отпр» — отправление), в кабине появляется кнопка INFORM.
    /// Нумерация: отправление со станции k — файл 2k−1, прибытие на станцию k — файл 2k−2.
    /// </summary>
    public static class InformantSetup
    {
        const string InformantFolder = ProjectPaths.Audio + "/Informant";
        static readonly Color InformLampColor = new(0.4f, 0.9f, 1f);

        [MenuItem("Last Train/Setup/Informant")]
        public static void Run()
        {
            AssignClips();
            UpgradeCab();
            AssetDatabase.SaveAssets();
        }

        static void AssignClips()
        {
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { InformantFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => (path, number: ParseNumber(Path.GetFileName(path))))
                .Where(c => c.number > 0)
                .ToDictionary(c => c.number, c => AssetDatabase.LoadAssetAtPath<AudioClip>(c.path));

            var assigned = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:StationConfig", new[] { ProjectPaths.Stations }))
            {
                var station = AssetDatabase.LoadAssetAtPath<StationConfig>(AssetDatabase.GUIDToAssetPath(guid));
                var k = station.order;
                station.arrivalAnnouncement = clips.TryGetValue(2 * k - 2, out var arrival) ? arrival : null;
                station.departureAnnouncement = !station.isFinal && clips.TryGetValue(2 * k - 1, out var departure) ? departure : null;
                if (station.arrivalAnnouncement != null)
                    assigned++;
                if (station.departureAnnouncement != null)
                    assigned++;
                EditorUtility.SetDirty(station);
            }
            Debug.Log($"[Setup] Информатор: записей {clips.Count}, привязано к станциям {assigned}");
        }

        static int ParseNumber(string fileName)
        {
            var dot = fileName.IndexOf('.');
            return dot > 0 && int.TryParse(fileName[..dot], out var number) ? number : -1;
        }

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var cab = root.transform;
                if (cab.GetComponent<InformantSystem>() != null)
                    return;

                // Небольшая панель у правой стенки, под правую руку, рядом с пультом дверей.
                var panel = GrayboxKit.Empty("Informant Panel", cab, new Vector3(0.56f, 0.88f, 0.3f), Quaternion.Euler(-30f, -55f, 0f)).transform;
                GrayboxKit.Primitive(PrimitiveType.Cube, "Slab", panel, new Vector3(0f, -0.022f, 0f), new Vector3(0.11f, 0.02f, 0.12f), GrayboxKit.PanelMaterial);
                GrayboxKit.Primitive(PrimitiveType.Cube, "Stand", cab, new Vector3(0.6f, 0.42f, 0.32f), new Vector3(0.1f, 0.84f, 0.1f), GrayboxKit.PanelMaterial);
                var button = CockpitButtonFactory.Create(panel, new CockpitButtonFactory.Spec { id = "informant", label = "INFORM", radius = 0.02f, color = new Color(0.3f, 0.55f, 0.95f) }, new Vector3(0f, 0f, -0.015f));
                var lamp = IndicatorLampFactory.Create(panel, "Informant", new Vector3(0f, 0f, 0.035f), InformLampColor, 0.014f);

                // Динамик под потолком кабины; вагон слышит его тоже.
                var speakerGo = GrayboxKit.Empty("Informant Speaker", cab, new Vector3(0f, 2f, -0.3f));
                var speaker = speakerGo.AddComponent<AudioSource>();
                speaker.playOnAwake = false;
                speaker.spatialBlend = 0.25f;
                speaker.minDistance = 2f;
                speaker.maxDistance = 30f;
                var sfx = speakerGo.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 0.5f;

                var informant = cab.gameObject.AddComponent<InformantSystem>();
                var so = new SerializedObject(informant);
                so.FindProperty("informButton").objectReferenceValue = button;
                so.FindProperty("speaker").objectReferenceValue = speaker;
                so.FindProperty("playingLamp").objectReferenceValue = lamp;
                so.FindProperty("sfxSource").objectReferenceValue = sfx;
                so.FindProperty("unavailableClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ErrorBuzz);
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
