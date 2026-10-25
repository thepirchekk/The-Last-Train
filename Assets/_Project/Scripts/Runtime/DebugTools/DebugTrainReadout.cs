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

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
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
            if (!train.TractionAllowed)
                _text.Append("   TRACTION LOCKED");
            if (train.DeadmanBraking)
                _text.Append("   DEADMAN BRAKE");
            if (train.ProtectionBraking)
                _text.Append("   END OF TRACK");
            label.text = _text.ToString();
        }
    }
}
