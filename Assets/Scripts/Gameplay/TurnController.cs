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
    /// Single owner of the individual turn flow, with the classic memory-game rule: a pair found keeps the turn,
    /// a miss passes it. Uses PlayerManager for roster order and the active index (round robin) and BoardJourney
    /// for each player's house. Only one challenge is open at a time, only the active player advances, completing
    /// a challenge keeps the turn (next house), and players who already arrived are skipped automatically.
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
        /// <summary>Difficulty of the match (only the number of cards depends on it, never the turn rules).</summary>
        public GameDifficulty Difficulty => journey.Difficulty;
        public int ActivePairCount => journey.PairCountAt(ActiveHouse);
        public bool IsBusy => Phase == TurnPhase.Challenge || Phase == TurnPhase.Advancing;
        /// <summary>House where the running challenge opened (its special card belongs to this house).</summary>
        public int ChallengeHouse { get; private set; }
        /// <summary>Pairs of the running challenge, fixed when it opened even if a special card moves the piece.</summary>
        public int ChallengePairCount { get; private set; }
        /// <summary>"Passar a vez" only makes sense when another player who has not arrived can take the turn.</summary>
        public bool CanSkipTurn => journey.UnfinishedCount > 1;
        /// <summary>"Volte uma casa" only makes sense when the active piece is above house 1.</summary>
        public bool CanRetreat => ActiveIndex >= 0 && ActiveIndex < journey.PlayerCount && journey.HouseOf(ActiveIndex) > 1;

        /// <summary>Call after configuring or restoring roster and journey.</summary>
        public void Reset()
        {
            TurnNumber = 0;
            if (journey.PlayerCount == 0 || journey.PlayerCount != players.Players.Count) { Phase = TurnPhase.Idle; return; }
            if (journey.IsFinished) { Phase = TurnPhase.Finished; return; }
            Phase = TurnPhase.Idle;
            if (ActiveIndex < 0 || !journey.IsInRace(ActiveIndex)) players.TrySetTurn(NextUnfinished(Math.Max(ActiveIndex, 0)));
        }

        /// <summary>A miss (or an empty card) can hand the turn to someone else: another player has not arrived yet.</summary>
        public bool CanPassTurn => journey.UnfinishedCount > 1;

        /// <summary>Opens the active player's challenge. Rejects a second simultaneous challenge.</summary>
        public bool TryBeginChallenge() => TryBeginChallenge(0);

        /// <summary>
        /// Opens the active player's challenge; <paramref name="resumeHouse"/> (1-14) resumes their unfinished one,
        /// which keeps the house (and pairs) it was opened at even if a card moved the piece since.
        /// </summary>
        public bool TryBeginChallenge(int resumeHouse)
        {
            if (Phase != TurnPhase.Idle || journey.IsFinished || ActiveIndex < 0 || !journey.IsInRace(ActiveIndex)) return false;
            Phase = TurnPhase.Challenge;
            TurnNumber++;
            ChallengeHouse = resumeHouse >= 1 && resumeHouse < BoardJourney.HouseCount ? resumeHouse : ActiveHouse;
            ChallengePairCount = journey.PairCountAt(ChallengeHouse);
            return true;
        }

        /// <summary>
        /// A wrong pair (or an empty card) ends the turn: no advance, the challenge stays as it is for later, and the
        /// next player who has not arrived plays (the same player when nobody else can).
        /// </summary>
        public bool TryEndTurn()
        {
            if (Phase != TurnPhase.Challenge) return false;
            PassTurn();
            return true;
        }

        /// <summary>
        /// Single place where special-card rules live. Only the active player is affected; the effect is committed
        /// immediately (the caller animates afterwards), so it can never be applied twice or lost by saving.
        /// "Avance uma casa" keeps the challenge running unless the piece reaches the arrival; "Embaralhamento" only
        /// rearranges the cards. "Volte uma casa" and "Passar a vez" end the challenge without any advance and pass the
        /// turn to the next player who has not arrived; in solo that is the same player, who then gets a new
        /// challenge at their (new) house.
        /// </summary>
        public bool TryApplySpecialCard(SpecialCardType type, out SpecialCardOutcome outcome)
        {
            outcome = default;
            if (Phase != TurnPhase.Challenge || ActiveIndex < 0) return false;
            int player = ActiveIndex;
            int from = journey.HouseOf(player);
            switch (type)
            {
                case SpecialCardType.ForwardOneHouse:
                    if (!journey.TryAdvance(player)) return false;
                    break;
                case SpecialCardType.BackOneHouse:
                    if (!journey.TryRetreat(player)) return false;
                    break;
                case SpecialCardType.SkipTurn:
                    if (!CanSkipTurn) return false;
                    break;
                case SpecialCardType.Shuffle:
                    break;
                default:
                    return false;
            }
            bool arrived = journey.IsPlayerFinished(player);
            bool ends = type == SpecialCardType.SkipTurn || type == SpecialCardType.BackOneHouse || arrived;
            if (ends) PassTurn();
            outcome = new SpecialCardOutcome(type, player, from, journey.HouseOf(player), ends, arrived, ActiveIndex);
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

        /// <summary>
        /// Commits the single-house advance of the active player. A completed challenge is a success, so the same
        /// player keeps the turn and gets the next house's challenge; only an arrival passes the turn.
        /// </summary>
        public bool TryCommitAdvance()
        {
            if (Phase != TurnPhase.Advancing || !journey.TryAdvance(ActiveIndex)) return false;
            if (journey.IsPlayerFinished(ActiveIndex)) PassTurn();
            else Phase = TurnPhase.Idle;
            return true;
        }

        /// <summary>Ends the active turn without any advance (e.g. a future "give up" option).</summary>
        public bool TryAbandonChallenge()
        {
            if (Phase != TurnPhase.Challenge) return false;
            PassTurn();
            return true;
        }

        /// <summary>
        /// The active player can withdraw: they are in the race and their piece is not walking (a solved challenge is
        /// committed first, so an advance is never lost or applied to someone else).
        /// </summary>
        public bool CanWithdraw => (Phase == TurnPhase.Idle || Phase == TurnPhase.Challenge) && ActiveIndex >= 0 && journey.IsInRace(ActiveIndex);

        /// <summary>
        /// "Desistir": the active player leaves the match for good (no advance, no placement, no more turns). Any open
        /// challenge of theirs is over. The turn goes to the next player still in the race; when nobody is left in the
        /// race (solo, or the withdrawal left a single player, who is then classified as the last standing) the match
        /// is over.
        /// </summary>
        public bool TryWithdraw(out WithdrawalOutcome outcome)
        {
            outcome = default;
            if (!CanWithdraw) return false;
            int player = ActiveIndex;
            if (!journey.TryWithdraw(player)) return false;
            if (journey.IsFinished) Phase = TurnPhase.Finished;
            else
            {
                players.TrySetTurn(NextUnfinished(player));
                Phase = TurnPhase.Idle;
            }
            outcome = new WithdrawalOutcome(player, journey.IsFinished ? -1 : ActiveIndex, journey.LastStanding, journey.IsFinished);
            return true;
        }

        /// <summary>Index of the next player (round robin) still in the race (not arrived, not withdrawn); may be <paramref name="from"/> itself.</summary>
        public int NextUnfinished(int from)
        {
            int count = players.Players.Count;
            for (int step = 1; step <= count; step++)
            {
                int candidate = (from + step) % count;
                if (journey.IsInRace(candidate)) return candidate;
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
