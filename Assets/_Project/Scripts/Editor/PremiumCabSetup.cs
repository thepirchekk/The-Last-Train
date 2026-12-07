using System;
using System.IO;
using System.Linq;
using LastTrain.Cockpit;
using LastTrain.Tools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LastTrain.EditorTools
{
    /// <summary>Installs the Blender interior without replacing gameplay components or their event bindings.</summary>
    public static class PremiumCabSetup
    {
        const string PrefabPath = Phase3CabBuilder.CabPrefabPath;
        const string Output = ".tmp/cab-premium";

        [MenuItem("Last Train/Art/Apply Premium Cab")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before changing the cab.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            StationArtLibrary.ApplyCab();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Configure(root.transform);
                Validate(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            PolySubwayArt.ApplyFont();
            root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                // The long engraved word must fit within its narrow factory faceplate.
                var informantLabel = root.transform.Find("Tools Console/Button_informant/Label").GetComponent<TextMesh>();
                informantLabel.characterSize = .0011f;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();

            // The main-menu cab is an unpacked copy, so refresh its geometry too.
            MainMenuCabSetup.Run();
            AssetDatabase.SaveAssets();
            Preview();
            Debug.Log("[PremiumCab] Installed in gameplay and main menu; controls validated.");
        }

        static void Configure(Transform cab)
        {
            // Keep graybox collision and the underframe; only renderers are replaced by Blender geometry.
            var shell = cab.Find("Shell");
            foreach (var renderer in shell.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            SetPanel(cab, "Startup Console", 0f, .49f, 0f);
            cab.Find("Startup Console").SetLocalPositionAndRotation(new Vector3(0f, .805f, .49f), Quaternion.Euler(-20f, 0f, 0f));
            SetPanel(cab, "Tools Console", .38f, .40f, 38f);
            SetPanel(cab, "Door Console", -.38f, .40f, -38f);
            cab.Find("Throttle Pedestal").localPosition = new Vector3(-.19f, 0f, .27f);
            var tools = cab.Find("Tools Console");
            MoveButton(cab, "shock", tools, new Vector3(-.11f, 0f, 0f));
            MoveButton(cab, "horn", tools, Vector3.zero);
            MoveButton(cab, "informant", tools, new Vector3(.11f, 0f, 0f));
            // Preserve the playing indicator and its serialized InformantSystem reference.
            var informLamp = cab.Find("Informant Panel/Lamp_Informant") ?? tools.Find("Lamp_Informant");
            informLamp.SetParent(tools, false);
            informLamp.localPosition = new Vector3(.11f, -.010f, .06f);
            informLamp.localRotation = Quaternion.identity;
            cab.Find("Informant Panel").gameObject.SetActive(false);
            tools.Find("Lamp_ShockReady").localPosition = new Vector3(-.11f, -.010f, .06f);
            foreach (var id in new[] { "shock", "horn", "informant" })
            {
                var text = tools.Find("Button_" + id + "/Label");
                text.localPosition = new Vector3(0f, -.0115f, -.058f);
            }
            var startupRoot = cab.Find("Startup Console");
            var startupLamps = new[] { "Lamp_MainPower", "Lamp_ControlCircuits", "Lamp_BrakeRelease" };
            for (var i = 0; i < startupLamps.Length; i++)
                startupRoot.Find(startupLamps[i]).localPosition = new Vector3(-.13f + i * .13f, -.010f, .04f);
            startupRoot.Find("Lamp_Ready").localPosition = new Vector3(.185f, -.010f, .09f);
            startupRoot.Find("Lamp_Ready").localScale = Vector3.one * .55f;
            startupRoot.Find("Ready Label").localPosition = new Vector3(.185f, -.0115f, .07f);
            startupRoot.Find("Ready Label").GetComponent<TextMesh>().anchor = TextAnchor.MiddleCenter;
            MoveButton(cab, "door_open_left", cab.Find("Door Console"), new Vector3(-.11f, 0f, 0f));
            MoveButton(cab, "door_close_left", cab.Find("Door Console"), Vector3.zero);

            foreach (var id in new[] { "door_open_right", "door_close_right" })
            {
                var rightButton = cab.Find("Door Console/Button_" + id);
                if (rightButton != null)
                    Object.DestroyImmediate(rightButton.gameObject);
            }
            var panel = cab.Find("Door Console");
            var label = panel.Find("Reserve Toggle Label");
            if (label == null)
            {
                var text = GrayboxKit.Label("Reserve Toggle Label", panel, new Vector3(.11f, -.0115f, -.026f),
                    Quaternion.Euler(90f, 0f, 0f), "РЕЗЕРВ", .0015f, new Color(.42f, .41f, .37f));
                text.anchor = TextAnchor.UpperCenter;
            }
            panel.Find("Reserve Toggle Label").localPosition = new Vector3(.11f, -.0115f, -.026f);

            // Better metal and polymer finishes on the original moving button caps.
            var metal = AssetDatabase.LoadAssetAtPath<Material>(ProjectPaths.Art + "/Cab/M_Cab_Aluminium.mat");
            var lens = ButtonMaterial();
            var roundedCap = RoundedCap();
            foreach (var button in cab.GetComponentsInChildren<CockpitButton>(true))
            {
                var housing = button.transform.Find("Housing");
                if (housing != null) housing.GetComponent<Renderer>().sharedMaterial = metal;
                var cap = button.transform.Find("Cap");
                if (cap != null)
                {
                    cap.GetComponent<Renderer>().sharedMaterial = lens;
                    cap.GetComponent<MeshFilter>().sharedMesh = roundedCap;
                }
                var settings = new SerializedObject(button);
                settings.FindProperty("color").colorValue = ButtonColour(button.Id);
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            // Remove only obsolete slab/base visuals, never the interactive objects themselves.
            foreach (var group in new[] { "Startup Console", "Tools Console", "Door Console", "Informant Panel" })
                foreach (var part in new[] { "Slab", "Base", "Stand" })
                {
                    var t = cab.Find(group + "/" + part);
                    if (t != null) t.gameObject.SetActive(false);
                }
        }

        static void MoveButton(Transform cab, string id, Transform parent, Vector3 position)
        {
            var button = cab.GetComponentsInChildren<CockpitButton>(true).Single(b => b.Id == id);
            button.transform.SetParent(parent, false);
            button.transform.SetLocalPositionAndRotation(position, Quaternion.identity);
        }

        static Color ButtonColour(string id) => id switch
        {
            "main_power" or "door_close_left" => new Color(.34f, .055f, .035f),
            "shock" => new Color(.40f, .045f, .025f),
            "control_circuits" => new Color(.48f, .32f, .055f),
            "brake_release_ready" or "door_open_left" => new Color(.055f, .25f, .11f),
            "horn" => new Color(.50f, .24f, .045f),
            "informant" => new Color(.055f, .17f, .32f),
            _ => new Color(.20f, .22f, .23f)
        };

        static Material ButtonMaterial()
        {
            const string path = ProjectPaths.Art + "/Cab/M_Cab_ButtonLens.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", .08f);
            material.SetFloat("_Smoothness", .76f);
            material.SetFloat("_SpecularHighlights", 1f);
            material.SetFloat("_EnvironmentReflections", 1f);
            material.DisableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Rounded lens, with the exact same outer radius, cap height and stroke as the old moving part.
        static Mesh RoundedCap()
        {
            const string path = ProjectPaths.Art + "/Cab/ButtonLens.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            const int sides = 64;
            var profile = new[] { new Vector2(.001f, -1f), new Vector2(.43f, -1f),
                new Vector2(.48f, -.85f), new Vector2(.50f, -.55f), new Vector2(.50f, .25f),
                new Vector2(.49f, .50f), new Vector2(.46f, .72f), new Vector2(.40f, .86f),
                new Vector2(.28f, .96f), new Vector2(.001f, 1f) };
            var vertices = new Vector3[profile.Length * sides];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(profile.Length - 1) * sides * 6];
            for (var row = 0; row < profile.Length; row++)
                for (var side = 0; side < sides; side++)
                {
                    var angle = side * Mathf.PI * 2f / sides;
                    var i = row * sides + side;
                    vertices[i] = new Vector3(Mathf.Cos(angle) * profile[row].x, profile[row].y, Mathf.Sin(angle) * profile[row].x);
                    uv[i] = new Vector2((float)side / sides, (float)row / (profile.Length - 1));
                }
            var index = 0;
            for (var row = 0; row < profile.Length - 1; row++)
                for (var side = 0; side < sides; side++)
                {
                    var a = row * sides + side; var b = row * sides + (side + 1) % sides;
                    var c = a + sides; var d = b + sides;
                    triangles[index++] = a; triangles[index++] = c; triangles[index++] = b;
                    triangles[index++] = b; triangles[index++] = c; triangles[index++] = d;
                }
            mesh = new Mesh { name = "Rounded industrial button lens", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void SetPanel(Transform cab, string name, float x, float forward, float yaw)
        {
            var panel = cab.Find(name);
            if (panel == null) throw new InvalidOperationException("Missing control panel " + name);
            panel.SetLocalPositionAndRotation(new Vector3(x, .756f, forward), Quaternion.Euler(0f, yaw, 0f));
        }

        static void Validate(GameObject root)
        {
            var buttons = root.GetComponentsInChildren<CockpitButton>(true);
            foreach (var id in new[] { "main_power", "control_circuits", "brake_release_ready", "shock", "horn", "informant", "door_open_left", "door_close_left" })
                if (buttons.Count(b => b.Id == id && b.gameObject.activeInHierarchy) != 1)
                    throw new InvalidOperationException("Missing or duplicate active control " + id);
            if (buttons.Any(b => b.Id == "door_open_right" || b.Id == "door_close_right"))
                throw new InvalidOperationException("A removed right-door button still exists.");
            foreach (var id in new[] { "door_open_left", "door_close_left" })
            {
                var button = buttons.Single(b => b.Id == id);
                if (button.onPressed.GetPersistentEventCount() != 1 || button.onPressed.GetPersistentTarget(0) == null)
                    throw new InvalidOperationException("Door event binding lost: " + id);
            }
            RequireReference(root.GetComponent<InformantSystem>(), "informButton", buttons.Single(b => b.Id == "informant"));
            RequireReference(root.GetComponent<ShockSystem>(), "shockButton", buttons.Single(b => b.Id == "shock"));
            RequireReference(root.GetComponent<HornSystem>(), "hornButton", buttons.Single(b => b.Id == "horn"));
            var startup = new SerializedObject(root.GetComponent<StartupSequenceController>());
            var steps = startup.FindProperty("steps");
            if (steps.arraySize != 3) throw new InvalidOperationException("Startup steps changed.");
            for (var i = 0; i < steps.arraySize; i++)
                if (steps.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue == null)
                    throw new InvalidOperationException("Startup button reference lost.");
            var row = new[] { "shock", "horn", "informant" }.Select(id => buttons.Single(b => b.Id == id).transform).ToArray();
            if (row.Any(t => t.parent != root.transform.Find("Tools Console") || Mathf.Abs(t.localPosition.z) > .0001f)
                || Vector3.Distance((row[0].position + row[2].position) * .5f, row[1].position) > .0001f)
                throw new InvalidOperationException("Tools and informant must form one evenly spaced edge-aligned row.");
            if (Mathf.Abs(buttons.Single(b => b.Id == "door_open_left").transform.localPosition.z -
                buttons.Single(b => b.Id == "door_close_left").transform.localPosition.z) > .0001f)
                throw new InvalidOperationException("Door buttons must form one straight row in their local frame.");
            if (Mathf.Abs(Vector3.Dot(root.transform.Find("Tools Console").right, root.transform.forward)) < .5f ||
                Mathf.Abs(Vector3.Dot(root.transform.Find("Door Console").right, root.transform.forward)) < .5f)
                throw new InvalidOperationException("Both side rows must run diagonally along the desk edges.");
            foreach (var name in new[] { "Tools Console", "Door Console" })
            {
                var group = root.transform.Find(name);
                if (Vector3.Angle(group.up, root.transform.up) > .01f)
                    throw new InvalidOperationException("Controls must be flush with the desk.");
            }
            if (Mathf.Abs(Vector3.Angle(root.transform.Find("Startup Console").up, root.transform.up) - 20f) > .01f)
                throw new InvalidOperationException("The central startup bank must incline towards the driver by 20 degrees.");
            // Blender boot half-width .065 m; central riser starts at x=-.23 m.
            var leverGap = .414f - (root.transform.Find("Throttle Pedestal").localPosition.z + .095f);
            if (leverGap < .025f)
                throw new InvalidOperationException("Throttle boot intersects the central riser or leaves insufficient clearance.");
            Debug.Log($"[PremiumCab] Throttle-to-riser clearance: {leverGap * 1000f:0} mm.");
            if (Mathf.Abs(root.transform.Find("Startup Console").localPosition.x) > .0001f ||
                Mathf.Abs(root.transform.Find("Tools Console").localPosition.x + root.transform.Find("Door Console").localPosition.x) > .0001f)
                throw new InvalidOperationException("The original side groups must be balanced about the seat centre.");
            Debug.Log("[PremiumCab] Validation passed: 8 functional controls, 2 left-door events, startup, tools and informant bindings. Both right-door buttons removed.");
        }

        static void RequireReference(Object component, string field, Object expected)
        {
            if (component == null || new SerializedObject(component).FindProperty(field).objectReferenceValue != expected)
                throw new InvalidOperationException("Lost control reference: " + field);
        }

        /// <summary>Offline visual check from the seated eye point. Never enters Play Mode or starts the motion platform.</summary>
        public static void Preview()
        {
            Directory.CreateDirectory(Output);
            var previousScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cab = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            // Static preview colours otherwise get applied in CockpitButton.Awake, which is Play Mode only.
            foreach (var button in cab.GetComponentsInChildren<CockpitButton>(true))
            {
                var data = new SerializedObject(button);
                var r = data.FindProperty("capRenderer").objectReferenceValue as Renderer;
                if (r == null) continue;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", data.FindProperty("color").colorValue);
                r.SetPropertyBlock(block);
            }
            cab.transform.Find("Screen Menu").gameObject.SetActive(false);
            SetText(cab.transform, "Main Instruments/Speed", "38");
            SetText(cab.transform, "Station Display/Text", "СОКОЛЬНИКИ\nДО СТАНЦИИ 240 М");
            SetText(cab.transform, "Passenger Display", "ПАССАЖИРЫ  24");
            SetText(cab.transform, "Hint Display", "ГОТОВ");
            SetText(cab.transform, "Status Screen", "РАЗРЯД  III\nВОЗДУХ  85%\nДВЕРИ ЗАКРЫТЫ\nКРЫША ЧИСТА");
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .46f, .5f);
            var light = new GameObject("Preview key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var camera = new GameObject("Preview camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .065f, .075f);
            camera.nearClipPlane = .025f;
            Capture(camera, new Vector3(0f, 1.2f, 0f), new Vector3(0f, .83f, .60f), 82f, "unity-driver.png");
            Capture(camera, new Vector3(.0f, 1.48f, -.48f), new Vector3(0f, .69f, .45f), 73f, "unity-overview.png");
            Object.DestroyImmediate(cab);
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previousScene) ? ProjectPaths.Scene("Metro") : previousScene);
        }

        static void SetText(Transform cab, string path, string value)
        {
            var t = cab.Find(path);
            if (t != null && t.TryGetComponent<TextMesh>(out var text)) text.text = value;
        }

        static void Capture(Camera camera, Vector3 eye, Vector3 target, float fov, string filename)
        {
            camera.transform.position = eye;
            camera.transform.LookAt(target);
            camera.fieldOfView = fov;
            var rt = new RenderTexture(1600, 1100, 24);
            camera.targetTexture = rt;
            camera.Render();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var pixels = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(Output, filename), pixels.EncodeToPNG());
            RenderTexture.active = old;
            camera.targetTexture = null;
            Object.DestroyImmediate(pixels);
            rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
