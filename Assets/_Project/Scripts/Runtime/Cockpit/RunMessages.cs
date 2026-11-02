using LastTrain.Config;
using LastTrain.Monsters;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>Объявляет начало перегона коротким сообщением CabMessages. Название станции — на экране пульта.</summary>
    public sealed class RunMessages : MonoBehaviour
    {
        [SerializeField] SegmentManager segments;

        void Awake()
        {
            if (segments == null)
                segments = FindAnyObjectByType<SegmentManager>();
        }

        void OnEnable()
        {
            if (segments != null)
                segments.SegmentStarted += OnSegmentStarted;
        }

        void OnDisable()
        {
            if (segments != null)
                segments.SegmentStarted -= OnSegmentStarted;
        }

        void OnSegmentStarted(int legIndex, SegmentConfig config)
        {
            CabMessages.Show(SegmentText(legIndex));
        }

        public static string SegmentText(int legIndex) => $"ПЕРЕГОН {legIndex + 1}";
    }
}
