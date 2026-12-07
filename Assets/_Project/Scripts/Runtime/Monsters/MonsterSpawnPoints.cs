using System;
using System.Collections.Generic;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Точки спавна вдоль тоннеля (GDD, раздел 11): боковые ходы у стен и вентшахты под сводом.
    /// Расстояния — по пути; точки отсортированы. Гизмо показывают их на сцене.
    /// </summary>
    public sealed class MonsterSpawnPoints : MonoBehaviour
    {
        [Serializable]
        public struct Point
        {
            public float distance;
            [Tooltip("-1 — слева по ходу, +1 — справа")]
            public float side;
            [Tooltip("Вентшахта под сводом вместо бокового хода")]
            public bool ceiling;

            public float Lateral => ceiling ? side * 1.0f : side * 2.25f;
            public float Height => ceiling ? 3.6f : 0.9f;
        }

        [SerializeField] SplineTrack track;
        [SerializeField] Point[] points = Array.Empty<Point>();

        readonly List<Point> _candidates = new List<Point>();

        public int Count => points.Length;

        public void SetPoints(SplineTrack splineTrack, Point[] list)
        {
            track = splineTrack;
            points = list;
            Array.Sort(points, (a, b) => a.distance.CompareTo(b.distance));
        }

        /// <summary>Случайная точка в диапазоне дистанций [min, max] по пути.</summary>
        public bool TryFind(float min, float max, out Point point)
        {
            _candidates.Clear();
            foreach (var p in points)
            {
                if (p.distance >= min && p.distance <= max)
                    _candidates.Add(p);
            }
            if (_candidates.Count == 0)
            {
                point = default;
                return false;
            }

            point = _candidates[UnityEngine.Random.Range(0, _candidates.Count)];
            return true;
        }

        void OnDrawGizmosSelected()
        {
            if (track == null)
                return;
            foreach (var p in points)
            {
                var pose = track.EvaluatePose(p.distance);
                Gizmos.color = p.ceiling ? new Color(0.6f, 0.2f, 1f) : new Color(1f, 0.3f, 0.2f);
                Gizmos.DrawWireSphere(pose.position + pose.rotation * new Vector3(p.Lateral, p.Height, 0f), 0.6f);
            }
        }
    }
}
