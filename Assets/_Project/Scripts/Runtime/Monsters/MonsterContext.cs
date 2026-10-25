using LastTrain.Tools;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>Ссылки на поезд и кабину, которые нужны монстрам. Собирается спавнером один раз.</summary>
    public sealed class MonsterContext
    {
        public TrainController Train;
        public SplineTrack Track;
        /// <summary>Кузов вагона: монстр на крыше становится его дочерним объектом и едет вместе с поездом.</summary>
        public Transform CarBody;
        public ShockSystem Shock;
        public HornSystem Horn;
        public TrainHull Hull;
        public CabBreachVisual Breach;
        /// <summary>Крыша в локальных координатах кузова: высота, хвост и точка над кабиной.</summary>
        public float RoofHeight = 2.4f;
        public float RoofTailZ = -17f;
        public float RoofCabZ = 1.2f;

        public static MonsterContext FromTrain(TrainController train)
        {
            var doors = train.GetComponentInChildren<TrainDoors>(true);
            return new MonsterContext
            {
                Train = train,
                Track = train.Track,
                CarBody = doors != null ? doors.transform.Find("Car Body") : train.transform,
                Shock = train.GetComponentInChildren<ShockSystem>(true),
                Horn = train.GetComponentInChildren<HornSystem>(true),
                Hull = train.GetComponentInChildren<TrainHull>(true),
                Breach = train.GetComponentInChildren<CabBreachVisual>(true)
            };
        }
    }
}
