using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// XR и Player Settings под Meta Quest 3 (OpenXR) плюс Standalone OpenXR для отладки через Quest Link.
    /// </summary>
    static class Phase1PlatformSetup
    {
        const string OpenXRLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        const string AndroidAppId = "com.lasttrain.moscowundergroundhorror";

        // Имена типов, а не прямые ссылки: так скрипт не зависит от того, в какой сборке OpenXR лежат фичи.
        static readonly string[] AndroidFeatures = { "MetaQuestFeature", "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile" };
        static readonly string[] StandaloneFeatures = { "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile" };

        static readonly string[] Tags = { "Train", "Monster", "Passenger", "StopZone", "Interactable" };

        static readonly (int index, string name)[] Layers =
        {
            (6, "Train"), (7, "Monster"), (8, "Passenger"), (9, "Interactable"), (10, "Tunnel"), (11, "Station"), (12, "Hands")
        };

        public static void ConfigureAll()
        {
            ConfigureTagsAndLayers();
            ConfigurePlayer();
            ConfigureXR(BuildTargetGroup.Android, AndroidFeatures);
            ConfigureXR(BuildTargetGroup.Standalone, StandaloneFeatures);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidAppId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Quest 3 и Meta OpenXR требуют Android 12L (API 32) и выше.
            if ((int)PlayerSettings.Android.minSdkVersion < 32)
                PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        static void ConfigureXR(BuildTargetGroup group, string[] featureTypeNames)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                if (!AssetDatabase.IsValidFolder(ProjectPaths.Xr))
                    AssetDatabase.CreateFolder("Assets", "XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, $"{ProjectPaths.Xr}/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            }

            if (!perTarget.HasSettingsForBuildTarget(group))
                perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            var general = perTarget.SettingsForBuildTarget(group);
            general.InitManagerOnStart = true;
            if (!general.Manager.activeLoaders.Any(l => l != null && l.GetType().FullName == OpenXRLoader))
                XRPackageMetadataStore.AssignLoader(general.Manager, OpenXRLoader, group);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(perTarget);

            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
            var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXR == null)
            {
                Debug.LogWarning($"[Setup] OpenXR settings для {group} не найдены — откройте Project Settings > XR Plug-in Management > OpenXR");
                return;
            }

            foreach (var feature in openXR.GetFeatures())
            {
                if (feature != null && featureTypeNames.Contains(feature.GetType().Name) && !feature.enabled)
                {
                    feature.enabled = true;
                    EditorUtility.SetDirty(feature);
                }
            }
            EditorUtility.SetDirty(openXR);

            var enabled = string.Join(", ", openXR.GetFeatures().Where(f => f != null && f.enabled).Select(f => f.GetType().Name));
            Debug.Log($"[Setup] XR {group}: OpenXR, фичи: {enabled}");
        }

        static void ConfigureTagsAndLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);

            var tags = tagManager.FindProperty("tags");
            foreach (var tag in Tags)
            {
                var exists = false;
                for (var i = 0; i < tags.arraySize; i++)
                    exists |= tags.GetArrayElementAtIndex(i).stringValue == tag;
                if (exists)
                    continue;
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
            }

            var layers = tagManager.FindProperty("layers");
            foreach (var (index, name) in Layers)
            {
                var layer = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(layer.stringValue))
                    layer.stringValue = name;
                else if (layer.stringValue != name)
                    Debug.LogWarning($"[Setup] Слой {index} уже занят: {layer.stringValue}");
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
