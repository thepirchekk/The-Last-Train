using LastTrain.Cockpit;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.DebugTools;
using LastTrain.Tools;
using LastTrain.Train;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Фаза 7: пульт инструментов (разряд, гудок, батарея, воздух), ShockSystem и HornSystem в кабине,
    /// искры и вспышка на крыше вагона, тестовые цели в Metro.
    /// </summary>
    static class Phase7ToolsBuilder
    {
        const string SparkMaterialPath = ProjectPaths.Materials + "/M_Spark.mat";
        const float RoofY = 2.4f;
        static readonly Color ChargeLampColor = new(0.35f, 0.85f, 1f);
        static readonly Color ReadyLampColor = new(1f, 0.25f, 0.15f);

        public static void Build()
        {
            UpgradeCab();
            BuildTestTargets();
        }

        static void UpgradeCab()
        {
            var root = PrefabUtility.LoadPrefabContents(Phase3CabBuilder.CabPrefabPath);
            try
            {
                var cab = root.transform;
                if (cab.GetComponent<ShockSystem>() != null)
                    return;

                var config = AssetDatabase.LoadAssetAtPath<ToolsConfig>($"{ProjectPaths.Configs}/ToolsConfig.asset");
                var console = GrayboxKit.Empty("Tools Console", cab, new Vector3(0.44f, 0.88f, 0.5f), Quaternion.Euler(-35f, -22f, 0f)).transform;
                GrayboxKit.Primitive(PrimitiveType.Cube, "Slab", console, new Vector3(0f, -0.022f, 0.01f), new Vector3(0.26f, 0.02f, 0.22f), GrayboxKit.PanelMaterial);

                // Большая кнопка «Разряд» в защитном кольце и кнопка «Гудок» с удержанием (GDD, раздел 7.3).
                var shockButton = CockpitButtonFactory.Create(console, new CockpitButtonFactory.Spec { id = "shock", label = "SHOCK", radius = 0.034f, color = new Color(0.9f, 0.12f, 0.08f) }, new Vector3(-0.06f, 0f, -0.02f));
                GrayboxKit.Primitive(PrimitiveType.Cylinder, "Guard Ring", shockButton.transform, new Vector3(0f, -0.0125f, 0f), new Vector3(0.1f, 0.002f, 0.1f), GrayboxKit.MetalMaterial);
                var hornButton = CockpitButtonFactory.Create(console, new CockpitButtonFactory.Spec { id = "horn", label = "HORN (HOLD)", mode = ButtonMode.Hold, radius = 0.026f, color = new Color(0.95f, 0.55f, 0.1f) }, new Vector3(0.07f, 0f, -0.02f));

                var chargeLamps = new IndicatorLamp[3];
                for (var i = 0; i < chargeLamps.Length; i++)
                    chargeLamps[i] = IndicatorLampFactory.Create(console, $"Charge{i + 1}", new Vector3(-0.09f + i * 0.03f, 0f, 0.065f), ChargeLampColor, 0.016f);
                GrayboxKit.Label("Battery Label", console, new Vector3(-0.06f, 0.001f, 0.088f), Quaternion.Euler(90f, 0f, 0f), "BATTERY", 0.0016f, new Color(0.85f, 0.85f, 0.8f));
                var readyLamp = IndicatorLampFactory.Create(console, "ShockReady", new Vector3(-0.115f, 0f, -0.02f), ReadyLampColor, 0.014f);

                var gauge = BuildAirGauge(console, new Vector3(0.07f, 0f, 0.065f));
                GrayboxKit.Label("Air Label", console, new Vector3(0.07f, 0.001f, 0.088f), Quaternion.Euler(90f, 0f, 0f), "AIR", 0.0016f, new Color(0.85f, 0.85f, 0.8f));

                var body = cab.Find("Car Body");
                var sparks = new ParticleSystem[3];
                var sparkZ = new[] { -3f, -10f, -17f };
                for (var i = 0; i < sparks.Length; i++)
                    sparks[i] = CreateSparks(body, new Vector3(0f, RoofY, sparkZ[i]));
                var flashGo = GrayboxKit.Empty("Shock Flash", body, new Vector3(0f, RoofY + 0.3f, -10f));
                var flash = flashGo.AddComponent<Light>();
                flash.type = LightType.Point;
                flash.range = 12f;
                flash.intensity = 40f;
                flash.color = new Color(0.7f, 0.85f, 1f);
                flash.shadows = LightShadows.None;
                flash.enabled = false;

                var shockAudio = AddAudio(GrayboxKit.Empty("Shock Audio", body, new Vector3(0f, RoofY, -4f)), 0.8f, false);
                var shock = cab.gameObject.AddComponent<ShockSystem>();
                var so = new SerializedObject(shock);
                so.FindProperty("config").objectReferenceValue = config;
                so.FindProperty("tractionInterlock").objectReferenceValue = cab.GetComponent<TractionInterlock>();
                so.FindProperty("shockButton").objectReferenceValue = shockButton;
                SetArray(so.FindProperty("chargeLamps"), chargeLamps);
                so.FindProperty("readyLamp").objectReferenceValue = readyLamp;
                SetArray(so.FindProperty("sparks"), sparks);
                so.FindProperty("flash").objectReferenceValue = flash;
                so.FindProperty("audioSource").objectReferenceValue = shockAudio;
                so.FindProperty("shockClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ShockZap);
                so.FindProperty("emptyClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.ErrorBuzz);
                so.ApplyModifiedPropertiesWithoutUndo();

                var emitter = GrayboxKit.Empty("Horn Emitter", cab, new Vector3(0f, 1f, 1.1f));
                var hornSource = AddAudio(emitter, 0.7f, true);
                hornSource.clip = PlaceholderAudio.Load(PlaceholderAudio.HornLoop);
                var hornSfx = AddAudio(GrayboxKit.Empty("Horn Sfx", cab, new Vector3(0f, 1f, 1.05f)), 0.7f, false);
                var horn = cab.gameObject.AddComponent<HornSystem>();
                var hornSo = new SerializedObject(horn);
                hornSo.FindProperty("config").objectReferenceValue = config;
                hornSo.FindProperty("hornButton").objectReferenceValue = hornButton;
                hornSo.FindProperty("emitter").objectReferenceValue = emitter.transform;
                hornSo.FindProperty("hornSource").objectReferenceValue = hornSource;
                hornSo.FindProperty("sfxSource").objectReferenceValue = hornSfx;
                hornSo.FindProperty("emptyClip").objectReferenceValue = PlaceholderAudio.Load(PlaceholderAudio.HornEmpty);
                hornSo.FindProperty("airGauge").objectReferenceValue = gauge;
                hornSo.ApplyModifiedPropertiesWithoutUndo();

                var keyboard = cab.GetComponent<DebugKeyboardInput>();
                if (keyboard == null)
                    keyboard = cab.gameObject.AddComponent<DebugKeyboardInput>();
                var keyboardSo = new SerializedObject(keyboard);
                keyboardSo.FindProperty("toolsEnabled").boolValue = true;
                keyboardSo.FindProperty("shock").objectReferenceValue = shock;
                keyboardSo.FindProperty("horn").objectReferenceValue = horn;
                keyboardSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, Phase3CabBuilder.CabPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static BarGauge BuildAirGauge(Transform console, Vector3 position)
        {
            var root = GrayboxKit.Empty("Air Gauge", console, position).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Frame", root, new Vector3(0f, 0.001f, 0f), new Vector3(0.1f, 0.004f, 0.018f), GrayboxKit.HousingMaterial);
            var fill = GrayboxKit.Primitive(PrimitiveType.Cube, "Fill", root, new Vector3(0f, 0.003f, 0f), new Vector3(0.096f, 0.004f, 0.012f), GrayboxKit.LampMaterial);
            var gauge = root.gameObject.AddComponent<BarGauge>();
            var so = new SerializedObject(gauge);
            so.FindProperty("fill").objectReferenceValue = fill.transform;
            so.FindProperty("fillRenderer").objectReferenceValue = fill.GetComponent<MeshRenderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return gauge;
        }

        /// <summary>Короткий всплеск искр (один burst), материал аддитивный, без теней.</summary>
        static ParticleSystem CreateSparks(Transform parent, Vector3 localPosition)
        {
            var go = GrayboxKit.Empty("Shock Sparks", parent, localPosition);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.35f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(0.6f, 0.85f, 1f));
            main.gravityModifier = 1.2f;
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 60), new ParticleSystem.Burst(0.12f, 25) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.2f, 0.1f, 5f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SparkMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static Material SparkMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(SparkMaterialPath);
            if (existing != null)
                return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetColor("_BaseColor", new Color(1f, 0.9f, 0.6f, 1f));
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, SparkMaterialPath);
            return material;
        }

        static AudioSource AddAudio(GameObject go, float spatialBlend, bool loop)
        {
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = loop;
            audio.spatialBlend = spatialBlend;
            audio.minDistance = 1.5f;
            audio.maxDistance = 60f;
            return audio;
        }

        static void SetArray<T>(SerializedProperty array, T[] values) where T : Object
        {
            array.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        /// <summary>Тестовые цели Фазы 7: на крыше вагона (разряд) и на путях до первой станции (гудок).</summary>
        static void BuildTestTargets()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            if (GameObject.Find("[Dev] Phase 7 Test Targets") == null)
            {
                var root = new GameObject("[Dev] Phase 7 Test Targets", typeof(DevelopmentOnly));

                var train = GameObject.Find("Train");
                var carBody = train.GetComponentInChildren<TrainDoors>().transform.Find("Car Body");
                var roofTarget = GrayboxKit.Empty("Test Roof Target", carBody, new Vector3(0f, RoofY + 0.05f, -6f));
                roofTarget.AddComponent<DevelopmentOnly>();
                var roofBody = GrayboxKit.Primitive(PrimitiveType.Cube, "Body", roofTarget.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.4f, 1.1f), GrayboxKit.StopBoardMaterial);
                var roof = roofTarget.AddComponent<TestRoofTarget>();
                var roofSo = new SerializedObject(roof);
                roofSo.FindProperty("body").objectReferenceValue = roofBody.transform;
                roofSo.ApplyModifiedPropertiesWithoutUndo();

                var track = Object.FindAnyObjectByType<SplineTrack>();
                track.Build();
                var pose = track.EvaluatePose(160f);
                var trackTarget = GrayboxKit.Empty("Test Track Target", root.transform, pose.position + pose.rotation * new Vector3(0f, -0.92f, 0f), pose.rotation);
                var trackBody = GrayboxKit.Primitive(PrimitiveType.Capsule, "Body", trackTarget.transform, new Vector3(0f, 1.2f, 0f), new Vector3(1.1f, 1.2f, 0.8f), GrayboxKit.StopBoardMaterial);
                var target = trackTarget.AddComponent<TestTrackTarget>();
                var targetSo = new SerializedObject(target);
                targetSo.FindProperty("body").objectReferenceValue = trackBody.transform;
                targetSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
