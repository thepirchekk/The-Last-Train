using System;

namespace LastTrain.Train
{
    public enum ImpulseKind
    {
        CrawlerLanding,
        RoofTremor,
        CrawlerBreach,
        BruteImpact,
        EmergencyBrake
    }

    /// <summary>
    /// Толчки вагона для платформы FutuRift (Фаза 11), дрожания кабины и вибрации. Сила 0..1.
    /// Источник не знает, кто слушает: адаптер платформы подписывается, когда появится.
    /// </summary>
    public static class TrainImpulses
    {
        public static event Action<ImpulseKind, float> Emitted;

        public static void Emit(ImpulseKind kind, float strength)
        {
            Emitted?.Invoke(kind, strength);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Emitted = null;
        }
    }
}
