using System;

namespace Memora.Core
{
    /// <summary>Owns the legal flow. Repeated and reentrant transitions are rejected.</summary>
    public sealed class GameStateMachine
    {
        private bool isNotifying;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public event Action<GameState, GameState> StateChanged;

        public bool CanTransitionTo(GameState next)
        {
            if (isNotifying)
                return false;

            switch (CurrentState)
            {
                case GameState.MainMenu:
                    return next == GameState.Preparing;
                case GameState.Preparing:
                    return next == GameState.Playing || next == GameState.MainMenu;
                case GameState.Playing:
                    return next == GameState.Paused || next == GameState.Preparing
                        || next == GameState.Finished || next == GameState.MainMenu;
                case GameState.Paused:
                    return next == GameState.Playing || next == GameState.MainMenu;
                case GameState.Finished:
                    return next == GameState.Preparing || next == GameState.MainMenu;
                default:
                    return false;
            }
        }

        public bool TryTransitionTo(GameState next)
        {
            if (!CanTransitionTo(next))
                return false;

            GameState previous = CurrentState;
            CurrentState = next;
            isNotifying = true;
            try
            {
                StateChanged?.Invoke(previous, next);
            }
            finally
            {
                isNotifying = false;
            }
            return true;
        }
    }
}
