using LastTrain.Config;
using LastTrain.Passengers;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Monsters
{
    /// <summary>
    /// Ползун на крыше и станция (GDD, раздел 9.1): пока он на крыше, пассажиры в панике не садятся;
    /// если закрыть двери, не сбив его, часть ожидающих теряется.
    /// </summary>
    public sealed class RoofThreatMonitor : MonoBehaviour
    {
        [SerializeField] PassengerSystem passengers;
        [SerializeField] TrainDoors doors;
        [SerializeField] MonsterConfig crawlerConfig;

        bool _blocked;

        public bool CrawlerOnRoof { get; private set; }

        void OnEnable()
        {
            if (doors != null)
                doors.StateChanged += OnDoorStateChanged;
        }

        void OnDisable()
        {
            if (doors != null)
                doors.StateChanged -= OnDoorStateChanged;
        }

        void Update()
        {
            CrawlerOnRoof = AnyCrawlerOnRoof();
            if (passengers != null && CrawlerOnRoof != _blocked)
            {
                _blocked = CrawlerOnRoof;
                passengers.SetBoardingBlocked(_blocked);
            }
        }

        void OnDoorStateChanged(DoorSide side, DoorState state)
        {
            if (state != DoorState.Closing || passengers == null || !passengers.IsBoarding || !AnyCrawlerOnRoof())
                return;
            var fraction = crawlerConfig != null ? crawlerConfig.passengerLossFraction : 0.5f;
            var lost = Mathf.CeilToInt(passengers.WaitingCount * fraction);
            if (lost > 0)
                passengers.LoseWaiting(lost, PassengerLossReason.Monster);
        }

        static bool AnyCrawlerOnRoof()
        {
            foreach (var monster in MonsterController.Active)
            {
                if (monster.Kind == MonsterKind.Crawler && monster.OnRoof)
                    return true;
            }
            return false;
        }
    }
}
