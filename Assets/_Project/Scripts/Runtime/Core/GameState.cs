namespace LastTrain.Core
{
    /// <summary>
    /// Глобальные состояния приложения (GDD, раздел 22).
    /// </summary>
    public enum GameState
    {
        Boot,
        MainMenu,
        LoadingMetro,
        DepotStartup,
        Driving,
        StationStop,
        TrainDestroyed,
        Arrival,
        Results,
        ReturningToMenu
    }
}
