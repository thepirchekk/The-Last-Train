using System.IO;
using LastTrain.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Главное меню в кабине поезда: та же кабина, что в поездке, стоит в тёмном тоннеле.
    /// Центральный экран — пункты меню и песочные часы загрузки, левый — название игры, правый — рекорд.
    /// Повторный запуск пересобирает кабину меню заново.
    /// </summary>
    public static class MainMenuCabSetup
    {
        const string MenuScenePath = ProjectPaths.Root + "/Scenes/MainMenu.unity";
        const string MetroScenePath = ProjectPaths.Root + "/Scenes/Metro.unity";
        const string CabPrefabPath = ProjectPaths.Prefabs + "/Train Cab (graybox).prefab";
        const string SegmentPrefabPath = ProjectPaths.Prefabs + "/Tunnel Segment (graybox).prefab";
        const string UiFolder = ProjectPaths.Root + "/Art/UI";
        const string HourglassSource = UiFolder + "/HourglassSource.png";
        const string HourglassTexture = UiFolder + "/Hourglass.png";
        const string HourglassMaterial = UiFolder + "/M_Hourglass.mat";
        const string FadeMaterial = ProjectPaths.Root + "/Resources/M_ScreenFade.mat";
        const string FontPath = ProjectPaths.Root + "/Fonts/Tiny5.ttf";
        const string ScreenTextMaterial = ProjectPaths.Root + "/Fonts/M_ScreenText.mat";
        const string CabName = "Menu Cab";
        const string TunnelName = "Menu Tunnel";
        static readonly Color ScreenGreen = new(0.25f, 1f, 0.4f);

        /// <summary>Отладочные и старые объекты меню: панели с лучом и навигатор Фазы 1 (по A он сразу запускал поездку).</summary>
        static readonly string[] OldMenuObjects = { "[Debug Navigator]", "Floor", "Main Menu/Backdrop", "Main Menu/Main Panel", "Main Menu/Settings Panel" };

        [MenuItem("Last Train/Setup/Main Menu Cab")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EnsureFadeMaterial();
            var hourglassMaterial = EnsureHourglass();
            var scene = EditorSceneManager.OpenScene(MenuScenePath);

            foreach (var path in OldMenuObjects)
            {
                var old = Find(path);
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);
            }
            var menuRoot = Find("Main Menu");
            if (menuRoot != null)
            {
                var controller = menuRoot.GetComponent<LastTrain.Menu.MainMenuController>();
                if (controller != null)
                    Object.DestroyImmediate(controller);
            }
            var sun = Find("Directional Light");
            if (sun != null)
                sun.gameObject.SetActive(false);

            var cab = BuildCab(hourglassMaterial);
            var rig = Find("XR Rig (Seated)");
            if (rig != null)
                rig.SetPositionAndRotation(cab.position, cab.rotation);
            BuildTunnel();

            // Тёмный тоннель, как в поездке: чёрный туман скрывает конец модулей.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 90f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.035f, 0.045f);
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.OpenScene(MetroScenePath);
            Debug.Log("[Setup] Главное меню: кабина поезда в тоннеле, меню на экранах пульта");
        }

        static Transform Find(string path)
        {
            var slash = path.IndexOf('/');
            var root = GameObject.Find(slash < 0 ? path : path.Substring(0, slash));
            if (root == null)
                return null;
            return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
        }

        /// <summary>Кабина без игровой логики: остаются только модели, свет и меню центрального экрана.</summary>
        static Transform BuildCab(Material hourglassMaterial)
        {
            var old = GameObject.Find(CabName);
            if (old != null)
                Object.DestroyImmediate(old);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CabPrefabPath);
            var cab = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(cab, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            cab.name = CabName;
            cab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Скрипты поездки ищут поезд, маршрут и монстров — в меню их нет. Кнопки и лампы остаются: они красят колпачки.
            // Несколько проходов из-за RequireComponent.
            for (var pass = 0; pass < 4; pass++)
            {
                foreach (var behaviour in cab.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    var ns = behaviour.GetType().Namespace ?? "";
                    if (ns.StartsWith("LastTrain", System.StringComparison.Ordinal) && behaviour is not (LastTrain.Cockpit.CabScreenMenu or LastTrain.Cockpit.CockpitButton or LastTrain.Cockpit.IndicatorLamp))
                        Object.DestroyImmediate(behaviour);
                }
            }

            var menu = cab.GetComponent<LastTrain.Cockpit.CabScreenMenu>();
            var screenMenu = cab.transform.Find("Screen Menu");
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            var textMaterial = AssetDatabase.LoadAssetAtPath<Material>(ScreenTextMaterial);

            // Левый экран — по центру, где прибор скорости; правый — с отступа, как статус.
            var left = cab.transform.Find("Main Instruments");
            var title = ScreenText("Title Screen", cab.transform, left, 0.012f, TextAnchor.MiddleCenter, font, textMaterial);
            title.text = "THE LAST\nTRAIN";
            var right = cab.transform.Find("Status Screen");
            var record = ScreenText("Record Screen", cab.transform, right, 0.0068f, TextAnchor.MiddleLeft, font, textMaterial);
            record.text = "THE LAST\nTRAIN";

            var hourglass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hourglass.name = "Hourglass";
            Object.DestroyImmediate(hourglass.GetComponent<Collider>());
            var pivot = new GameObject("Hourglass Pivot").transform;
            pivot.SetParent(cab.transform, false);
            // Центр экрана: текст меню стоит с отступом влево от центра на 0.135 м.
            pivot.SetLocalPositionAndRotation(screenMenu.localPosition + screenMenu.localRotation * new Vector3(0.135f, 0f, -0.002f), screenMenu.localRotation);
            hourglass.transform.SetParent(pivot, false);
            // Экран наклонён: с места машиниста часы видны сжатыми по высоте, поэтому квад чуть вытянут.
            hourglass.transform.localScale = new Vector3(0.1f, 0.13f, 1f);
            var renderer = hourglass.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = hourglassMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            // Держатель хранит наклон экрана, вращаются и прячутся только сами часы.
            hourglass.SetActive(false);

            var so = new SerializedObject(menu);
            so.FindProperty("mainMenuMode").boolValue = true;
            so.FindProperty("titleScreen").objectReferenceValue = title;
            so.FindProperty("recordScreen").objectReferenceValue = record;
            so.FindProperty("hourglass").objectReferenceValue = hourglass.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            return cab.transform;
        }

        static TextMesh ScreenText(string name, Transform cab, Transform place, float size, TextAnchor anchor, Font font, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(cab, false);
            go.transform.SetLocalPositionAndRotation(place.localPosition, place.localRotation);
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 0;
            text.characterSize = size;
            text.anchor = anchor;
            text.alignment = anchor == TextAnchor.MiddleCenter ? TextAlignment.Center : TextAlignment.Left;
            text.lineSpacing = 1f;
            text.color = ScreenGreen;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return text;
        }

        /// <summary>Неподвижный кусок тоннеля вокруг кабины и впереди неё; свет — как у подгрузчика тоннеля.</summary>
        static void BuildTunnel()
        {
            var old = GameObject.Find(TunnelName);
            if (old != null)
                Object.DestroyImmediate(old);
            var root = new GameObject(TunnelName).transform;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SegmentPrefabPath);
            for (var i = -3; i <= 20; i++)
            {
                var segment = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                segment.transform.SetPositionAndRotation(new Vector3(0f, 0f, i * 6f + 3f), Quaternion.identity);
                foreach (Transform child in segment.transform)
                {
                    // Рельсы — внутри модели тоннеля, старые кубы-рельсы и детали поездки выключены.
                    var keep = child.name == "Shell" || child.name == "Lamp L" && i % 5 == 0 || child.name == "Lamp R" && i % 5 == 2;
                    child.gameObject.SetActive(keep);
                }
            }
        }

        static void EnsureFadeMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(FadeMaterial) != null)
                return;
            var material = new Material(Shader.Find("LastTrain/ScreenFade"));
            material.SetColor("_Color", new Color(0f, 0f, 0f, 0f));
            AssetDatabase.CreateAsset(material, FadeMaterial);
        }

        /// <summary>Песочные часы из картинки: чёрный рисунок становится непрозрачным, белый фон — прозрачным; цвет даёт материал.</summary>
        static Material EnsureHourglass()
        {
            var sourceImporter = (TextureImporter)AssetImporter.GetAtPath(HourglassSource);
            if (!sourceImporter.isReadable || sourceImporter.textureCompression != TextureImporterCompression.Uncompressed)
            {
                sourceImporter.isReadable = true;
                sourceImporter.textureCompression = TextureImporterCompression.Uncompressed;
                sourceImporter.SaveAndReimport();
            }
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>(HourglassSource);
            var pixels = source.GetPixels();
            for (var i = 0; i < pixels.Length; i++)
            {
                var ink = 1f - pixels[i].grayscale;
                pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(ink * 1.4f) * pixels[i].a);
            }
            var result = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            result.SetPixels(pixels);
            result.Apply();
            File.WriteAllBytes(HourglassTexture, result.EncodeToPNG());
            Object.DestroyImmediate(result);
            AssetDatabase.ImportAsset(HourglassTexture);
            var importer = (TextureImporter)AssetImporter.GetAtPath(HourglassTexture);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(HourglassMaterial);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, HourglassMaterial);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HourglassTexture));
            material.SetColor("_BaseColor", ScreenGreen);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
