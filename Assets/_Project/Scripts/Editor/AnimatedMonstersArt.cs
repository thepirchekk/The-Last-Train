using System;
using System.IO;
using System.Linq;
using LastTrain.Core;
using LastTrain.Monsters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Анимированные модели монстров: Громила — Warrok (Mixamo) с Injured Idle и Walking,
    /// Ползун — ассет Nightmare Beetle со всеми его клипами. Старые модели из Blender в префабах выключаются.
    /// Размеры подгоняются под старые модели, чтобы монстры стояли там же, где и раньше. Повторный запуск безопасен.
    /// </summary>
    public static class AnimatedMonstersArt
    {
        const string BruteFolder = ProjectPaths.Root + "/Art/Monsters/Warrok";
        const string BeetleFolder = "Assets/Nightmare Beetle";
        const string ArtName = "Art (Animated)";
        const string OldArtName = "Art (Blender)";
        /// <summary>Крыша вагона на 2.4 м, свод круглого тоннеля над ней около 3.7 м.</summary>
        const float MaxCrawlerHeight = 1.15f;
        /// <summary>Рост Громилы: выше старой модели (2.65 м), но в нише у стены голова не упирается в свод тоннеля.</summary>
        const float BruteHeight = 3.3f;

        [MenuItem("Last Train/Art/Apply Animated Monsters")]
        public static void Apply()
        {
            var brute = BuildBruteController(out var bruteModel);
            Install("Brute (graybox)", bruteModel, brute, new[]
            {
                Map(MonsterState.Spawn, "Walk"), Map(MonsterState.Idle, "Idle"), Map(MonsterState.Charge, "Walk", 1.2f),
                Map(MonsterState.Stunned, "Idle", 0.6f), Map(MonsterState.Retreat, "Walk"), Map(MonsterState.Ram, "Idle")
            }, matchHeight: true);

            ConvertToUrp(BeetleFolder);
            var beetle = BuildBeetleController(out var beetleModel);
            Install("Crawler (graybox)", beetleModel, beetle, new[]
            {
                Map(MonsterState.Spawn, "Walk"), Map(MonsterState.Stalk, "Run"), Map(MonsterState.Leap, "Jump"),
                Map(MonsterState.RoofCrawl, "Walk"), Map(MonsterState.Breach, "Attack"), Map(MonsterState.Shocked, "Death"),
                Map(MonsterState.Destroyed, "Death")
            }, matchHeight: false);
            AssetDatabase.SaveAssets();
            Debug.Log("[Art] Монстры: Громила Warrok и Ползун Nightmare Beetle с анимациями");
        }

        static MonsterAnimator.Entry Map(MonsterState state, string animation, float speed = 1f) => new() { state = state, animation = animation, speed = speed };

        // --- Громила ---

        static AnimatorController BuildBruteController(out GameObject model)
        {
            var modelPath = BruteFolder + "/Warrok.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            if (importer.animationType != ModelImporterAnimationType.Human || importer.importAnimation)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.SaveAndReimport();
            }
            var textures = BruteFolder + "/Textures";
            if (!AssetDatabase.IsValidFolder(textures))
            {
                AssetDatabase.CreateFolder(BruteFolder, "Textures");
                importer.ExtractTextures(textures);
                AssetDatabase.Refresh();
                importer.SaveAndReimport();
            }
            model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().First();

            var idle = HumanoidClip(BruteFolder + "/InjuredIdle.fbx", "Idle", avatar);
            var walk = HumanoidClip(BruteFolder + "/Walking.fbx", "Walk", avatar);
            return Controller(BruteFolder + "/Brute.controller", ("Idle", idle), ("Walk", walk));
        }

        /// <summary>
        /// Клип Mixamo на месте: шаг вперёд уходит в корневое движение, которое Animator не применяет,
        /// поворот и высота запекаются в позу. Двигает Громилу сам MonsterController.
        /// </summary>
        static AnimationClip HumanoidClip(string path, string name, Avatar avatar)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            var clip = clips[0];
            var changed = importer.animationType != ModelImporterAnimationType.Human || importer.sourceAvatar != avatar || clip.name != name || !clip.loopTime || clip.lockRootPositionXZ;
            if (changed)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                clip.name = name;
                clip.loopTime = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = false;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = false;
                importer.clipAnimations = new[] { clip };
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
        }

        // --- Ползун ---

        static readonly (string state, string file, bool loop)[] BeetleClips =
        {
            ("Idle", "bug@idle1", true), ("Walk", "bug@walk", true), ("Run", "bug@run", true), ("Jump", "bug@jump", false),
            ("Attack", "bug@atack1", true), ("Death", "bug@death", false), ("Rage", "bug@rage", false), ("Hit", "bug@gethit", false)
        };

        static AnimatorController BuildBeetleController(out GameObject model)
        {
            model = AssetDatabase.LoadAssetAtPath<GameObject>(BeetleFolder + "/prefab/Nightmare Beetle.prefab");
            var states = BeetleClips.Select(c => (c.state, BeetleClip(c.file, c.loop))).ToArray();
            return Controller(BeetleFolder + "/Crawler.controller", states);
        }

        static AnimationClip BeetleClip(string file, bool loop)
        {
            var path = $"{BeetleFolder}/animation/{file}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            if (clips.Any(c => c.loopTime != loop))
            {
                foreach (var clip in clips)
                    clip.loopTime = loop;
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
        }

        // --- Общее ---

        static AnimatorController Controller(string path, params (string state, AnimationClip clip)[] states)
        {
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            foreach (var (name, clip) in states)
            {
                var state = machine.AddState(name);
                state.motion = clip;
            }
            machine.defaultState = machine.states.First(s => s.state.name == states[0].state).state;
            return controller;
        }

        /// <summary>Модель в Body префаба монстра вместо модели из Blender, под её размер.</summary>
        static void Install(string prefabName, GameObject model, AnimatorController controller, MonsterAnimator.Entry[] map, bool matchHeight)
        {
            var path = ProjectPaths.Prefabs + "/" + prefabName + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var body = root.transform.Find("Body");
                var oldArt = body.Find(OldArtName);
                var target = oldArt != null ? Bounds(oldArt.gameObject) : new Bounds(Vector3.up, Vector3.one);
                if (oldArt != null)
                    oldArt.gameObject.SetActive(false);
                var previous = body.Find(ArtName);
                if (previous != null)
                    UnityEngine.Object.DestroyImmediate(previous.gameObject);

                var art = (GameObject)PrefabUtility.InstantiatePrefab(model, body);
                art.name = ArtName;
                art.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                art.transform.localScale = Vector3.one;
                var size = Bounds(art).size;
                // Громила — по заданному росту, Ползун — по длине: так он не вылезает за прежние габариты по корпусу.
                var scale = matchHeight ? BruteHeight / size.y : Mathf.Max(target.size.x, target.size.z) / Mathf.Max(size.x, size.z);
                // Жук выше старого Ползуна: ограничиваем рост, иначе на крыше вагона он упрётся в свод тоннеля.
                if (!matchHeight)
                    scale = Mathf.Min(scale, MaxCrawlerHeight / size.y);
                art.transform.localScale = Vector3.one * scale;
                var placed = Bounds(art);
                art.transform.localPosition = new Vector3(0f, body.InverseTransformPoint(target.min).y - body.InverseTransformPoint(placed.min).y, 0f);

                foreach (var collider in art.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                // У части деталей жука нет материала (розовые пятна): даём им материал тела.
                var shared = art.GetComponentsInChildren<Renderer>(true).Select(r => r.sharedMaterial).FirstOrDefault(m => m != null);
                foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    if (renderer.sharedMaterial == null && shared != null)
                        renderer.sharedMaterial = shared;
                }
                var animator = art.GetComponent<Animator>() ?? art.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                var driver = root.GetComponent<MonsterAnimator>() ?? root.AddComponent<MonsterAnimator>();
                var so = new SerializedObject(driver);
                so.FindProperty("monster").objectReferenceValue = root.GetComponent<MonsterController>();
                so.FindProperty("animator").objectReferenceValue = animator;
                so.FindProperty("fallback").stringValue = "Idle";
                var entries = so.FindProperty("map");
                entries.arraySize = map.Length;
                for (var i = 0; i < map.Length; i++)
                {
                    var e = entries.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("state").enumValueIndex = (int)map[i].state;
                    e.FindPropertyRelative("animation").stringValue = map[i].animation;
                    e.FindPropertyRelative("speed").floatValue = map[i].speed;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[Art] {prefabName}: масштаб {scale:F3}, было {target.size:F2}, стало {placed.size:F2}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var renderer in renderers)
            {
                if (renderer is SkinnedMeshRenderer skinned)
                    skinned.updateWhenOffscreen = false;
                bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        /// <summary>Материалы ассета написаны под встроенный Standard: переводит их на URP Lit с текстурами.</summary>
        static void ConvertToUrp(string folder)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                    continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == lit)
                    continue;
                Texture Get(string name) => material.HasProperty(name) ? material.GetTexture(name) : null;
                var map = Get("_MainTex");
                var normal = Get("_BumpMap");
                var metal = Get("_MetallicGlossMap");
                var occlusion = Get("_OcclusionMap");
                var emissionMap = Get("_EmissionMap");
                var color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                var emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
                var emissive = material.IsKeywordEnabled("_EMISSION") || emissionMap != null;
                var smoothness = material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : 0.4f;

                material.shader = lit;
                material.enableInstancing = true;
                material.SetTexture("_BaseMap", map);
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", smoothness);
                if (normal != null)
                {
                    material.SetTexture("_BumpMap", normal);
                    material.EnableKeyword("_NORMALMAP");
                }
                if (metal != null)
                {
                    material.SetTexture("_MetallicGlossMap", metal);
                    material.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                if (occlusion != null)
                {
                    material.SetTexture("_OcclusionMap", occlusion);
                    material.EnableKeyword("_OCCLUSIONMAP");
                }
                if (emissive)
                {
                    material.SetTexture("_EmissionMap", emissionMap);
                    material.SetColor("_EmissionColor", emission.maxColorComponent > 0f ? emission : Color.white);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(material);
            }
        }
    }
}
