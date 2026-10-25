using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>Лампа «ТЯГА»: горит, когда блокировка тяги снята.</summary>
    public sealed class InterlockLamp : MonoBehaviour
    {
        [SerializeField] TractionInterlock interlock;
        [SerializeField] IndicatorLamp lamp;

        void OnEnable()
        {
            if (interlock == null || lamp == null)
                return;
            interlock.Changed += OnChanged;
            OnChanged(interlock.IsTractionAllowed);
        }

        void OnDisable()
        {
            if (interlock != null)
                interlock.Changed -= OnChanged;
        }

        void Start()
        {
            if (interlock != null && lamp != null)
                OnChanged(interlock.IsTractionAllowed);
        }

        void OnChanged(bool allowed)
        {
            lamp.SetMode(allowed ? LampMode.On : LampMode.Off);
        }
    }
}
