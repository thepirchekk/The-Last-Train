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

        [Header("Туман в тоннеле")]
        [SerializeField] bool tunnelFog = true;
        [SerializeField] Color fogColor = Color.black;
        [SerializeField, Min(0f)] float fogStart = 20f;
        [Tooltip("Дальше этой дистанции всё чёрное: меньше keepAhead, чтобы край подгрузки не был виден")]
        [SerializeField, Min(1f)] float fogEnd = 150f;
        [Tooltip("За сколько метров от зала станции или депо туман сгущается до полного")]
        [SerializeField, Min(1f)] float fogTransition = 25f;

        /// <summary>Дистанция тумана, при которой он не заметен (зал станции, депо).</summary>
        const float ClearFogDistance = 2000f;

        readonly Dictionary<int, GameObject> _active = new Dictionary<int, GameObject>();
        readonly Stack<GameObject> _pool = new Stack<GameObject>();
        readonly List<int> _release = new List<int>();

        public int ActiveCount => _active.Count;

        const float WallRadius = 2.62f;
        const float WallCenterY = 0.97f;

        [System.Serializable]
        public struct WallSample
        {
            public float height;
            public Vector2 left, right, leftNormal, rightNormal;
        }
        [SerializeField] WallSample[] wallProfile = System.Array.Empty<WallSample>();

        /// <summary>Поза лап на внутренней поверхности импортированной трубы; локальный верх направлен от стены.</summary>
        public Pose WallPose(float distance, float side, float height, float forward = 1f)
        {
            var path = track.EvaluatePose(distance);
            if (wallProfile.Length > 0)
            {
                height = Mathf.Clamp(height, wallProfile[0].height, wallProfile[wallProfile.Length - 1].height);
                int upper = 0;
                while (upper < wallProfile.Length - 1 && wallProfile[upper].height < height)
                    upper++;
                var a = wallProfile[Mathf.Max(0, upper - 1)];
                var b = wallProfile[upper];
                float t = Mathf.InverseLerp(a.height, b.height, height);
                var point = Vector2.Lerp(side < 0f ? a.left : a.right, side < 0f ? b.left : b.right, t);
                var normal = Vector2.Lerp(side < 0f ? a.leftNormal : a.rightNormal, side < 0f ? b.leftNormal : b.rightNormal, t).normalized;
                return new Pose(path.position + path.rotation * new Vector3(point.x, point.y, 0f),
                    Quaternion.LookRotation(path.forward * Mathf.Sign(forward), path.rotation * new Vector3(normal.x, normal.y, 0f)));
            }
            float y = Mathf.Clamp(height - WallCenterY, -WallRadius * .85f, WallRadius * .85f);
            var radial = new Vector3(Mathf.Sign(side) * Mathf.Sqrt(WallRadius * WallRadius - y * y), y, 0f);
            var position = path.position + path.rotation * (radial + Vector3.up * WallCenterY);
            return new Pose(position, Quaternion.LookRotation(path.forward * Mathf.Sign(forward), path.rotation * -radial.normalized));
        }

        /// <summary>Здесь существует стена трубы, а не зал станции или депо.</summary>
        public bool IsTunnel(float distance, float clearance = 0f)
        {
            if (distance - clearance <= tunnelStartDistance || (track != null && distance + clearance >= track.Length))
                return false;
            if (stations == null)
                return true;
            foreach (var station in stations)
            {
                if (station == null)
                    continue;
                float length = station.Config != null ? station.Config.platformLength : 100f;
                if (distance + clearance >= station.StopDistance - length - stationHallPadding
                    && distance - clearance <= station.StopLimit + stationHallPadding)
                    return false;
            }
            return true;
        }

        void Start()
        {
            Refresh();
        }

        void LateUpdate()
        {
            Refresh();
            UpdateFog();
        }

        /// <summary>
        /// Чёрный туман только в тоннеле: скрывает дальний край подгружаемых сегментов.
        /// У залов станций и в депо плавно рассеивается, там дали видно как есть.
        /// </summary>
        void UpdateFog()
        {
            if (!tunnelFog || train == null)
                return;
            var depth = TunnelDepth(train.Distance);
            RenderSettings.fog = depth > 0.001f;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = Mathf.Lerp(ClearFogDistance, fogStart, depth);
            RenderSettings.fogEndDistance = Mathf.Lerp(ClearFogDistance, fogEnd, depth);
        }

        /// <summary>0 — в зале станции или в депо, 1 — в тоннеле дальше fogTransition метров от них.</summary>
        public float TunnelDepth(float distance)
        {
            var depth = Mathf.Clamp01((distance - tunnelStartDistance) / fogTransition);
            if (stations == null)
                return depth;
            foreach (var station in stations)
            {
                if (station == null)
                    continue;
                var length = station.Config != null ? station.Config.platformLength : 100f;
                var hallStart = station.StopDistance - length - stationHallPadding;
                var hallEnd = station.StopLimit + stationHallPadding;
                var outside = Mathf.Max(hallStart - distance, distance - hallEnd, 0f);
                depth = Mathf.Min(depth, Mathf.Clamp01(outside / fogTransition));
            }
            return depth;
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
