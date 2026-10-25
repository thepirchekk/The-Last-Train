namespace LastTrain.Train
{
    /// <summary>Источник команд машиниста для TrainController (рукоятка, отладочная клавиатура, тесты).</summary>
    public interface IThrottleInput
    {
        int Notch { get; }
        bool DeadmanActive { get; }
    }
}
