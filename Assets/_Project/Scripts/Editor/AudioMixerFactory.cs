using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Создаёт MainMixer: Master → SFX, Music и выводит их громкость наружу (MasterVolume, SFXVolume, MusicVolume).
    /// У Unity нет публичного API для этого, поэтому используется внутренний AudioMixerController через рефлексию.
    /// </summary>
    static class AudioMixerFactory
    {
        public const string MixerPath = ProjectPaths.Audio + "/MainMixer.mixer";

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static AudioMixer GetOrCreate()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null)
                return existing;

            var editorAssembly = typeof(Editor).Assembly;
            var controllerType = editorAssembly.GetType("UnityEditor.Audio.AudioMixerController");
            var groupType = editorAssembly.GetType("UnityEditor.Audio.AudioMixerGroupController");
            var pathType = editorAssembly.GetType("UnityEditor.Audio.AudioGroupParameterPath");
            var exposedType = editorAssembly.GetType("UnityEditor.Audio.ExposedAudioParameter")
                              ?? typeof(AudioMixer).Assembly.GetType("UnityEditor.Audio.ExposedAudioParameter");

            var mixer = controllerType.GetMethod("CreateMixerControllerAtPath", Any).Invoke(null, new object[] { MixerPath });
            var master = controllerType.GetProperty("masterGroup", Any).GetValue(mixer);

            Expose(mixer, controllerType, groupType, pathType, master);
            foreach (var name in new[] { "SFX", "Music" })
            {
                var group = controllerType.GetMethod("CreateNewGroup", Any).Invoke(mixer, new object[] { name, false });
                controllerType.GetMethod("AddChildToParent", Any).Invoke(mixer, new[] { group, master });
                Expose(mixer, controllerType, groupType, pathType, group);
            }

            RenameExposed(mixer, controllerType, groupType, exposedType);
            EditorUtility.SetDirty((UnityEngine.Object)mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MixerPath);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        }

        public static AudioMixerGroup Group(AudioMixer mixer, string name) => mixer.FindMatchingGroups(name).FirstOrDefault(g => g.name == name);

        static void Expose(object mixer, Type controllerType, Type groupType, Type pathType, object group)
        {
            var guid = groupType.GetMethod("GetGUIDForVolume", Any).Invoke(group, null);
            var path = Activator.CreateInstance(pathType, group, guid);
            controllerType.GetMethod("AddExposedParameter", Any).Invoke(mixer, new[] { path });
        }

        /// <summary>Выведенные параметры получают имена по группам: «MasterVolume», «SFXVolume», «MusicVolume».</summary>
        static void RenameExposed(object mixer, Type controllerType, Type groupType, Type exposedType)
        {
            var property = controllerType.GetProperty("exposedParameters", Any);
            var parameters = (Array)property.GetValue(mixer);
            var groups = ((System.Collections.IEnumerable)controllerType.GetMethod("GetAllAudioGroupsSlow", Any).Invoke(mixer, null)).Cast<object>().ToArray();
            var guidField = exposedType.GetField("guid", Any);
            var nameField = exposedType.GetField("name", Any);
            for (var i = 0; i < parameters.Length; i++)
            {
                var parameter = parameters.GetValue(i);
                var guid = guidField.GetValue(parameter);
                foreach (var group in groups)
                {
                    if (!guid.Equals(groupType.GetMethod("GetGUIDForVolume", Any).Invoke(group, null)))
                        continue;
                    nameField.SetValue(parameter, ((UnityEngine.Object)group).name + "Volume");
                    parameters.SetValue(parameter, i);
                }
            }
            property.SetValue(mixer, parameters);
        }
    }
}
