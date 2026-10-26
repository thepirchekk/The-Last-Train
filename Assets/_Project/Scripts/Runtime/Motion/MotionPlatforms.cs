namespace LastTrain.Motion
{
    /// <summary>
    /// Текущая платформа. Её регистрирует компонент платформы (Mock или FutuRift),
    /// поэтому адаптер в сцене Metro находит платформу, созданную в Bootstrap.
    /// </summary>
    public static class MotionPlatforms
    {
        public static IMotionPlatform Current { get; private set; }

        public static void Register(IMotionPlatform platform)
        {
            Current = platform;
        }

        public static void Unregister(IMotionPlatform platform)
        {
            if (Current == platform)
                Current = null;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
        }
    }
}
