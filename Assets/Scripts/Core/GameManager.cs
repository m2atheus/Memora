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
        /// <summary>Each player's unfinished challenge (keyed by player id), resumed when their turn comes back.</summary>
        private readonly Dictionary<string, SavedChallenge> challengeStates = new Dictionary<string, SavedChallenge>(System.StringComparer.Ordinal);
        /// <summary>
        /// Each participant's individual play time (no countdown, no limit: only recorded and shown at the end). It
        /// grows only through <see cref="AccumulateActiveTime"/>; arrivals freeze it here, in the rules, wherever the
        /// arrival comes from (a completed challenge, "Avance uma casa", or "save and exit" during the last move).
        /// </summary>
        public PlayerTimeTracker Times { get; } = new PlayerTimeTracker();
        public bool IsPlaying => StateMachine.CurrentState == GameState.Playing;
        /// <summary>Difficulty of the match, shared by every participant (only the number of cards depends on it).</summary>
        public GameDifficulty Difficulty => Journey.Difficulty;

        /// <summary>Players who reached the arrival, in arrival order (index 0 = 1st place). Grows during the match.</summary>
        public IReadOnlyList<PlayerData> Ranking
        {
            get
            {
                var ranking = new List<PlayerData>();
                foreach (int index in Journey.Arrivals)
                    if (index >= 0 && index < Players.Players.Count) ranking.Add(Players.Players[index]);
                return ranking;
            }
        }

        /// <summary>Placement of a player (1 = first to arrive), 0 while still on the way or unknown.</summary>
        public int PlacementOf(string playerId)
        {
            for (int i = 0; i < Players.Players.Count; i++)
                if (Players.Players[i].Id == playerId) return Journey.PlacementOf(i);
            return 0;
        }

        /// <summary>Arrival order by player id, as saved (first to arrive first).</summary>
        public List<string> ArrivalOrderIds
        {
            get
            {
                var ids = new List<string>();
                foreach (PlayerData player in Ranking) ids.Add(player.Id);
                return ids;
            }
        }

        /// <summary>
        /// Continue: applies the saved arrival order (player ids of this roster who are on the arrival). Empty or
        /// missing (older saves): arrived players are ranked in roster order. False, keeping that order, when the
        /// saved one does not match this board.
        /// </summary>
        public bool TryRestoreArrivalOrder(IReadOnlyList<string> playerIds)
        {
            if (playerIds == null || playerIds.Count == 0) return true;
            return TryIndices(playerIds, out List<int> order) && Journey.TryRestoreArrivals(order);
        }

        /// <summary>
        /// Continue: saved withdrawals, last-standing player and arrival order, all by player id. Missing values
        /// (older saves) mean "nobody". The turn is re-checked afterwards, so a withdrawn player never plays.
        /// </summary>
        public bool TryRestoreStandings(IReadOnlyList<string> arrivalIds, IReadOnlyList<string> withdrawnIds, string lastStandingId)
        {
            if (!TryIndices(withdrawnIds, out List<int> withdrawnIndices)) return false;
            int lastStanding = -1;
            if (!string.IsNullOrEmpty(lastStandingId) && (lastStanding = IndexOfPlayer(lastStandingId)) < 0) return false;
            if (!TryIndices(arrivalIds, out List<int> order)) return false;
            if (!Journey.TryRestoreWithdrawals(withdrawnIndices, lastStanding)) return false;
            if (order.Count > 0 && !Journey.TryRestoreArrivals(order)) return false;
            Turns.Reset();
            return true;
        }

        private bool TryIndices(IReadOnlyList<string> ids, out List<int> indices)
        {
            indices = new List<int>();
            if (ids == null) return true;
            foreach (string id in ids)
            {
                int index = IndexOfPlayer(id);
                if (index < 0) return false;
                indices.Add(index);
            }
            return true;
        }

        private int IndexOfPlayer(string id)
        {
            for (int i = 0; i < Players.Players.Count; i++) if (Players.Players[i].Id == id) return i;
            return -1;
        }

        /// <summary>Players who withdrew, in withdrawal order.</summary>
        public IReadOnlyList<PlayerData> WithdrawnPlayers
        {
            get
            {
                var list = new List<PlayerData>();
                foreach (int index in Journey.Withdrawn) if (index >= 0 && index < Players.Players.Count) list.Add(Players.Players[index]);
                return list;
            }
        }

        public List<string> WithdrawnIds
        {
            get { var ids = new List<string>(); foreach (PlayerData player in WithdrawnPlayers) ids.Add(player.Id); return ids; }
        }

        /// <summary>Player classified because everyone else in the race withdrew (null when nobody was).</summary>
        public PlayerData LastStandingPlayer
            => Journey.LastStanding >= 0 && Journey.LastStanding < Players.Players.Count ? Players.Players[Journey.LastStanding] : null;

        public bool IsWithdrawn(string playerId)
        {
            int index = IndexOfPlayer(playerId);
            return index >= 0 && Journey.IsWithdrawn(index);
        }

        /// <summary>"Desistir" is possible now: the match is running (or paused) and the active player can leave.</summary>
        public bool CanWithdrawActivePlayer => !isChangingFlow && (IsPlaying || StateMachine.CurrentState == GameState.Paused) && Turns.CanWithdraw;

        /// <summary>
        /// "Desistir" for the active player, committed in one call: they leave the race (no placement, no more turns),
        /// their unfinished challenge is dropped, the turn goes to the next player still in the race, and the match
        /// ends when nobody is left in it (the last player standing, if any, was classified by the rules). A paused
        /// match is resumed first: the pause menu is where the choice is made.
        /// </summary>
        public bool TryWithdrawActivePlayer(out WithdrawalOutcome outcome)
        {
            outcome = default;
            if (!CanWithdrawActivePlayer) return false;
            if (StateMachine.CurrentState == GameState.Paused && !StateMachine.TryTransitionTo(GameState.Playing)) return false;
            string playerId = Turns.ActivePlayer.Id;
            if (!Turns.TryWithdraw(out outcome)) return false;
            ClearChallengeState(playerId);
            // Withdrawing never completes the path: the time stops and never becomes a record. The same for the
            // player classified because everyone else withdrew ("Vitória por desistência": time played, not completed).
            Times.Stop(playerId);
            if (LastStandingPlayer != null) Times.Stop(LastStandingPlayer.Id);
            if (outcome.EndsMatch) StateMachine.TryTransitionTo(GameState.Finished);
            return true;
        }

        /// <summary>Unfinished challenges in roster order (what the save stores).</summary>
        public IReadOnlyList<SavedChallenge> ChallengeStates
        {
            get
            {
                var list = new List<SavedChallenge>();
                foreach (PlayerData player in Players.Players)
                    if (challengeStates.TryGetValue(player.Id, out SavedChallenge state)) list.Add(state);
                return list;
            }
        }

        public bool TryGetChallengeState(string playerId, out SavedChallenge state)
        {
            state = null;
            return !string.IsNullOrEmpty(playerId) && challengeStates.TryGetValue(playerId, out state);
        }

        /// <summary>Keeps a player's unfinished challenge (only valid records of players of this match, in its difficulty).</summary>
        public bool StoreChallengeState(SavedChallenge state)
        {
            if (!ChallengeRecords.IsValid(state, Difficulty) || !IsRosterPlayer(state.player)) return false;
            challengeStates[state.player] = state;
            return true;
        }

        public void ClearChallengeState(string playerId)
        {
            if (!string.IsNullOrEmpty(playerId)) challengeStates.Remove(playerId);
        }

        /// <summary>
        /// Continue: replaces every unfinished challenge with the saved ones. Invalid records, or records of players
        /// who are not in this match, are ignored (those players simply get a new challenge). Returns how many were kept.
        /// </summary>
        public int RestoreChallengeStates(IEnumerable<SavedChallenge> saved)
        {
            challengeStates.Clear();
            if (saved == null) return 0;
            foreach (SavedChallenge state in saved)
                if (state != null && !challengeStates.ContainsKey(state.player ?? string.Empty)) StoreChallengeState(state);
            return challengeStates.Count;
        }

        // ---------- "Memória das Conexões": individual history of the pairs dealt to each player ----------

        /// <summary>Largest history kept per player (far more than a match can deal; protects against bad saves).</summary>
        public const int MaxConnectionHistory = 256;
        /// <summary>Each player's connection pairs already dealt (pair ids, oldest first), keyed by player id.</summary>
        private readonly Dictionary<string, List<string>> connectionHistory = new Dictionary<string, List<string>>(System.StringComparer.Ordinal);

        /// <summary>Pair ids already dealt to this player in the second phase, oldest first (empty when none).</summary>
        public IReadOnlyList<string> ConnectionHistoryOf(string playerId)
            => !string.IsNullOrEmpty(playerId) && connectionHistory.TryGetValue(playerId, out List<string> history)
                ? history.AsReadOnly() : (IReadOnlyList<string>)System.Array.Empty<string>();

        /// <summary>
        /// Adds the pairs of a challenge to its player's own history (only that player's: never a list shared by the
        /// team). Pairs already there keep their place. Returns how many were new. The history is never cleared during
        /// a match: not by a turn change, an advance, a step back, a save or a continue.
        /// </summary>
        public int RecordConnections(string playerId, IEnumerable<string> pairIds)
        {
            if (pairIds == null || !IsRosterPlayer(playerId)) return 0;
            if (!connectionHistory.TryGetValue(playerId, out List<string> history))
                connectionHistory[playerId] = history = new List<string>();
            int added = 0;
            foreach (string id in pairIds)
            {
                if (!IsValidPairId(id) || history.Contains(id) || history.Count >= MaxConnectionHistory) continue;
                history.Add(id);
                added++;
            }
            return added;
        }

        /// <summary>Every player's history in roster order (what the save stores).</summary>
        public List<SavedConnectionHistory> ConnectionHistories
        {
            get
            {
                var list = new List<SavedConnectionHistory>();
                foreach (PlayerData player in Players.Players)
                    if (connectionHistory.TryGetValue(player.Id, out List<string> history) && history.Count > 0)
                        list.Add(new SavedConnectionHistory { player = player.Id, pairs = new List<string>(history) });
                return list;
            }
        }

        /// <summary>
        /// Continue: replaces the histories with the saved ones. Entries of players who are not in this match and
        /// malformed ids are ignored (never an error: at worst a player could see a pair again). Older saves have none.
        /// </summary>
        public int RestoreConnectionHistories(IEnumerable<SavedConnectionHistory> saved)
        {
            connectionHistory.Clear();
            if (saved == null) return 0;
            foreach (SavedConnectionHistory entry in saved)
                if (entry != null && !connectionHistory.ContainsKey(entry.player ?? string.Empty)) RecordConnections(entry.player, entry.pairs);
            return connectionHistory.Count;
        }

        private static bool IsValidPairId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 64;

        // ---------- Individual play time ----------

        /// <summary>
        /// Adds one step of active play to the active player's own time. The rules only accept it while the match is
        /// running (not paused, not finished) and a challenge of that player is open; the board scene decides the
        /// rest (no animation blocking the grid, no banner, window in focus). Returns the seconds added.
        /// </summary>
        public double AccumulateActiveTime(double seconds)
        {
            if (isChangingFlow || !IsPlaying || Turns.Phase != TurnPhase.Challenge || Turns.ActivePlayer == null) return 0d;
            int index = IndexOfPlayer(Turns.ActivePlayer.Id);
            if (index < 0 || !Journey.IsInRace(index)) return 0d;
            return Times.Accumulate(Turns.ActivePlayer.Id, seconds);
        }

        /// <summary>
        /// Continue: each player's saved time comes back as it was (never reset). Saves without time data continue
        /// from zero but are never eligible for the records. Players already out of the race have their time frozen:
        /// arrived players whose completion was not saved (older saves) are stopped without a completion.
        /// </summary>
        public void RestoreTimes(string matchId, IEnumerable<SavedPlayerTime> saved)
        {
            var ids = new List<string>();
            foreach (PlayerData player in Players.Players) ids.Add(player.Id);
            Times.Restore(ids, matchId, saved);
            for (int i = 0; i < Players.Players.Count; i++)
            {
                PlayerTimeTracker.PlayerTime time = Times.Find(Players.Players[i].Id);
                if (time == null || time.IsStopped) continue;
                if (Journey.IsPlayerFinished(i) || Journey.IsWithdrawn(i) || Journey.LastStanding == i) Times.Stop(time.PlayerId);
            }
        }

        /// <summary>Freezes the completion time of a player who just reached the arrival.</summary>
        private void FinishTimeIfArrived(string playerId)
        {
            int index = IndexOfPlayer(playerId);
            if (index >= 0 && Journey.IsPlayerFinished(index)) Times.Finish(playerId);
        }

        private bool IsRosterPlayer(string playerId)
        {
            foreach (PlayerData player in Players.Players)
                if (player.Id == playerId) return true;
            return false;
        }

        /// <summary>
        /// A wrong pair (or an empty card) ends the active player's turn: no advance, their challenge is kept as it
        /// is (the caller stores it first), and the next player who has not arrived plays.
        /// </summary>
        public bool TryEndTurn() => !isChangingFlow && IsPlaying && Turns.TryEndTurn();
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
            => TryPrepareGame(roster, ChallengePhases.DefaultDifficulty, out error);

        /// <summary>New match with the difficulty chosen in the setup (the same for every participant).</summary>
        public bool TryPrepareGame(IReadOnlyList<PlayerData> roster, GameDifficulty difficulty, out string error)
            => TryConfigureSession(roster, 0, 0, difficulty, out error);

        public bool TryRestoreGame(IReadOnlyList<PlayerData> roster, string levelId, int score, out string error)
            => TryRestoreGame(roster, levelId, score, ChallengePhases.DefaultDifficulty, out error);

        /// <summary>Continue: the saved difficulty is kept as it was (it is never replaced by the current default).</summary>
        public bool TryRestoreGame(IReadOnlyList<PlayerData> roster, string levelId, int score, GameDifficulty difficulty, out string error)
        {
            int index = levelSequence.FindIndex(level => level != null && level.Id == levelId);
            if (index < 0 || score < 0)
            {
                error = "O nível do progresso salvo não está disponível nesta versão.";
                return false;
            }
            return TryConfigureSession(roster, index, score, difficulty, out error);
        }

        private bool TryConfigureSession(IReadOnlyList<PlayerData> roster, int levelIndex, int score, GameDifficulty difficulty, out string error)
        {
            if (!GameDifficulties.IsKnown(difficulty))
            {
                error = "Escolha uma dificuldade válida para a partida.";
                return false;
            }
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
                Journey.Configure(roster.Count, difficulty);
                Turns.Reset();
                challengeStates.Clear();
                // A new match starts with empty histories; a continued one restores the saved histories right after.
                connectionHistory.Clear();
                // Every player starts at zero in a new match id; a continued match restores its saved times right after.
                var timeIds = new List<string>();
                foreach (PlayerData player in roster) timeIds.Add(player.Id);
                Times.Configure(timeIds, PlayerTimeTracker.NewMatchId());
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
            if (playerId != null)
            {
                SpecialCards.TryExpire(playerId, house);
                // The challenge is done: the next one is dealt for the new house.
                ClearChallengeState(playerId);
                // Reaching the arrival freezes the player's completion time at this exact commit.
                FinishTimeIfArrived(playerId);
            }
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
            // "Volte uma casa" (and an arrival through "Avance uma casa") ends the challenge itself: the player gets
            // a new one next time. "Passar a vez" only ends the turn: the caller keeps the challenge for later.
            if (outcome.Type == SpecialCardType.BackOneHouse || outcome.Arrived) ClearChallengeState(playerId);
            if (outcome.Arrived) FinishTimeIfArrived(playerId);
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
            // Saved challenges are restored separately (RestoreChallengeStates), after the board.
            challengeStates.Clear();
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
