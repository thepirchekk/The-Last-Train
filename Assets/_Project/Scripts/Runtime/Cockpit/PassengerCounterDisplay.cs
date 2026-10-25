using System.Text;
using LastTrain.Passengers;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Прибор «Пассажиры» в кабине (GDD, раздел 17): сколько на борту и ход посадки на текущей станции.
    /// </summary>
    public sealed class PassengerCounterDisplay : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField] PassengerSystem passengers;
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        float _nextRefresh;
        readonly StringBuilder _text = new();

        void Start()
        {
            // Система пассажиров — объект сцены, кабина — префаб: связываем один раз при старте.
            if (passengers == null)
                passengers = FindAnyObjectByType<PassengerSystem>();
        }

        void Update()
        {
            if (label == null || passengers == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;

            _text.Clear();
            _text.Append("PASSENGERS ").Append(passengers.OnBoard);
            if (passengers.TotalDelivered > 0)
                _text.Append("   DELIVERED ").Append(passengers.TotalDelivered);
            if (passengers.TotalLost > 0)
                _text.Append("   LOST ").Append(passengers.TotalLost);

            if (passengers.IsBoarding)
            {
                _text.AppendLine();
                if (passengers.BoardingBlocked)
                    _text.Append("PANIC - PASSENGERS WON'T BOARD");
                else if (passengers.WaitingCount == 0)
                    _text.Append("ALL ABOARD - CLOSE DOORS");
                else
                    _text.Append("BOARDING ").Append(passengers.BoardedThisStop).Append(" / ").Append(passengers.BoardingTarget);
            }
            label.text = _text.ToString();
        }
    }
}
