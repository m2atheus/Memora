using System;
using Memora.Core;
using NUnit.Framework;

namespace Memora.Tests
{
    public sealed class GameStateMachineTests
    {
        [Test]
        public void StartsInMainMenuAndRejectsSkippingPreparation()
        {
            var machine = new GameStateMachine();
            Assert.That(machine.CurrentState, Is.EqualTo(GameState.MainMenu));
            Assert.That(machine.TryTransitionTo(GameState.Playing), Is.False);
            Assert.That(machine.CurrentState, Is.EqualTo(GameState.MainMenu));
        }

        [Test]
        public void TransitionTableAllowsOnlyDocumentedEdges()
        {
            bool[,] allowed =
            {
                { false, true, false, false, false },
                { true, false, true, false, false },
                { true, true, false, true, true },
                { true, false, true, false, false },
                { true, true, false, false, false }
            };
            foreach (GameState from in Enum.GetValues(typeof(GameState)))
            {
                foreach (GameState to in Enum.GetValues(typeof(GameState)))
                {
                    GameStateMachine machine = Reach(from);
                    Assert.That(machine.TryTransitionTo(to), Is.EqualTo(allowed[(int)from, (int)to]),
                        $"{from} -> {to}");
                }
            }
        }

        [Test]
        public void EmitsPreviousAndCurrentOnceAndRejectsReentrantTransition()
        {
            var machine = new GameStateMachine();
            int events = 0;
            machine.StateChanged += (previous, current) =>
            {
                events++;
                Assert.That(previous, Is.EqualTo(GameState.MainMenu));
                Assert.That(current, Is.EqualTo(GameState.Preparing));
                Assert.That(machine.CurrentState, Is.EqualTo(current));
                Assert.That(machine.TryTransitionTo(GameState.Playing), Is.False);
            };
            Assert.That(machine.TryTransitionTo(GameState.Preparing), Is.True);
            Assert.That(machine.TryTransitionTo(GameState.Preparing), Is.False);
            Assert.That(machine.TryTransitionTo((GameState)999), Is.False);
            Assert.That(events, Is.EqualTo(1));
        }

        private static GameStateMachine Reach(GameState state)
        {
            var machine = new GameStateMachine();
            if (state == GameState.MainMenu)
                return machine;
            machine.TryTransitionTo(GameState.Preparing);
            if (state == GameState.Preparing)
                return machine;
            machine.TryTransitionTo(GameState.Playing);
            if (state != GameState.Playing)
                machine.TryTransitionTo(state);
            return machine;
        }
    }
}
