using System;

namespace LastTrain.Core
{
    /// <summary>
    /// Конечный автомат состояний приложения с явными разрешёнными переходами.
    /// Не зависит от MonoBehaviour, чтобы его можно было проверять в EditMode-тестах.
    /// </summary>
    public sealed class GameStateMachine
    {
        public GameState Current { get; private set; }

        /// <summary>Старое и новое состояние.</summary>
        public event Action<GameState, GameState> Changed;

        public GameStateMachine(GameState initial)
        {
            Current = initial;
        }

        public bool CanTransitionTo(GameState next)
        {
            switch (Current)
            {
                case GameState.Boot:
                    return next == GameState.MainMenu || next == GameState.LoadingMetro;
                case GameState.MainMenu:
                    return next == GameState.LoadingMetro;
                case GameState.LoadingMetro:
                    return next == GameState.DepotStartup || next == GameState.ReturningToMenu;
                case GameState.DepotStartup:
                    return next == GameState.Driving || next == GameState.ReturningToMenu;
                case GameState.Driving:
                    return next == GameState.StationStop || next == GameState.TrainDestroyed ||
                           next == GameState.Arrival || next == GameState.ReturningToMenu;
                case GameState.StationStop:
                    return next == GameState.Driving || next == GameState.TrainDestroyed ||
                           next == GameState.ReturningToMenu;
                case GameState.TrainDestroyed:
                case GameState.Arrival:
                    return next == GameState.Results || next == GameState.ReturningToMenu;
                case GameState.Results:
                    return next == GameState.ReturningToMenu || next == GameState.LoadingMetro;
                case GameState.ReturningToMenu:
                    return next == GameState.MainMenu;
                default:
                    return false;
            }
        }

        public bool TryTransitionTo(GameState next)
        {
            if (!CanTransitionTo(next))
                return false;

            var previous = Current;
            Current = next;
            Changed?.Invoke(previous, next);
            return true;
        }
    }
}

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

namespace LastTrain.Core
{
    /// <summary>
    /// Имена сцен из Build Settings (GDD, раздел 20.1).
    /// </summary>
    public static class SceneNames
    {
        public const string Bootstrap = "Bootstrap";
        public const string MainMenu = "MainMenu";
        public const string Metro = "Metro";
    }
}
