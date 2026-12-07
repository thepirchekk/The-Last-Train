using System.Text;
using LastTrain.Train;
using LastTrain.World;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Прибор подъезда к станции (RoadMap, Фаза 5): следующая станция, расстояние до знака «СТОП»
    /// и что делать на станции. Текст выводится на центральный экран пульта.
    /// </summary>
    public sealed class StationApproachDisplay : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField] RouteManager route;
        [SerializeField] TrainController train;
        [Tooltip("С какого требуемого замедления показывать подсказку торможения, м/с²")]
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        float _nextRefresh;
        readonly StringBuilder _text = new StringBuilder();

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
            if (station == null || route.Phase == StationPhase.Completed)
            {
                _text.Append("МАРШРУТ ПРОЙДЕН");
            }
            else
            {
                _text.AppendLine(station.IsFinal ? "КОНЕЧНАЯ:" : "СЛЕДУЮЩАЯ:").AppendLine(station.DisplayName);
                var distance = route.DistanceToStop;
                if (distance >= 0f)
                    _text.Append("ДО ОСТАНОВКИ ").Append(distance.ToString(distance < 20f ? "0.0" : "0")).AppendLine(" м");
                else
                    _text.Append("ПЕРЕКАТ +").Append((-distance).ToString("0.0")).AppendLine(" м");
                var status = Status(station);
                if (string.IsNullOrEmpty(status))
                {
                    if (station.PlatformSide == DoorSide.Right)
                        status = "ДВЕРИ ПРАВЫЕ";
                    else
                        status = "ДВЕРИ ЛЕВЫЕ";
                }
                _text.Append(status);
            }

            if (label != null)
                label.text = _text.ToString();
        }

        /// <summary>Что происходит на станции. Подсказок, какой ступенью тормозить, нет: это решает машинист.</summary>
        string Status(StationController station)
        {
            if (route.Phase == StationPhase.Boarding)
                return "ПОСАДКА - ЗАКРОЙТЕ ДВЕРИ";
            if (route.Phase == StationPhase.Creeping && (!train.IsStopped || route.CurrentQuality == StopQuality.Short))
                return "ПОДЪЕЗД МАЛЫМ ХОДОМ";
            var quality = route.CurrentQuality;
            if (train.IsStopped && quality is StopQuality.Precise or StopQuality.Overrun)
                return quality == StopQuality.Precise ? "В ЗОНЕ - ОТКРОЙТЕ ДВЕРИ" : "ПЕРЕКАТ - ОТКРОЙТЕ ДВЕРИ";
            return string.Empty;
        }
    }
}
