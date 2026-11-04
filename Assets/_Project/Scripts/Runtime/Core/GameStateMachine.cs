using System;
using System.Collections.Generic;

namespace LastTrain.Core
{
    /// <summary>
    /// Конечный автомат состояний приложения с явной таблицей разрешённых переходов.
    /// Не зависит от MonoBehaviour, чтобы его можно было проверять в EditMode-тестах.
    /// </summary>
    public sealed class GameStateMachine
    {
        static readonly Dictionary<GameState, GameState[]> Transitions = new()
        {
            { GameState.Boot, new[] { GameState.MainMenu, GameState.LoadingMetro } },
            { GameState.MainMenu, new[] { GameState.LoadingMetro } },
            { GameState.LoadingMetro, new[] { GameState.DepotStartup, GameState.ReturningToMenu } },
            { GameState.DepotStartup, new[] { GameState.Driving, GameState.ReturningToMenu } },
            { GameState.Driving, new[] { GameState.StationStop, GameState.TrainDestroyed, GameState.Arrival, GameState.ReturningToMenu } },
            { GameState.StationStop, new[] { GameState.Driving, GameState.TrainDestroyed, GameState.ReturningToMenu } },
            { GameState.TrainDestroyed, new[] { GameState.Results, GameState.ReturningToMenu } },
            { GameState.Arrival, new[] { GameState.Results, GameState.ReturningToMenu } },
            { GameState.Results, new[] { GameState.ReturningToMenu, GameState.LoadingMetro } },
            { GameState.ReturningToMenu, new[] { GameState.MainMenu } },
        };

        public GameState Current { get; private set; }

        /// <summary>Старое и новое состояние.</summary>
        public event Action<GameState, GameState> Changed;

        public GameStateMachine(GameState initial)
        {
            Current = initial;
        }

        public bool CanTransitionTo(GameState next)
        {
            return Transitions.TryGetValue(Current, out var allowed) && Array.IndexOf(allowed, next) >= 0;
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
