using System.Collections.Generic;
using Memora.Board;
using Memora.Levels;
using Memora.Models;
using Memora.Multiplayer;
using Memora.Gameplay;
using UnityEngine;

namespace Memora.Core
{
    /// <summary>Scene composition root. Owns services, configuration and flow, not challenge rules.</summary>
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] private List<PlayerData> initialPlayers = new List<PlayerData>();
        [SerializeField] private List<LevelDefinition> levelSequence = new List<LevelDefinition>();
        [SerializeField] private BoardData boardData;
        private bool isChangingFlow;
        private bool isRosterPreparation;
        private bool isSessionConfigured;

        public GameStateMachine StateMachine { get; } = new GameStateMachine();
        public LevelManager Levels { get; } = new LevelManager();
        public PlayerManager Players { get; } = new PlayerManager();
        public BoardManager Board { get; } = new BoardManager();
        public ScoreManager Scores { get; } = new ScoreManager();
        public BoardJourney Journey { get; } = new BoardJourney();
        public bool IsPlaying => StateMachine.CurrentState == GameState.Playing;
        public int SessionVersion { get; private set; }
        public IReadOnlyList<LevelDefinition> ConfiguredLevels => levelSequence.AsReadOnly();

        public bool TryBeginPreparation()
        {
            if (isChangingFlow || (StateMachine.CurrentState != GameState.MainMenu
                && StateMachine.CurrentState != GameState.Finished)
                || !StateMachine.CanTransitionTo(GameState.Preparing))
                return false;
            isRosterPreparation = true;
            isSessionConfigured = false;
            return StateMachine.TryTransitionTo(GameState.Preparing);
        }

        public bool TryPrepareGame(out string error)
        {
            IReadOnlyList<PlayerData> roster = Players.Players.Count > 0 ? Players.Players : initialPlayers;
            return TryPrepareGame(roster, out error);
        }

        public bool TryPrepareGame(IReadOnlyList<PlayerData> roster, out string error)
            => TryConfigureSession(roster, 0, 0, out error);

        public bool TryRestoreGame(IReadOnlyList<PlayerData> roster, string levelId, int score, out string error)
        {
            int index = levelSequence.FindIndex(level => level != null && level.Id == levelId);
            if (index < 0 || score < 0)
            {
                error = "O nível do progresso salvo não está disponível nesta versão.";
                return false;
            }
            return TryConfigureSession(roster, index, score, out error);
        }

        private bool TryConfigureSession(IReadOnlyList<PlayerData> roster, int levelIndex, int score, out string error)
        {
            bool isAlreadyPreparing = StateMachine.CurrentState == GameState.Preparing && isRosterPreparation;
            if (isChangingFlow || (!isAlreadyPreparing && (!StateMachine.CanTransitionTo(GameState.Preparing)
                || (StateMachine.CurrentState != GameState.MainMenu && StateMachine.CurrentState != GameState.Finished))))
            {
                error = "A preparação de uma nova partida requer menu ou conclusão.";
                return false;
            }
            // Validate all configuration before changing any service.
            if (!PlayerManager.TryValidate(roster, out error)
                || !LevelManager.TryValidate(levelSequence, out error))
                return false;
            if (boardData != null && !BoardManager.TryValidate(boardData.Tiles, out error))
                return false;

            isChangingFlow = true;
            try
            {
                SessionVersion++;
                Players.Configure(roster);
                Levels.Configure(levelSequence, levelIndex);
                Scores.Reset();
                Scores.AddPoints(score);
                Journey.Reset();
                if (boardData != null)
                    Board.Configure(boardData.Tiles);
                else
                    Board.Clear();
                isSessionConfigured = true;
                error = string.Empty;
                return isAlreadyPreparing || StateMachine.TryTransitionTo(GameState.Preparing);
            }
            finally
            {
                isChangingFlow = false;
            }
        }

        public bool TryStartPlaying()
        {
            if (isChangingFlow || !isSessionConfigured || StateMachine.CurrentState != GameState.Preparing
                || !Players.CanStart || Levels.CurrentLevel == null || !StateMachine.TryTransitionTo(GameState.Playing))
                return false;
            isRosterPreparation = false;
            return true;
        }

        public bool TryPause() => !isChangingFlow && IsPlaying && StateMachine.TryTransitionTo(GameState.Paused);
        public bool TryResume() => !isChangingFlow && StateMachine.CurrentState == GameState.Paused
            && StateMachine.TryTransitionTo(GameState.Playing);
        public bool TryReturnToMenu() => !isChangingFlow && StateMachine.TryTransitionTo(GameState.MainMenu);

        public bool TryCompleteBoardChallenge()
        {
            if (!IsPlaying || Journey.IsFinished) return false;
            int points = Journey.PairCount * 10;
            if (!Journey.TryCompleteChallenge()) return false;
            Scores.AddPoints(points);
            if (Journey.IsFinished) return StateMachine.TryTransitionTo(GameState.Finished);
            Players.TryAdvanceTurn();
            return true;
        }

        /// <summary>Called explicitly by the active challenge when its completion rule succeeds.</summary>
        public bool TryCompleteLevel()
        {
            if (isChangingFlow || !IsPlaying || !StateMachine.CanTransitionTo(GameState.Finished))
                return false;
            isChangingFlow = true;
            try
            {
                if (Levels.IsLastLevel)
                    return StateMachine.TryTransitionTo(GameState.Finished);
                if (!Levels.TryAdvance())
                    return false;
                SessionVersion++;
                return StateMachine.TryTransitionTo(GameState.Preparing);
            }
            finally
            {
                isChangingFlow = false;
            }
        }

        public bool TryPlacePlayer(string playerId, BoardPosition position)
        {
            if (!IsPlaying)
                return false;
            foreach (PlayerData player in Players.Players)
            {
                if (player.Id == playerId)
                    return Board.TryPlacePiece(playerId, position);
            }
            return false;
        }

        // Void adapters are exposed to Unity UI Button.onClick.
        public void PrepareGame()
        {
            if (!TryPrepareGame(out string error))
                Debug.LogWarning(error, this);
        }

        public void StartPlaying() => TryStartPlaying();
        public void Pause() => TryPause();
        public void Resume() => TryResume();
        public void ReturnToMenu() => TryReturnToMenu();
        public void CompleteLevel() => TryCompleteLevel();
    }
}
