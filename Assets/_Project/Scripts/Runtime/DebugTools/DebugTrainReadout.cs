using System.Text;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Отладочное табло Фазы 4 в кабине: скорость, положение рукоятки, путь, ускорение, бдительность.
    /// Настоящие приборы появятся в Фазе 12.
    /// </summary>
    public sealed class DebugTrainReadout : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField] TrainController train;
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        float _nextRefresh;
        readonly StringBuilder _text = new();

        TrainHull _hull;
        LastTrain.Monsters.SegmentManager _segments;
        LastTrain.Motion.MotionPlatformAdapter _motion;

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
            _hull = GetComponentInParent<TrainHull>();
        }

        void Start()
        {
            // Менеджер перегонов — объект сцены, табло — в префабе кабины.
            _segments = FindAnyObjectByType<LastTrain.Monsters.SegmentManager>();
            _motion = FindAnyObjectByType<LastTrain.Motion.MotionPlatformAdapter>();
        }

        void Update()
        {
            if (label == null || train == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;

            _text.Clear();
            _text.Append("SPEED ").Append(train.SpeedKmh.ToString("0")).Append(" km/h   ")
                .Append(ThrottleNotch.Label(train.Notch)).AppendLine();
            _text.Append("DIST ").Append(train.Distance.ToString("0")).Append(" m   LEFT ")
                .Append(train.RemainingDistance.ToString("0")).Append(" m").AppendLine();
            _text.Append("ACC ").Append(train.Acceleration.ToString("+0.00;-0.00")).Append(" m/s2");
            if (_hull != null && _hull.Health != null)
                _text.Append("   HULL ").Append((_hull.Health.Fraction * 100f).ToString("0")).Append('%');
            if (!train.TractionAllowed)
                _text.Append("   TRACTION LOCKED");
            if (train.DeadmanBraking)
                _text.Append("   DEADMAN BRAKE");
            if (train.ProtectionBraking)
                _text.Append("   END OF TRACK");
            if (_segments != null && _segments.LegIndex >= 0)
            {
                var leg = _segments.Current;
                _text.AppendLine().Append("LEG ").Append(_segments.LegIndex + 1);
                if (leg != null)
                    _text.Append(" STAGE ").Append(leg.stage).Append(leg.isQuiet ? " QUIET" : $" C{leg.crawlerCount} B{leg.bruteCount} MAX{leg.maxActive}");
                _text.Append(_segments.SegmentActive ? $"  SPAWNED {_segments.SpawnedThisLeg}/{_segments.Planned}" : "  AT STATION")
                    .Append("  ACTIVE ").Append(LastTrain.Monsters.MonsterController.Active.Count);
            }
            if (_motion != null && _motion.Platform != null)
            {
                _text.AppendLine().Append("MOTION ").Append(_motion.Platform.DisplayName)
                    .Append(_motion.Platform.IsConnected ? "" : " OFFLINE")
                    .Append("  P ").Append(_motion.Pitch.ToString("+0.0;-0.0")).Append("  R ").Append(_motion.Roll.ToString("+0.0;-0.0"))
                    .Append(_motion.NeutralRequested ? "  NEUTRAL" : "");
            }
            label.text = _text.ToString();
        }
    }
}
