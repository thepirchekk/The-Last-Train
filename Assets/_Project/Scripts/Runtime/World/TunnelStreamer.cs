using System.Collections.Generic;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.World
{
    /// <summary>
    /// Модульный тоннель вокруг поезда из пула сегментов: вся линия — километры пути,
    /// а в сцене одновременно существуют только сегменты рядом с поездом (GDD, разделы 18 и 21).
    /// В залах станций и в депо стены тоннеля скрываются, рельсы остаются.
    /// </summary>
    public sealed class TunnelStreamer : MonoBehaviour
    {
        [SerializeField] SplineTrack track;
        [SerializeField] TrainController train;
        [SerializeField] GameObject segmentPrefab;
        [SerializeField, Min(1f)] float segmentLength = 6f;
        [SerializeField, Min(0f)] float keepBehind = 60f;
        [SerializeField, Min(10f)] float keepAhead = 220f;
        [Tooltip("До этой дистанции (депо) стены тоннеля не строятся")]
        [SerializeField, Min(0f)] float tunnelStartDistance = 20.5f;
        [SerializeField] StationController[] stations;
        [Tooltip("Зал станции длиннее платформы на столько метров с каждой стороны (совпадает с геометрией зала)")]
        [SerializeField, Min(0f)] float stationHallPadding = 6f;
        [SerializeField, Min(1)] int lampEvery = 5;
        [SerializeField, Min(1)] int emergencyLightEvery = 20;

        [Header("Детали тоннеля (Фаза 15): доля сегментов")]
        [SerializeField, Range(0f, 0.3f)] float passageChance = 0.06f;
        [SerializeField, Range(0f, 0.3f)] float ventChance = 0.05f;
        [SerializeField, Range(0f, 0.3f)] float labChance = 0.025f;

        readonly Dictionary<int, GameObject> _active = new();
        readonly Stack<GameObject> _pool = new();
        readonly List<int> _release = new();

        public int ActiveCount => _active.Count;

        void Start()
        {
            Refresh();
        }

        void LateUpdate()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (track == null || train == null || segmentPrefab == null)
                return;

            var first = Mathf.Max(0, Mathf.FloorToInt((train.Distance - keepBehind) / segmentLength));
            var last = Mathf.Min(Mathf.CeilToInt(track.Length / segmentLength) - 1, Mathf.FloorToInt((train.Distance + keepAhead) / segmentLength));

            _release.Clear();
            foreach (var index in _active.Keys)
            {
                if (index < first || index > last)
                    _release.Add(index);
            }
            foreach (var index in _release)
            {
                var segment = _active[index];
                _active.Remove(index);
                segment.SetActive(false);
                _pool.Push(segment);
            }

            for (var index = first; index <= last; index++)
            {
                if (!_active.ContainsKey(index))
                    _active[index] = Spawn(index);
            }
        }

        GameObject Spawn(int index)
        {
            var segment = _pool.Count > 0 ? _pool.Pop() : Instantiate(segmentPrefab, transform);
            var start = index * segmentLength;
            var pose = track.EvaluatePose(start + segmentLength * 0.5f);
            segment.transform.SetPositionAndRotation(pose.position, pose.rotation);

            var shell = start + segmentLength > tunnelStartDistance && !InStationHall(start);
            SetChildActive(segment, "Shell", shell);
            SetChildActive(segment, "Lamp L", shell && index % lampEvery == 0 && index / lampEvery % 2 == 0);
            SetChildActive(segment, "Lamp R", shell && index % lampEvery == 0 && index / lampEvery % 2 == 1);
            SetChildActive(segment, "Emergency Light", shell && index % emergencyLightEvery == emergencyLightEvery / 2);
            // Детали выбираются по номеру сегмента, поэтому тоннель одинаков при каждом проезде и в каждой поездке.
            var roll = DetailRoll(index);
            SetChildActive(segment, "Detail Passage", shell && roll < passageChance);
            SetChildActive(segment, "Detail Vent", shell && roll >= passageChance && roll < passageChance + ventChance);
            SetChildActive(segment, "Detail Lab", shell && roll >= passageChance + ventChance && roll < passageChance + ventChance + labChance);
            segment.SetActive(true);
            return segment;
        }

        bool InStationHall(float segmentStart)
        {
            if (stations == null)
                return false;
            var segmentEnd = segmentStart + segmentLength;
            foreach (var station in stations)
            {
                if (station == null)
                    continue;
                // Скрываем только сегменты целиком внутри зала, чтобы между залом и тоннелем не было щели.
                var length = station.Config != null ? station.Config.platformLength : 100f;
                var hallStart = station.StopDistance - length - stationHallPadding;
                var hallEnd = station.StopLimit + stationHallPadding;
                if (segmentStart >= hallStart && segmentEnd <= hallEnd)
                    return true;
            }
            return false;
        }

        /// <summary>Детерминированное псевдослучайное число 0..1 для сегмента (перемешивание битов, без System.Random).</summary>
        public static float DetailRoll(int index)
        {
            unchecked
            {
                var h = (uint)index;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        static void SetChildActive(GameObject segment, string child, bool active)
        {
            var t = segment.transform.Find(child);
            if (t != null && t.gameObject.activeSelf != active)
                t.gameObject.SetActive(active);
        }
    }
}
