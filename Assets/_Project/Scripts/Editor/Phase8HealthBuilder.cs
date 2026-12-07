using LastTrain.Combat;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.DebugTools;
using LastTrain.Pooling;
using LastTrain.Train;
using LastTrain.XR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 8: прочность поезда и реакция на разрушение в кабине, пул эффектов с эффектом гибели монстра,
    /// здоровье тестовой цели на крыше.
    /// </summary>
    static class Phase8HealthBuilder
    {
        const string DeathFxPath = ProjectPaths.Prefabs + "/FX Monster Death.prefab";
        const string DeathMaterialPath = ProjectPaths.Materials + "/M_FX_MonsterDeath.mat";

        public static void Build()
        {
            UpgradeCab();
            var fx = GetOrCreateDeathFx();

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            if (Object.FindAnyObjectByType<EffectLibrary>() == null)
            {
                var library = new GameObject("Effects").AddComponent<EffectLibrary>();
                var poolGo = new GameObject("Pool monster_death");
                poolGo.transform.SetParent(library.transform, false);
                var pool = poolGo.AddComponent<GameObjectPool>();
                var poolSo = new SerializedObject(pool);
                poolSo.FindProperty("prefab").objectReferenceValue = fx;
                poolSo.FindProperty("prewarm").intValue = 4;
                poolSo.ApplyModifiedPropertiesWithoutUndo();

                var libSo = new SerializedObject(library);
                var entries = libSo.FindProperty("effects");
                entries.arraySize = 1;
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("id").stringValue = EffectLibrary.MonsterDeath;
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("pool").objectReferenceValue = pool;
                libSo.ApplyModifiedPropertiesWithoutUndo();
            }

            var roofTarget = Object.FindAnyObjectByType<TestRoofTarget>(FindObjectsInactive.Include);
            if (roofTarget != null && roofTarget.GetComponent<HealthComponent>() == null)
            {
                var health = roofTarget.gameObject.AddComponent<HealthComponent>();
                var healthSo = new SerializedObject(health);
                healthSo.FindProperty("kind").enumValueIndex = (int)HealthKind.Monster;
                healthSo.FindProperty("maxHealth").floatValue = 1f;
                healthSo.ApplyModifiedPropertiesWithoutUndo();
                var targetSo = new SerializedObject(roofTarget);
                targetSo.FindProperty("health").objectReferenceValue = health;
                targetSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var cab = root.transform;
                if (cab.GetComponent<TrainHull>() != null)
                    return;

                var health = cab.gameObject.AddComponent<HealthComponent>();
                var audioGo = GrayboxKit.Empty("Hull Audio", cab, new Vector3(0f, 1.2f, 0f));
                var audio = audioGo.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 0.3f;

                var hull = cab.gameObject.AddComponent<TrainHull>();
                var so = new SerializedObject(hull);
                so.FindProperty("health").objectReferenceValue = health;
                so.FindProperty("config").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TrainConfig>($"{ProjectPaths.Configs}/TrainConfig.asset");
                so.FindProperty("tractionInterlock").objectReferenceValue = cab.GetComponent<TractionInterlock>();
                so.FindProperty("throttleHandle").objectReferenceValue = cab.GetComponentInChildren<GrabHandle>(true);
                var lights = so.FindProperty("lights");
                var lightObjects = new[] { cab.Find("Headlight").GetComponent<Light>(), cab.Find("Cab Light").GetComponent<Light>() };
                lights.arraySize = lightObjects.Length;
                for (var i = 0; i < lightObjects.Length; i++)
                    lights.GetArrayElementAtIndex(i).objectReferenceValue = lightObjects[i];
                so.FindProperty("audioSource").objectReferenceValue = audio;
                so.FindProperty("destroyedClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.PowerDown);
                so.ApplyModifiedPropertiesWithoutUndo();

                var keyboard = cab.GetComponent<DebugKeyboardInput>();
                if (keyboard == null)
                    keyboard = cab.gameObject.AddComponent<DebugKeyboardInput>();
                var keyboardSo = new SerializedObject(keyboard);
                keyboardSo.FindProperty("damageEnabled").boolValue = true;
                keyboardSo.FindProperty("hull").objectReferenceValue = hull;
                keyboardSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Брызги тёмной крови и ядовито-зелёные искры лабораторного существа; возврат в пул через 2 с.</summary>
        static GameObject GetOrCreateDeathFx()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DeathFxPath);
            if (existing != null)
                return existing;

            var root = new GameObject("FX Monster Death");
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.02f, 0.03f, 1f), new Color(0.3f, 1f, 0.35f, 1f));
            main.gravityModifier = 1.5f;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = DeathMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var pooled = root.AddComponent<PooledObject>();
            var so = new SerializedObject(pooled);
            so.FindProperty("autoReleaseAfter").floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, DeathFxPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Material DeathMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(DeathMaterialPath);
            if (existing != null)
                return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, DeathMaterialPath);
            return material;
        }
    }
}
