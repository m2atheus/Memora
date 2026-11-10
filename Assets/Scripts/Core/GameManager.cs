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
        [Tooltip("Sorteio das cartas especiais (casas, quantidade e probabilidades).")]
        [SerializeField] private SpecialCardSettings specialCards = new SpecialCardSettings();
        private bool isChangingFlow;
        private bool isRosterPreparation;
        private bool isSessionConfigured;

        public GameStateMachine StateMachine { get; } = new GameStateMachine();
        public LevelManager Levels { get; } = new LevelManager();
        public PlayerManager Players { get; } = new PlayerManager();
        public BoardManager Board { get; } = new BoardManager();
        public ScoreManager Scores { get; } = new ScoreManager();
        public BoardJourney Journey { get; } = new BoardJourney();
        private TurnController turns;
        /// <summary>Individual turns over the roster order (PlayerManager) and each player's house (Journey).</summary>
        public TurnController Turns => turns ??= new TurnController(Players, Journey);
        /// <summary>Each player's own special cards: drawn once per new match, restored on continue.</summary>
        public SpecialCardPlan SpecialCards { get; } = new SpecialCardPlan();
        public SpecialCardSettings SpecialCardSettings => specialCards ??= new SpecialCardSettings();
        /// <summary>The active player's own card to hide in the running challenge (None for a normal challenge).</summary>
        public SpecialCardType PendingSpecialCard
            => Turns.Phase == TurnPhase.Challenge && Turns.ActivePlayer != null
                && SpecialCards.TryGetPending(Turns.ActivePlayer.Id, Turns.ChallengeHouse, Turns.CanSkipTurn, Turns.CanRetreat, out SpecialCardType type)
                ? type : SpecialCardType.None;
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
                Journey.Configure(roster.Count);
                Turns.Reset();
                // A different, individual distribution for every player of every new match; a continued match replaces
                // it with the saved one.
                var playerIds = new List<string>();
                foreach (PlayerData player in roster) playerIds.Add(player.Id);
                SpecialCards.Generate(SpecialCardSettings, playerIds, roster.Count == 1, new System.Random(System.Guid.NewGuid().GetHashCode()));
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

        /// <summary>
        /// Commits the active player's single-house advance after their movement animation, passes the turn to the
        /// next player who has not arrived, and finishes the match only when everyone reached the arrival.
        /// </summary>
        public bool TryCompleteBoardChallenge()
        {
            if (!IsPlaying || !CommitTurnAdvance()) return false;
            return !Journey.IsFinished || StateMachine.TryTransitionTo(GameState.Finished);
        }

        /// <summary>
        /// Used when leaving during an unfinished movement (e.g. paused, then "save and exit"): the challenge was
        /// already solved, so its advance is committed before saving instead of being lost or duplicated.
        /// </summary>
        public bool TryCommitPendingAdvance()
            => (IsPlaying || StateMachine.CurrentState == GameState.Paused) && Turns.Phase == TurnPhase.Advancing && CommitTurnAdvance();

        private bool CommitTurnAdvance()
        {
            // Points follow the pairs actually solved, even if a special card moved the piece meanwhile.
            int points = Turns.ChallengePairCount * 10;
            string playerId = Turns.ActivePlayer != null ? Turns.ActivePlayer.Id : null;
            int house = Turns.ChallengeHouse;
            if (!Turns.TryCommitAdvance()) return false;
            Scores.AddPoints(points);
            // Special cards are optional: a card left hidden when the pairs were found has no effect, and that
            // player's opportunity at this house is over (only theirs; an activated card stays activated).
            if (playerId != null) SpecialCards.TryExpire(playerId, house);
            return true;
        }

        /// <summary>
        /// Activates the running challenge's special card exactly once: the effect is applied to the active player
        /// and the card is consumed for everyone in the same call. When the effect makes the whole team arrive, the
        /// caller finishes the match after the movement animation (as with a normal arrival).
        /// </summary>
        public bool TryActivateSpecialCard(out SpecialCardOutcome outcome)
        {
            outcome = default;
            if (isChangingFlow || !IsPlaying || Turns.Phase != TurnPhase.Challenge) return false;
            int house = Turns.ChallengeHouse;
            string playerId = Turns.ActivePlayer.Id;
            if (!SpecialCards.TryGetPending(playerId, house, Turns.CanSkipTurn, Turns.CanRetreat, out SpecialCardType type)) return false;
            if (!Turns.TryApplySpecialCard(type, out outcome)) return false;
            // Only the player who revealed it: another player's card on the same house stays available.
            SpecialCards.TryConsume(playerId, house);
            return true;
        }

        /// <summary>Restores individual houses and the active player of a board checkpoint.</summary>
        public bool TryRestoreBoard(IReadOnlyList<int> houses, int activePlayer, out string error)
            => TryRestoreBoard(houses, activePlayer, null, out error);

        /// <summary>
        /// Same, plus the saved individual special cards. <paramref name="specialCards"/> null means the save has no
        /// individual distribution yet (older versions): the one drawn when the session was configured is kept, with
        /// each player's houses behind them already closed (those challenges are done), and saved with the next
        /// checkpoint. Saved cards must belong to players of this roster.
        /// </summary>
        public bool TryRestoreBoard(IReadOnlyList<int> houses, int activePlayer, IReadOnlyList<SpecialCardEvent> specialCards, out string error)
        {
            error = "O progresso salvo do tabuleiro não corresponde à equipe.";
            if (houses == null || houses.Count != Players.Players.Count || activePlayer < 0 || activePlayer >= Players.Players.Count) return false;
            foreach (int house in houses)
                if (house < 1 || house > BoardJourney.HouseCount) return false;
            if (specialCards != null)
            {
                if (!SpecialCardPlan.IsValid(specialCards)) return false;
                var ids = new HashSet<string>();
                foreach (PlayerData player in Players.Players) ids.Add(player.Id);
                foreach (SpecialCardEvent item in specialCards)
                    if (!ids.Contains(item.PlayerId)) return false;
            }
            Journey.Restore(houses);
            Players.TrySetTurn(activePlayer);
            Turns.Reset();
            if (specialCards != null) SpecialCards.TryRestore(specialCards);
            else
                for (int i = 0; i < Players.Players.Count; i++) SpecialCards.ExpireBehind(Players.Players[i].Id, houses[i]);
            error = string.Empty;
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
