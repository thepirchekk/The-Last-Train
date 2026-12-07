using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastTrain.Config
{
    /// <summary>
    /// Маршрут Сокольнической линии (GDD, раздел 9): перегон N ведёт к станции N.
    /// Для ранней проверки можно собрать укороченный маршрут из трёх станций.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Route", fileName = "RouteConfig")]
    public sealed class RouteConfig : ScriptableObject
    {
        [Serializable]
        public struct Leg
        {
            public SegmentConfig segment;
            public StationConfig destination;
        }

        public string lineName = "Сокольническая линия";
        public List<Leg> legs = new List<Leg>();

        public int LegCount => legs.Count;
        public Leg GetLeg(int index) => legs[index];
        public StationConfig FinalStation
        {
            get
            {
                if (legs.Count == 0)
                    return null;
                return legs[legs.Count - 1].destination;
            }
        }

        public int TotalBoardingPassengers()
        {
            var total = 0;
            foreach (var leg in legs)
            {
                if (leg.destination != null && !leg.destination.isFinal)
                    total += leg.destination.passengerCount;
            }
            return total;
        }
    }
}
