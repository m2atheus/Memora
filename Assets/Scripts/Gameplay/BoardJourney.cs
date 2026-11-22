using System;
using System.Collections.Generic;

namespace Memora.Gameplay
{
    /// <summary>
    /// Individual progress of every participant, indexed like the roster. Each player walks from house 1 to the
    /// arrival (house 15) on their own turns. The order in which players reach the arrival is recorded as their
    /// placement (1st, 2nd, ...). A player may also withdraw ("Desistir"): they leave the race for good. The match
    /// is over when nobody is left in the race: everyone arrived or withdrew. When a withdrawal leaves a single
    /// player in the race of a multiplayer match, that player is classified at once ("last standing": 1st place if
    /// nobody had arrived yet) instead of playing on alone.
    /// </summary>
    public sealed class BoardJourney
    {
        public const int HouseCount = 15;
        private int[] houses = Array.Empty<int>();

        public int PlayerCount => houses.Length;
        public IReadOnlyList<int> Houses => houses;
        /// <summary>Nobody is left in the race (everyone arrived, withdrew or was classified as the last standing).</summary>
        public bool IsFinished => houses.Length > 0 && RaceCount == 0;
        public int FinishedCount
        {
            get { int count = 0; foreach (int house in houses) if (house == HouseCount) count++; return count; }
        }
        /// <summary>Houses walked by the whole team, from 0 to 14 per player.</summary>
        public int StepsTaken
        {
            get { int steps = 0; foreach (int house in houses) steps += house - 1; return steps; }
        }
        public float Progress => houses.Length == 0 ? 0f : (float)StepsTaken / ((HouseCount - 1) * houses.Length);

        /// <summary>
        /// Pairs of a challenge in the default difficulty (Medium): 1-5 initial (4 pairs), 6-10 intermediate
        /// (6 pairs), 11-15 advanced (8 pairs). See <see cref="PairCountFor(int, GameDifficulty)"/>.
        /// </summary>
        public static int PairCountFor(int house) => ChallengePhases.For(house).pairCount;
        /// <summary>
        /// Pairs of a challenge: the match's difficulty and the given player's own house decide (never a phase shared
        /// by the team). Always two copies of each pair. The table lives in <see cref="ChallengePhases"/>, which also
        /// defines the extra (empty/special) cards of each phase.
        /// </summary>
        public static int PairCountFor(int house, GameDifficulty difficulty) => ChallengePhases.For(house, difficulty).pairCount;
        /// <summary>Last house of the first phase (introductory tier), whose challenges use the educational cards.</summary>
        public const int FirstPhaseLastHouse = 5;
        /// <summary>Largest challenge of any difficulty, used to size the card grid and the pair counter once.</summary>
        public static int MaxPairCount => ChallengePhases.MaxPairCount;

        /// <summary>Difficulty of this match, shared by every participant (fixed when the match is configured).</summary>
        public GameDifficulty Difficulty { get; private set; } = ChallengePhases.DefaultDifficulty;
        /// <summary>Pairs of a challenge opened at <paramref name="house"/> in this match's difficulty.</summary>
        public int PairCountAt(int house) => PairCountFor(house, Difficulty);

        public void Configure(int playerCount) => Configure(playerCount, ChallengePhases.DefaultDifficulty);

        public void Configure(int playerCount, GameDifficulty difficulty)
        {
            if (playerCount < 1) throw new ArgumentOutOfRangeException(nameof(playerCount));
            if (!GameDifficulties.IsKnown(difficulty)) throw new ArgumentOutOfRangeException(nameof(difficulty));
            houses = new int[playerCount];
            for (int i = 0; i < houses.Length; i++) houses[i] = 1;
            arrivals.Clear();
            withdrawn.Clear();
            LastStanding = -1;
            Difficulty = difficulty;
        }

        /// <summary>
        /// Restores every player's house. Players who were already known to have arrived keep their place in the
        /// arrival order; anyone else found on the arrival is appended in roster order (the best guess when an older
        /// save has no order). Call <see cref="TryRestoreArrivals"/> afterwards to apply a saved order.
        /// </summary>
        public void Restore(IReadOnlyList<int> values)
        {
            if (values == null || values.Count != houses.Length) throw new ArgumentException("One house per player is required.", nameof(values));
            foreach (int house in values)
                if (house < 1 || house > HouseCount) throw new ArgumentOutOfRangeException(nameof(values));
            for (int i = 0; i < houses.Length; i++) houses[i] = values[i];
            // Withdrawals and the last-standing classification are kept while they still fit the houses.
            withdrawn.RemoveAll(player => player >= houses.Length || houses[player] == HouseCount);
            if (LastStanding >= houses.Length || (LastStanding >= 0 && houses[LastStanding] == HouseCount)) LastStanding = -1;
            arrivals.RemoveAll(player => player >= houses.Length || (houses[player] != HouseCount && player != LastStanding));
            for (int i = 0; i < houses.Length; i++)
                if (houses[i] == HouseCount && !arrivals.Contains(i)) arrivals.Add(i);
        }

        // ---------- withdrawals ("Desistir") ----------

