using LastTrain.Core;
using NUnit.Framework;

namespace LastTrain.Tests
{
    public sealed class GameStateMachineTests
    {
        [Test]
        public void FullRunCycle_IsAllowed()
        {
            var machine = new GameStateMachine(GameState.Boot);
            var path = new[]
            {
                GameState.MainMenu, GameState.LoadingMetro, GameState.DepotStartup, GameState.Driving,
                GameState.StationStop, GameState.Driving, GameState.Arrival, GameState.Results,
                GameState.ReturningToMenu, GameState.MainMenu
            };

            foreach (var state in path)
                Assert.IsTrue(machine.TryTransitionTo(state), $"Переход в {state} запрещён");
        }

        [Test]
        public void InvalidTransition_IsRejected_AndStateKept()
        {
            var machine = new GameStateMachine(GameState.MainMenu);
            var raised = false;
            machine.Changed += (_, _) => raised = true;

            Assert.IsFalse(machine.TryTransitionTo(GameState.Results));
            Assert.AreEqual(GameState.MainMenu, machine.Current);
            Assert.IsFalse(raised);
        }

        [Test]
        public void TrainDestroyed_HasNoRespawn()
        {
            var machine = new GameStateMachine(GameState.TrainDestroyed);
            Assert.IsFalse(machine.CanTransitionTo(GameState.Driving));
            Assert.IsFalse(machine.CanTransitionTo(GameState.DepotStartup));
            Assert.IsTrue(machine.CanTransitionTo(GameState.Results));
        }
    }
}
