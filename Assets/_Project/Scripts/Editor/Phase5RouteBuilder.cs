using System.Collections.Generic;
using System.Linq;
using LastTrain.Config;
using LastTrain.Core;
using LastTrain.Train;
using LastTrain.World;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace LastTrain.EditorTools
{
    /// <summary>
    /// Маршрут Фазы 5 по RouteConfig: сплайн всей линии (депо → 13 станций) с прямыми под платформами,
    /// графбокс-станции из трёх модулей, пул сегментов тоннеля и RouteManager.
    /// </summary>
    static class Phase5RouteBuilder
    {
        const string RoutePath = ProjectPaths.Routes + "/Route_Sokolnicheskaya.asset";
        const string SegmentPrefabPath = ProjectPaths.Prefabs + "/Tunnel Segment (graybox).prefab";
        const float TrackHeight = 1f;
        const float DepotStraightEnd = 30f;
        const float StraightTangent = 12f;
        const float PlatformEdge = 1.45f;
        const float PlatformWidth = 5f;

        // Боковые смещения станций и изгибы перегонов: S-образные кривые, без резких поворотов.
        static readonly float[] StationOffsets = { 0f, 8f, -6f, 4f, -8f, 6f, 0f, -4f, 8f, -6f, 4f, 0f, -5f };
        static readonly float[] Bends = { 6f, -12f, 10f, -10f, 12f, -8f, 10f, -12f, 8f, -10f, 12f, -10f, 8f };
        // На Сокольнической линии по ходу поезда платформы всех станций слева.
        static readonly HashSet<int> RightPlatformStations = new();

        public static void Build()
        {
            var route = AssetDatabase.LoadAssetAtPath<RouteConfig>(RoutePath);
            if (route == null || route.LegCount == 0)
            {
                Debug.LogError($"[Setup] Нет маршрута {RoutePath}");
                return;
            }
            ApplyPlatformSides(route);

            var scene = EditorSceneManager.OpenScene(ProjectPaths.Scene(SceneNames.Metro));
            // Открытие сцены выгружает ассеты без ссылок: маршрут загружаем заново, иначе в RouteManager попадёт пустая ссылка.
            route = AssetDatabase.LoadAssetAtPath<RouteConfig>(RoutePath);
            var train = GameObject.Find("Train").GetComponent<TrainController>();
            var routeGo = GameObject.Find("Route Spline");
            var track = routeGo.GetComponent<SplineTrack>();

            if (GameObject.Find("Stations") == null)
            {
                var stopZ = BuildSpline(routeGo.GetComponent<SplineContainer>(), route);
                track.Build();
                var stations = BuildStations(track, route, stopZ);
                BuildEnd(track);

                var oldTunnel = GameObject.Find("Tunnel (graybox)");
                if (oldTunnel != null)
                    Object.DestroyImmediate(oldTunnel);

                BuildStreamer(track, train, stations);
                BuildRouteManager(route, train, stations);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Setup] Маршрут: {route.LegCount} станций, путь {track.Length:0} м");
        }

        static void ApplyPlatformSides(RouteConfig route)
        {
            for (var i = 0; i < route.LegCount; i++)
            {
                var station = route.GetLeg(i).destination;
                station.platformSide = RightPlatformStations.Contains(station.order) ? DoorSide.Right : DoorSide.Left;
                EditorUtility.SetDirty(station);
            }
        }

        /// <summary>Строит сплайн и возвращает z знаков «СТОП» по станциям.</summary>
        static float[] BuildSpline(SplineContainer container, RouteConfig route)
        {
            var spline = new Spline();
            AddStraight(spline, new float3(0f, TrackHeight, -2f));
            AddStraight(spline, new float3(0f, TrackHeight, DepotStraightEnd));

            var stopZ = new float[route.LegCount];
            var z = 0f;
            var previousX = 0f;
            var previousEnd = DepotStraightEnd;
            for (var i = 0; i < route.LegCount; i++)
            {
                var leg = route.GetLeg(i);
                var station = leg.destination;
                z += leg.segment.plannedLength;
                stopZ[i] = z;

                var x = StationOffsets[i % StationOffsets.Length];
                var platformStart = z - station.platformLength - 20f;
                var platformEnd = z + station.overrunAllowance + 20f;
                var mid = (previousEnd + platformStart) * 0.5f;
                spline.Add(new float3((previousX + x) * 0.5f + Bends[i % Bends.Length], TrackHeight, mid), TangentMode.AutoSmooth);
                AddStraight(spline, new float3(x, TrackHeight, platformStart));
                AddStraight(spline, new float3(x, TrackHeight, platformEnd));
                previousX = x;
                previousEnd = platformEnd;
            }
            AddStraight(spline, new float3(previousX, TrackHeight, previousEnd + 40f));
            container.Spline = spline;
            return stopZ;
        }

        /// <summary>Узел с касательной строго вдоль +Z: отрезок между двумя такими узлами с одинаковым X — прямой.</summary>
        static void AddStraight(Spline spline, float3 position)
        {
            var knot = new BezierKnot(position, new float3(0f, 0f, -StraightTangent), new float3(0f, 0f, StraightTangent), quaternion.identity);
            spline.Add(knot, TangentMode.Continuous);
        }

        static float DistanceAtZ(SplineTrack track, float z)
        {
            float low = 0f, high = track.Length;
            for (var i = 0; i < 40; i++)
            {
                var mid = (low + high) * 0.5f;
                if (track.EvaluatePose(mid).position.z < z)
                    low = mid;
                else
                    high = mid;
            }
            return (low + high) * 0.5f;
        }

        static StationController[] BuildStations(SplineTrack track, RouteConfig route, float[] stopZ)
        {
            var root = GrayboxKit.Empty("Stations", null, Vector3.zero).transform;
            var result = new List<StationController>();
            for (var i = 0; i < route.LegCount; i++)
            {
                var config = route.GetLeg(i).destination;
                var distance = DistanceAtZ(track, stopZ[i]);
                result.Add(BuildStation(root, track, config, distance));
            }
            return result.ToArray();
        }

        static StationController BuildStation(Transform parent, SplineTrack track, StationConfig config, float stopDistance)
        {
            var pose = track.EvaluatePose(stopDistance);
            var go = GrayboxKit.Empty($"Station {config.order:00} {config.displayName}", parent, pose.position, pose.rotation);
            var t = go.transform;
            var s = config.platformSide == DoorSide.Right ? 1f : -1f;
            var accent = GrayboxKit.AccentMaterial(config.order, config.accentColor);

            var length = config.platformLength;
            var platformCenterZ = -length * 0.5f + 3f;
            var hallStart = -length - 6f;
            var hallEnd = config.overrunAllowance + 6f;
            var hallLength = hallEnd - hallStart;
            var hallCenterZ = (hallStart + hallEnd) * 0.5f;
            var farWallX = s * (PlatformEdge + PlatformWidth + 0.3f);
            var trackWallX = -s * 2.6f;

            // Платформа на уровне пола вагона, полоса фирменного цвета у края, светлая зона допуска у знака.
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Platform", t, new Vector3(s * (PlatformEdge + PlatformWidth * 0.5f), -0.55f, platformCenterZ), new Vector3(PlatformWidth, 1.1f, length), GrayboxKit.GraniteMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Edge Stripe", t, new Vector3(s * (PlatformEdge + 0.2f), 0.005f, platformCenterZ), new Vector3(0.25f, 0.01f, length), accent));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Stop Zone", t, new Vector3(s * (PlatformEdge + 0.5f), 0.006f, 0f), new Vector3(0.3f, 0.01f, config.stopTolerance * 2f), GrayboxKit.StationLampMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Track Bed", t, new Vector3(0f, -1.1f, hallCenterZ), new Vector3(3.1f, 0.2f, hallLength), GrayboxKit.ConcreteMaterial));

            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Track Side", t, new Vector3(trackWallX, 1.9f, hallCenterZ), new Vector3(0.4f, 6f, hallLength), GrayboxKit.MarbleMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Wall Platform Side", t, new Vector3(farWallX, 1.9f, hallCenterZ), new Vector3(0.4f, 6f, hallLength), GrayboxKit.MarbleMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Ceiling", t, new Vector3((farWallX + trackWallX) * 0.5f, 4.9f, hallCenterZ), new Vector3(Mathf.Abs(farWallX - trackWallX) + 0.4f, 0.2f, hallLength), GrayboxKit.MarbleMaterial));
            // Торцы зала: стенка со стороны платформы до проёма тоннеля (|x| ≤ 2.4) и перемычка над проёмом.
            var endWallInner = s * 2.4f;
            foreach (var endZ in new[] { hallStart, hallEnd })
            {
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Hall End Side", t, new Vector3((endWallInner + farWallX) * 0.5f, 1.9f, endZ), new Vector3(Mathf.Abs(farWallX - endWallInner), 6f, 0.4f), GrayboxKit.MarbleMaterial));
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Hall End Top", t, new Vector3(0f, 4.4f, endZ), new Vector3(5.2f, 1f, 0.4f), GrayboxKit.MarbleMaterial));
            }

            BuildColumns(t, config, s, length);

            for (var z = -length + 8f; z < 4f; z += 12f)
                Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Ceiling Lamp", t, new Vector3(s * (PlatformEdge + PlatformWidth * 0.5f), 4.75f, z), new Vector3(0.6f, 0.08f, 4f), GrayboxKit.StationLampMaterial));
            AddStationLights(t, s, length);

            // Названия станции на стенах: на путевой стене (лицом к поезду) и на дальней стене за платформой.
            // Лицевая сторона TextMesh — локальная -Z, поворот по Y разворачивает её к центру зала.
            var signs = new List<TextMesh>();
            for (var z = -length + 15f; z < 2f; z += 30f)
            {
                signs.Add(Sign(t, "Name Track Wall", new Vector3(trackWallX + s * 0.22f, 2.6f, z), Quaternion.Euler(0f, -90f * s, 0f), config, accent));
                signs.Add(Sign(t, "Name Platform Wall", new Vector3(farWallX - s * 0.22f, 2.6f, z), Quaternion.Euler(0f, 90f * s, 0f), config, accent));
            }

            // Знак «СТОП» на краю платформы у точки остановки кабины.
            var stopSign = GrayboxKit.Empty("Stop Sign", t, new Vector3(s * (PlatformEdge + 0.35f), 0f, 1.3f)).transform;
            Static(GrayboxKit.Primitive(PrimitiveType.Cylinder, "Pole", stopSign, new Vector3(0f, 0.9f, 0f), new Vector3(0.05f, 0.9f, 0.05f), GrayboxKit.MetalMaterial));
            Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Board", stopSign, new Vector3(0f, 1.95f, 0f), new Vector3(0.5f, 0.32f, 0.04f), GrayboxKit.StopBoardMaterial));
            GrayboxKit.Label("Text", stopSign, new Vector3(0f, 1.95f, -0.03f), Quaternion.identity, "СТОП", 0.012f, Color.white);

            var controller = go.AddComponent<StationController>();
            controller.Configure(config, stopDistance);
            var so = new SerializedObject(controller);
            var array = so.FindProperty("nameSigns");
            array.arraySize = signs.Count;
            for (var i = 0; i < signs.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = signs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        /// <summary>
        /// Станции яркие и контрастные (GDD, раздел 18): фонари каждые 15 м над краем платформы,
        /// включая конец зала, где стоит кабина.
        /// </summary>
        public static void AddStationLights(Transform station, float side, float length)
        {
            for (var z = -length + 5f; z <= 14f; z += 15f)
            {
                var lightGo = GrayboxKit.Empty("Station Light", station, new Vector3(side * 2.5f, 4.2f, z));
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 20f;
                light.intensity = 60f;
                light.color = new Color(1f, 0.95f, 0.85f);
                light.shadows = LightShadows.None;
            }
        }

        /// <summary>Три модуля отделки: квадратные колонны, круглые колонны, арочные пилоны у стены.</summary>
        static void BuildColumns(Transform t, StationConfig config, float s, float length)
        {
            for (var z = -length + 6f; z < 2f; z += 8f)
            {
                switch (config.moduleVariant)
                {
                    case 0:
                        Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Column", t, new Vector3(s * (PlatformEdge + 3.2f), 2.4f, z), new Vector3(0.6f, 4.8f, 0.6f), GrayboxKit.MarbleMaterial));
                        break;
                    case 1:
                        Static(GrayboxKit.Primitive(PrimitiveType.Cylinder, "Column", t, new Vector3(s * (PlatformEdge + 3.2f), 2.4f, z), new Vector3(0.7f, 2.4f, 0.7f), GrayboxKit.MarbleMaterial));
                        break;
                    default:
                        Static(GrayboxKit.Primitive(PrimitiveType.Cube, "Pylon", t, new Vector3(s * (PlatformEdge + PlatformWidth - 0.2f), 2.4f, z), new Vector3(0.8f, 4.8f, 1.6f), GrayboxKit.GraniteMaterial));
                        break;
                }
            }
        }

        static TextMesh Sign(Transform parent, string name, Vector3 position, Quaternion rotation, StationConfig config, string accentMaterial)
        {
            // Подложка вдоль стены (стены зала идут по локальной Z станции).
            var plate = GrayboxKit.Primitive(PrimitiveType.Cube, name + " Plate", parent, position, new Vector3(0.04f, 0.6f, 4.2f), accentMaterial);
            Static(plate);
            var offset = rotation * new Vector3(0f, 0f, -0.03f);
            return GrayboxKit.Label(name, parent, position + offset, rotation, config.displayName, 0.035f, Color.white);
        }

        static void BuildEnd(SplineTrack track)
        {
            var root = GrayboxKit.Empty("Line End", null, Vector3.zero).transform;
            var end = track.EvaluatePose(track.Length);
            var buffer = GrayboxKit.Primitive(PrimitiveType.Cube, "Buffer Stop", root, Vector3.zero, new Vector3(3f, 1.2f, 0.6f), GrayboxKit.GateMaterial);
            buffer.transform.SetPositionAndRotation(end.position + end.rotation * new Vector3(0f, -0.4f, 1.2f), end.rotation);
            var wall = GrayboxKit.Primitive(PrimitiveType.Cube, "End Wall", root, Vector3.zero, new Vector3(5.6f, 5.4f, 0.4f), GrayboxKit.ConcreteMaterial);
            wall.transform.SetPositionAndRotation(end.position + end.rotation * new Vector3(0f, 1.6f, 3f), end.rotation);
            Static(buffer);
            Static(wall);
        }

        static void BuildStreamer(SplineTrack track, TrainController train, StationController[] stations)
        {
            var go = new GameObject("Tunnel Streamer");
            var streamer = go.AddComponent<TunnelStreamer>();
            var so = new SerializedObject(streamer);
            so.FindProperty("track").objectReferenceValue = track;
            so.FindProperty("train").objectReferenceValue = train;
            so.FindProperty("segmentPrefab").objectReferenceValue = GetOrCreateSegmentPrefab();
            var array = so.FindProperty("stations");
            array.arraySize = stations.Length;
            for (var i = 0; i < stations.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = stations[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildRouteManager(RouteConfig route, TrainController train, StationController[] stations)
        {
            var go = new GameObject("Route Manager");
            var manager = go.AddComponent<RouteManager>();
            var so = new SerializedObject(manager);
            so.FindProperty("route").objectReferenceValue = route;
            so.FindProperty("train").objectReferenceValue = train;
            so.FindProperty("doors").objectReferenceValue = train.GetComponentInChildren<TrainDoors>();
            var array = so.FindProperty("stations");
            array.arraySize = stations.Length;
            for (var i = 0; i < stations.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = stations[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Сегмент тоннеля 6 м для пула: рельсы, оболочка, две настенные лампы и аварийный свет.</summary>
        static GameObject GetOrCreateSegmentPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(SegmentPrefabPath);
            if (existing != null)
                return existing;

            const float length = 6.08f;
            var root = new GameObject("Tunnel Segment (graybox)");
            var rails = GrayboxKit.Empty("Rails", root.transform, Vector3.zero).transform;
            foreach (var x in new[] { -0.76f, 0.76f })
                GrayboxKit.Primitive(PrimitiveType.Cube, "Rail", rails, new Vector3(x, -0.92f, 0f), new Vector3(0.07f, 0.15f, length), GrayboxKit.MetalMaterial);

            var shell = GrayboxKit.Empty("Shell", root.transform, Vector3.zero).transform;
            GrayboxKit.Primitive(PrimitiveType.Cube, "Floor", shell, new Vector3(0f, -1.1f, 0f), new Vector3(5.6f, 0.2f, length), GrayboxKit.ConcreteMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Wall L", shell, new Vector3(-2.6f, 1.6f, 0f), new Vector3(0.4f, 5.4f, length), GrayboxKit.ConcreteMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Wall R", shell, new Vector3(2.6f, 1.6f, 0f), new Vector3(0.4f, 5.4f, length), GrayboxKit.ConcreteMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Ceiling", shell, new Vector3(0f, 4.1f, 0f), new Vector3(5.6f, 0.4f, length), GrayboxKit.ConcreteMaterial);

            GrayboxKit.Primitive(PrimitiveType.Cube, "Lamp L", root.transform, new Vector3(-2.38f, 2.2f, 0f), new Vector3(0.06f, 0.12f, 0.3f), GrayboxKit.TunnelLampMaterial);
            GrayboxKit.Primitive(PrimitiveType.Cube, "Lamp R", root.transform, new Vector3(2.38f, 2.2f, 0f), new Vector3(0.06f, 0.12f, 0.3f), GrayboxKit.TunnelLampMaterial);
            var lightGo = GrayboxKit.Empty("Emergency Light", root.transform, new Vector3(2.2f, 2.6f, 0f));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9f;
            light.intensity = 3f;
            light.color = new Color(1f, 0.15f, 0.08f);
            light.shadows = LightShadows.None;

            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, SegmentPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void Static(GameObject go)
        {
            go.isStatic = true;
        }
    }
}