        private readonly List<int> withdrawn = new List<int>();
        /// <summary>Roster indices of the players who withdrew, in withdrawal order.</summary>
        public IReadOnlyList<int> Withdrawn => withdrawn;
        public bool IsWithdrawn(int player) => withdrawn.Contains(player);
        /// <summary>
        /// Player classified because every other player still in the race withdrew (-1: nobody). They keep their
        /// house; their placement is the next one free when it happened.
        /// </summary>
        public int LastStanding { get; private set; } = -1;
        /// <summary>Still racing: neither arrived (placed) nor withdrawn. Only these players receive turns.</summary>
        public bool IsInRace(int player) => player >= 0 && player < houses.Length && !arrivals.Contains(player) && !withdrawn.Contains(player);
        public int RaceCount
        {
            get { int count = 0; for (int i = 0; i < houses.Length; i++) if (IsInRace(i)) count++; return count; }
        }
        /// <summary>Players who did not withdraw (arrived or still racing).</summary>
        public int ParticipantCount => houses.Length - withdrawn.Count;

        /// <summary>
        /// The player leaves the race for good (no placement, no more turns; their piece stays where it is). In a
        /// multiplayer match, a single player left in the race is classified at once as the last standing. False when
        /// the player is not in the race.
        /// </summary>
        public bool TryWithdraw(int player)
        {
            if (!IsInRace(player)) return false;
            withdrawn.Add(player);
            if (houses.Length > 1 && RaceCount == 1)
                for (int i = 0; i < houses.Length; i++)
                    if (IsInRace(i)) { arrivals.Add(i); LastStanding = i; break; }
            return true;
        }

        /// <summary>
        /// Applies saved withdrawals and the last-standing player (-1 for none): distinct players who are not on the
        /// arrival; the last standing must not have withdrawn. Call before <see cref="TryRestoreArrivals"/>. Invalid
        /// data is rejected and nothing changes.
        /// </summary>
        public bool TryRestoreWithdrawals(IReadOnlyList<int> players, int lastStanding)
        {
            if (players == null) return false;
            var seen = new HashSet<int>();
            foreach (int player in players)
                if (player < 0 || player >= houses.Length || houses[player] == HouseCount || !seen.Add(player)) return false;
            if (lastStanding >= houses.Length || (lastStanding >= 0 && (houses[lastStanding] == HouseCount || seen.Contains(lastStanding)))) return false;
            withdrawn.Clear();
            withdrawn.AddRange(players);
            arrivals.RemoveAll(player => seen.Contains(player) || (houses[player] != HouseCount && player != lastStanding));
            LastStanding = lastStanding < 0 ? -1 : lastStanding;
            if (LastStanding >= 0 && !arrivals.Contains(LastStanding)) arrivals.Add(LastStanding);
            return true;
        }

        // ---------- arrival order (placements) ----------

        private readonly List<int> arrivals = new List<int>();
        /// <summary>Roster indices of the players who reached the arrival, first to arrive first.</summary>
        public IReadOnlyList<int> Arrivals => arrivals;
        /// <summary>1 for the first player to arrive, 2 for the second...; 0 while the player is still on the way.</summary>
        public int PlacementOf(int player) => arrivals.IndexOf(player) + 1;

        /// <summary>
        /// Applies a saved arrival order: distinct roster indices of players who are on the arrival. Arrived players
        /// missing from it (older saves) keep their place after the saved ones, in roster order. An invalid order
        /// is rejected and the current one is kept.
        /// </summary>
        public bool TryRestoreArrivals(IReadOnlyList<int> order)
        {
            if (order == null) return false;
            var seen = new HashSet<int>();
            foreach (int player in order)
                if (player < 0 || player >= houses.Length || (houses[player] != HouseCount && player != LastStanding) || !seen.Add(player)) return false;
            var restored = new List<int>(order);
            foreach (int player in arrivals) if (!seen.Contains(player)) restored.Add(player);
            for (int i = 0; i < houses.Length; i++)
                if (houses[i] == HouseCount && !restored.Contains(i)) restored.Add(i);
            arrivals.Clear();
            arrivals.AddRange(restored);
            return true;
        }

        public int HouseOf(int player)
        {
            if (player < 0 || player >= houses.Length) throw new ArgumentOutOfRangeException(nameof(player));
            return houses[player];
        }

        public bool IsPlayerFinished(int player) => HouseOf(player) == HouseCount;

        /// <summary>
        /// Moves one player a single house. Never goes past the arrival. Reaching it records the player's placement
        /// (the next free one), exactly once.
        /// </summary>
        public bool TryAdvance(int player)
        {
            if (player < 0 || player >= houses.Length || houses[player] >= HouseCount) return false;
            houses[player]++;
            if (houses[player] == HouseCount && !arrivals.Contains(player)) arrivals.Add(player);
            return true;
        }

        /// <summary>Moves one player back a single house (special card). Never goes below house 1.</summary>
        public bool TryRetreat(int player)
        {
            if (player < 0 || player >= houses.Length || houses[player] <= 1) return false;
            // Arrived players never play again, so this cannot normally happen; the order stays consistent anyway.
            if (houses[player] == HouseCount) arrivals.Remove(player);
            houses[player]--;
            return true;
        }

        /// <summary>Players still in the race (not arrived, not withdrawn).</summary>
        public int UnfinishedCount => RaceCount;
    }
}
