using LastTrain.Cockpit;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Train;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Сцена Metro для Фазы 4: сплайн пробной трассы (депо → тоннель с плавными поворотами), графбокс-тоннель
    /// с рельсами вдоль сплайна и TrainController на объекте Train. Маршрут со станциями — Фаза 5.
    /// </summary>
    static class Phase4TrackBuilder
    {
        const float SegmentLength = 6f;
        const float TunnelStartDistance = 20.5f;
        const float TrackHeight = 1f;

        // Высота пути — уровень пола кабины; рельсы на 0.92 м ниже.
        static readonly float3[] Knots =
        {
            new(0f, TrackHeight, -2f), new(0f, TrackHeight, 30f), new(0f, TrackHeight, 120f),
            new(12f, TrackHeight, 230f), new(12f, TrackHeight, 330f), new(-8f, TrackHeight, 460f),
            new(-8f, TrackHeight, 560f), new(0f, TrackHeight, 680f)
        };

        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            var train = GameObject.Find("Train");
            if (train == null)
            {
                Debug.LogError("[Setup] В Metro нет Train — сначала выполните Фазу 3");
                return;
            }

            var routeGo = GameObject.Find("Route Spline");
            if (routeGo == null)
            {
                routeGo = new GameObject("Route Spline");
                var container = routeGo.AddComponent<SplineContainer>();
                var spline = new Spline();
                foreach (var knot in Knots)
                    spline.Add(knot, TangentMode.AutoSmooth);
                container.Spline = spline;
                routeGo.AddComponent<SplineTrack>();
            }
            var track = routeGo.GetComponent<SplineTrack>();
            track.Build();

            if (train.GetComponent<TrainController>() == null)
            {
                var controller = train.AddComponent<TrainController>();
                var so = new SerializedObject(controller);
                so.FindProperty("config").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TrainConfig>($"{ProjectPaths.Configs}/TrainConfig.asset");
                so.FindProperty("track").objectReferenceValue = track;
                so.FindProperty("throttleSource").objectReferenceValue = train.GetComponentInChildren<ThrottleLeverController>();
                so.FindProperty("tractionInterlock").objectReferenceValue = train.GetComponentInChildren<TractionInterlock>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var oldTrack = GameObject.Find("Depot Track (graybox)");
            if (oldTrack != null)
                Object.DestroyImmediate(oldTrack);

            // Пол депо только под зданием, дальше пол даёт тоннель.
            var depotFloor = GameObject.Find("Depot Floor (graybox)");
            if (depotFloor != null)
            {
                depotFloor.transform.position = new Vector3(0f, 0f, 3f);
                depotFloor.transform.localScale = new Vector3(1f, 1f, 3f);
            }

            if (GameObject.Find("Tunnel (graybox)") == null)
                BuildTunnel(track);

            // Тоннель освещают фары и редкие лампы, окружение почти чёрное, лёгкий туман.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.035f, 0.035f, 0.045f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.025f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Setup] Metro: трасса {track.Length:0} м, TrainController подключён");
        }

        static void BuildTunnel(SplineTrack track)
        {
            var root = GrayboxKit.Empty("Tunnel (graybox)", null, Vector3.zero).transform;
            var rails = GrayboxKit.Empty("Rails", root, Vector3.zero).transform;
            var shell = GrayboxKit.Empty("Shell", root, Vector3.zero).transform;
            var lamps = GrayboxKit.Empty("Lamps", root, Vector3.zero).transform;

            var index = 0;
            for (var start = 0f; start < track.Length; start += SegmentLength, index++)
            {
                var length = Mathf.Min(SegmentLength, track.Length - start);
                var pose = track.EvaluatePose(start + length * 0.5f);
                var segmentLength = length + 0.08f;

                foreach (var side in new[] { -0.76f, 0.76f })
                    Place(PrimitiveType.Cube, "Rail", rails, pose, new Vector3(side, -0.92f, 0f), new Vector3(0.07f, 0.15f, segmentLength), GrayboxKit.MetalMaterial);

                if (start + length <= TunnelStartDistance)
                    continue;

                Place(PrimitiveType.Cube, "Floor", shell, pose, new Vector3(0f, -1.1f, 0f), new Vector3(5.6f, 0.2f, segmentLength), GrayboxKit.ConcreteMaterial);
                Place(PrimitiveType.Cube, "Wall L", shell, pose, new Vector3(-2.6f, 1.6f, 0f), new Vector3(0.4f, 5.4f, segmentLength), GrayboxKit.ConcreteMaterial);
                Place(PrimitiveType.Cube, "Wall R", shell, pose, new Vector3(2.6f, 1.6f, 0f), new Vector3(0.4f, 5.4f, segmentLength), GrayboxKit.ConcreteMaterial);
                Place(PrimitiveType.Cube, "Ceiling", shell, pose, new Vector3(0f, 4.1f, 0f), new Vector3(5.6f, 0.4f, segmentLength), GrayboxKit.ConcreteMaterial);

                // Тусклые настенные лампы каждые 30 м (только эмиссия) и красная аварийная лампа со светом каждые 120 м.
                if (index % 5 == 0)
                {
                    var side = index % 10 == 0 ? -2.38f : 2.38f;
                    Place(PrimitiveType.Cube, "Wall Lamp", lamps, pose, new Vector3(side, 2.2f, 0f), new Vector3(0.06f, 0.12f, 0.3f), GrayboxKit.TunnelLampMaterial);
                }
                if (index % 20 == 10)
                {
                    var lightGo = GrayboxKit.Empty("Emergency Light", lamps, pose.position + pose.rotation * new Vector3(2.2f, 2.6f, 0f));
                    var light = lightGo.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 9f;
                    light.intensity = 3f;
                    light.color = new Color(1f, 0.15f, 0.08f);
                    light.shadows = LightShadows.None;
                }
            }

            var end = track.EvaluatePose(track.Length);
            Place(PrimitiveType.Cube, "Buffer Stop", root, end, new Vector3(0f, -0.4f, 1.2f), new Vector3(3f, 1.2f, 0.6f), GrayboxKit.GateMaterial);
            Place(PrimitiveType.Cube, "End Wall", root, end, new Vector3(0f, 1.6f, 3f), new Vector3(5.6f, 5.4f, 0.4f), GrayboxKit.ConcreteMaterial);
        }

        static void Place(PrimitiveType type, string name, Transform parent, Pose pose, Vector3 localOffset, Vector3 scale, string material)
        {
            var go = GrayboxKit.Primitive(type, name, parent, Vector3.zero, scale, material);
            go.transform.SetPositionAndRotation(pose.position + pose.rotation * localOffset, pose.rotation);
            go.isStatic = true;
        }
    }
}
