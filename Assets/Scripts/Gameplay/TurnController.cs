using System;
using Memora.Models;
using Memora.Multiplayer;

namespace Memora.Gameplay
{
    public enum TurnPhase
    {
        /// <summary>Waiting for the active player's challenge to open.</summary>
        Idle,
        /// <summary>The active player owns a running memory challenge.</summary>
        Challenge,
        /// <summary>Challenge completed; the active piece is moving and the advance is not committed yet.</summary>
        Advancing,
        /// <summary>Everyone reached the arrival.</summary>
        Finished
    }

    /// <summary>
    /// Single owner of the individual turn flow. Uses PlayerManager for roster order and the active index
    /// (round robin) and BoardJourney for each player's house. Only one challenge can exist at a time,
    /// only the active player advances, and players who already arrived are skipped automatically.
    /// </summary>
    public sealed class TurnController
    {
        private readonly PlayerManager players;
        private readonly BoardJourney journey;

        public TurnController(PlayerManager players, BoardJourney journey)
        {
            this.players = players ?? throw new ArgumentNullException(nameof(players));
            this.journey = journey ?? throw new ArgumentNullException(nameof(journey));
        }

        public TurnPhase Phase { get; private set; } = TurnPhase.Idle;
        /// <summary>Number of turns started in this session (diagnostics and UI only).</summary>
        public int TurnNumber { get; private set; }
        public int ActiveIndex => players.CurrentPlayerIndex;
        public PlayerData ActivePlayer => players.CurrentPlayer;
        public bool IsSolo => players.Players.Count == 1;
        public int ActiveHouse => ActiveIndex >= 0 && ActiveIndex < journey.PlayerCount ? journey.HouseOf(ActiveIndex) : 1;
        public int ActivePairCount => BoardJourney.PairCountFor(ActiveHouse);
        public bool IsBusy => Phase == TurnPhase.Challenge || Phase == TurnPhase.Advancing;

        /// <summary>Call after configuring or restoring roster and journey.</summary>
        public void Reset()
        {
            TurnNumber = 0;
            if (journey.PlayerCount == 0 || journey.PlayerCount != players.Players.Count) { Phase = TurnPhase.Idle; return; }
            if (journey.IsFinished) { Phase = TurnPhase.Finished; return; }
            Phase = TurnPhase.Idle;
            if (ActiveIndex < 0 || journey.IsPlayerFinished(ActiveIndex)) players.TrySetTurn(NextUnfinished(Math.Max(ActiveIndex, 0)));
        }

        /// <summary>Opens the active player's challenge. Rejects a second simultaneous challenge.</summary>
        public bool TryBeginChallenge()
        {
            if (Phase != TurnPhase.Idle || journey.IsFinished || ActiveIndex < 0 || journey.IsPlayerFinished(ActiveIndex)) return false;
            Phase = TurnPhase.Challenge;
            TurnNumber++;
            return true;
        }

        /// <summary>Marks the running challenge as solved. Returns the destination house of the active piece.</summary>
        public bool TryCompleteChallenge(out int destination)
        {
            destination = 0;
            if (Phase != TurnPhase.Challenge) return false;
            Phase = TurnPhase.Advancing;
            destination = Math.Min(ActiveHouse + 1, BoardJourney.HouseCount);
            return true;
        }

        /// <summary>Commits the single-house advance of the active player and passes the turn.</summary>
        public bool TryCommitAdvance()
        {
            if (Phase != TurnPhase.Advancing || !journey.TryAdvance(ActiveIndex)) return false;
            PassTurn();
            return true;
        }

        /// <summary>Ends the active turn without any advance (e.g. a future "give up" option).</summary>
        public bool TryAbandonChallenge()
        {
            if (Phase != TurnPhase.Challenge) return false;
            PassTurn();
            return true;
        }

        /// <summary>Index of the next player (round robin) who has not arrived; may be <paramref name="from"/> itself.</summary>
        public int NextUnfinished(int from)
        {
            int count = players.Players.Count;
            for (int step = 1; step <= count; step++)
            {
                int candidate = (from + step) % count;
                if (!journey.IsPlayerFinished(candidate)) return candidate;
            }
            return from;
        }

        private void PassTurn()
        {
            if (journey.IsFinished) { Phase = TurnPhase.Finished; return; }
            players.TrySetTurn(NextUnfinished(ActiveIndex));
            Phase = TurnPhase.Idle;
        }
    }
}
