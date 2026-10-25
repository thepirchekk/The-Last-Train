namespace LastTrain.Train
{
    /// <summary>
    /// Положения рукоятки машиниста (GDD, раздел 7.2): тяга 1–3, нейтраль, торможение 1–3, экстренное.
    /// </summary>
    public static class ThrottleNotch
    {
        public const int Emergency = -4;
        public const int MaxBrake = -3;
        public const int Neutral = 0;
        public const int MaxTraction = 3;

        public static bool IsTraction(int notch) => notch > Neutral;
        public static bool IsBrake(int notch) => notch < Neutral && notch > Emergency;

        public static string Label(int notch)
        {
            if (notch == Emergency)
                return "EMERG";
            if (notch < Neutral)
                return "B" + -notch;
            if (notch > Neutral)
                return "T" + notch;
            return "N";
        }
    }
}
