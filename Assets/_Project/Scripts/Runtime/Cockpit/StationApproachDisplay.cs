using System.Text;
using LastTrain.Train;
using LastTrain.World;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Прибор подъезда к станции (RoadMap, Фаза 5): следующая станция, расстояние до знака «СТОП»
    /// и подсказка, какой ступенью тормозить, чтобы встать в допуск. Лампа «ТОРМОЗ» мигает, когда пора тормозить.
    /// </summary>
    public sealed class StationApproachDisplay : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField] IndicatorLamp brakeLamp;
        [SerializeField] RouteManager route;
        [SerializeField] TrainController train;
        [Tooltip("С какого требуемого замедления показывать подсказку торможения, м/с²")]
        [SerializeField, Min(0f)] float hintThreshold = 0.3f;
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        float _nextRefresh;
        readonly StringBuilder _text = new();

        void Start()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
            // Маршрут — объект сцены, кабина — префаб: связываем один раз при старте.
            if (route == null)
                route = FindAnyObjectByType<RouteManager>();
        }

        void Update()
        {
            if (route == null || train == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;

            var station = route.Current;
            _text.Clear();
            var brakeHint = false;
            if (station == null || route.Phase == StationPhase.Completed)
            {
                _text.Append("ROUTE COMPLETE");
            }
            else
            {
                _text.Append(station.IsFinal ? "FINAL: " : "NEXT: ").AppendLine(station.DisplayName);
                var distance = route.DistanceToStop;
                if (distance >= 0f)
                    _text.Append("STOP IN ").Append(distance.ToString(distance < 20f ? "0.0" : "0")).Append(" m");
                else
                    _text.Append("OVERRUN +").Append((-distance).ToString("0.0")).Append(" m");
                _text.Append("   DOORS ").AppendLine(station.PlatformSide == DoorSide.Right ? "RIGHT" : "LEFT");
                _text.Append(Hint(station, distance, out brakeHint));
            }

            if (label != null)
                label.text = _text.ToString();
            if (brakeLamp != null)
                brakeLamp.SetMode(brakeHint ? LampMode.Blink : LampMode.Off);
        }

        string Hint(StationController station, float distance, out bool brakeHint)
        {
            brakeHint = false;
            switch (route.Phase)
            {
                case StationPhase.Boarding:
                    return "BOARDING - CLOSE DOORS TO DEPART";
                case StationPhase.Creeping when !train.IsStopped || route.CurrentQuality == StopQuality.Short:
                    return "CREEP TO STOP SIGN";
            }

            var quality = route.CurrentQuality;
            if (train.IsStopped && quality is StopQuality.Precise or StopQuality.Overrun)
                return quality == StopQuality.Precise ? "IN ZONE - OPEN DOORS" : "OVERRUN - OPEN DOORS (SLOW BOARDING)";
            if (distance <= 0f || train.IsStopped)
                return string.Empty;

            var config = train.Config;
            var needed = train.Speed * train.Speed / (2f * Mathf.Max(0.5f, distance));
            if (needed < hintThreshold)
                return string.Empty;

            brakeHint = true;
            for (var i = 0; i < config.brakeDecelerations.Length; i++)
            {
                if (needed <= config.brakeDecelerations[i])
                    return "BRAKE B" + (i + 1);
            }
            return needed <= config.emergencyDeceleration ? "EMERGENCY BRAKE!" : "CANNOT STOP IN ZONE";
        }
    }
}
