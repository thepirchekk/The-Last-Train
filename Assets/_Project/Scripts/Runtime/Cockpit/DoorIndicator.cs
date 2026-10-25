using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>Лампа состояния дверей одной стороны: погашена — закрыты, мигает — движутся, горит — открыты.</summary>
    public sealed class DoorIndicator : MonoBehaviour
    {
        [SerializeField] TrainDoors doors;
        [SerializeField] DoorSide side;
        [SerializeField] IndicatorLamp lamp;

        void OnEnable()
        {
            if (doors == null || lamp == null)
                return;
            doors.StateChanged += OnStateChanged;
            OnStateChanged(side, doors.GetState(side));
        }

        void OnDisable()
        {
            if (doors != null)
                doors.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(DoorSide changed, DoorState state)
        {
            if (changed != side)
                return;
            lamp.SetMode(state switch
            {
                DoorState.Open => LampMode.On,
                DoorState.Closed => LampMode.Off,
                _ => LampMode.Blink
            });
        }
    }
}
