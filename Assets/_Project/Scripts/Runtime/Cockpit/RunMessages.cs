using LastTrain.Config;
using LastTrain.Monsters;
using LastTrain.World;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>Объявляет начало перегона и прибытие на станцию короткими сообщениями CabMessages.</summary>
    public sealed class RunMessages : MonoBehaviour
    {
        [SerializeField] SegmentManager segments;
        [SerializeField] RouteManager route;

        void Awake()
        {
            if (segments == null)
                segments = FindAnyObjectByType<SegmentManager>();
            if (route == null)
                route = FindAnyObjectByType<RouteManager>();
        }

        void OnEnable()
        {
            if (segments != null)
                segments.SegmentStarted += OnSegmentStarted;
            if (route != null)
                route.StationArrived += OnStationArrived;
        }

        void OnDisable()
        {
            if (segments != null)
                segments.SegmentStarted -= OnSegmentStarted;
            if (route != null)
                route.StationArrived -= OnStationArrived;
        }

        void OnSegmentStarted(int legIndex, SegmentConfig config)
        {
            CabMessages.Show(SegmentText(legIndex));
        }

        void OnStationArrived(StationController station, bool _)
        {
            CabMessages.Show(StationText(station.DisplayName, station.IsFinal), station.IsFinal ? 4f : CabMessages.DefaultDuration);
        }

        public static string SegmentText(int legIndex) => $"ПЕРЕГОН {legIndex + 1}";

        public static string StationText(string stationName, bool isFinal) =>
            isFinal ? stationName.ToUpperInvariant() : $"СТАНЦИЯ «{stationName}»";
    }
}
