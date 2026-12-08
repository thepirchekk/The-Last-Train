using System;
using System.Linq;
using LastTrain.Monsters;
using LastTrain.Train;
using LastTrain.World;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

namespace LastTrain.EditorTools
{
    public static class CurvedTunnelSetup
    {
        // Run once on the existing route: preserve hand-built station geometry and gameplay links.
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Metro.unity");
            if (GameObject.Find("Curved tunnel upgrade") != null)
                throw new InvalidOperationException("Curved route already applied; restore the backup before rebuilding.");
            var track = UnityEngine.Object.FindAnyObjectByType<SplineTrack>();
            track.Build();
            var container = track.GetComponent<SplineContainer>();
            var spline = container.Spline;
            var stations = UnityEngine.Object.FindObjectsByType<StationController>(FindObjectsSortMode.None);
            var stationZ = stations.Select(s => track.EvaluatePose(s.StopDistance).position.z).ToArray();
            var spawns = UnityEngine.Object.FindAnyObjectByType<MonsterSpawnPoints>();
            var data = new SerializedObject(spawns).FindProperty("points");
            var points = new MonsterSpawnPoints.Point[data.arraySize];
            var spawnZ = new float[data.arraySize];
            for (int i = 0; i < points.Length; i++)
            {
                var p = data.GetArrayElementAtIndex(i);
                float d = p.FindPropertyRelative("distance").floatValue;
                spawnZ[i] = track.EvaluatePose(d).position.z;
                points[i] = new MonsterSpawnPoints.Point { distance = d,
                    side = p.FindPropertyRelative("side").floatValue,
                    ceiling = p.FindPropertyRelative("ceiling").boolValue };
            }
            int[] legs = { 1, 3, 5, 8, 10 };
            if (spline.Count != 42) throw new InvalidOperationException("Unexpected route layout; aborting.");
            foreach (int leg in legs)
            {
                int index = 2 + leg * 3;
                var knot = spline[index];
                float center = (spline[index - 1].Position.x + spline[index + 1].Position.x) * .5f;
                knot.Position.x = center + Mathf.Clamp((knot.Position.x - center) * 3f, -36f, 36f);
                spline[index] = knot;
            }
            foreach (int leg in legs)
            {
                int index = 2 + leg * 3;
                // Rotate the up vector without rotating the path's world-space tangent handles.
                spline.SetTangentMode(index, TangentMode.Broken);
                var knot = spline[index];
                var roll = quaternion.AxisAngle(new float3(0, 0, 1), math.radians(leg % 2 == 0 ? 12f : -12f));
                knot.TangentIn = math.rotate(math.inverse(roll), knot.TangentIn);
                knot.TangentOut = math.rotate(math.inverse(roll), knot.TangentOut);
                knot.Rotation = math.mul(knot.Rotation, roll);
                spline[index] = knot;
            }
            track.Build();
            for (int i = 0; i < stations.Length; i++)
            {
                float d = DistanceAtZ(track, stationZ[i]);
                var pose = track.EvaluatePose(d);
                if (Vector3.Distance(pose.position, stations[i].transform.position) > .05f
                    || Vector3.Angle(pose.rotation * Vector3.up, Vector3.up) > .1f)
                    throw new InvalidOperationException("Station moved or banked: " + stations[i].name);
                stations[i].Configure(stations[i].Config, d);
            }
            for (int i = 0; i < points.Length; i++) points[i].distance = DistanceAtZ(track, spawnZ[i]);
            spawns.SetPoints(track, points);
            new GameObject("Curved tunnel upgrade");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CurvedTunnel] Saved 5 stronger bends, 12-degree banking, level stations and remapped spawn distances. Length=" + track.Length);
        }

        static float DistanceAtZ(SplineTrack track, float z)
        {
            float lo = 0, hi = track.Length;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * .5f;
                if (track.EvaluatePose(mid).position.z < z) lo = mid; else hi = mid;
            }
            return (lo + hi) * .5f;
        }
    }
}
