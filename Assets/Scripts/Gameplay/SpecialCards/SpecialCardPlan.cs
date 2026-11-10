using System;
using System.Collections.Generic;
using System.Linq;
using Memora.Models;

namespace Memora.Gameplay
{
    /// <summary>What happened to one player's special-card opportunity.</summary>
    public enum SpecialCardState
    {
        /// <summary>Not resolved yet: the card hides in that player's challenge at that house.</summary>
        Pending = 0,
        /// <summary>Revealed and applied once. Never comes back.</summary>
        Activated = 1,
        /// <summary>
        /// The player completed the challenge of that house without revealing the card: no effect was applied and
        /// the opportunity is over (it is not kept for later and never reappears at that house).
        /// </summary>
        Expired = 2
    }

    /// <summary>One special-card opportunity, identified by its player and its house.</summary>
    public readonly struct SpecialCardEvent : IEquatable<SpecialCardEvent>
    {
        /// <summary>Roster id of the only player who can find this card.</summary>
        public string PlayerId { get; }
        public int House { get; }
        public SpecialCardType Type { get; }
        public SpecialCardState State { get; }
        /// <summary>Resolved (activated or expired): the house hosts a normal challenge for this player from now on.</summary>
        public bool Consumed => State != SpecialCardState.Pending;
        public bool Activated => State == SpecialCardState.Activated;
        public bool Expired => State == SpecialCardState.Expired;

        public SpecialCardEvent(string playerId, int house, SpecialCardType type, SpecialCardState state = SpecialCardState.Pending)
        {
            PlayerId = playerId;
            House = house;
            Type = type;
            State = state;
        }

        public SpecialCardEvent With(SpecialCardState state) => new SpecialCardEvent(PlayerId, House, Type, state);
        public bool Equals(SpecialCardEvent other) => string.Equals(PlayerId, other.PlayerId, StringComparison.Ordinal)
            && House == other.House && Type == other.Type && State == other.State;
        public override bool Equals(object obj) => obj is SpecialCardEvent other && Equals(other);
        public override int GetHashCode() => (((PlayerId?.GetHashCode() ?? 0) * 31 + House) * 31 + (int)Type) * 4 + (int)State;
        public override string ToString() => $"{PlayerId}@{House}:{Type}{(State == SpecialCardState.Pending ? string.Empty : " (" + State + ")")}";
    }

    /// <summary>
    /// The special-card distribution of one match, held per player: each participant gets their own houses
    /// (3 per board phase by default, so 9 opportunities on the way), drawn independently when a new match is
    /// prepared, restored (never redrawn) when a saved match continues, and resolved individually: one player's
    /// card never consumes another player's card, even on the same house. Finding a card is never required: a
    /// challenge completed without revealing it simply closes that opportunity (<see cref="SpecialCardState.Expired"/>).
    /// No Unity dependency, so it is fully unit-testable.
    /// </summary>
    public sealed class SpecialCardPlan
    {
        /// <summary>Attempts to give a player a set of houses no other player has (there are 160 combinations).</summary>
        private const int DistinctAttempts = 32;
        private readonly List<SpecialCardEvent> events = new List<SpecialCardEvent>();

        public IReadOnlyList<SpecialCardEvent> Events => events.AsReadOnly();
        public int Count => events.Count;
        public int RemainingCount => events.Count(item => !item.Consumed);
        /// <summary>Players that own at least one event, in plan order.</summary>
        public IReadOnlyList<string> Players => events.Select(item => item.PlayerId).Distinct(StringComparer.Ordinal).ToList();
        public IReadOnlyList<SpecialCardEvent> EventsOf(string playerId)
            => events.Where(item => string.Equals(item.PlayerId, playerId, StringComparison.Ordinal)).ToList();

        /// <summary>
        /// Draws every player's own distribution: in each board phase that allows special cards, the configured
        /// number of eligible houses (3, never every eligible house of the phase), each with a weighted effect.
        /// Players may share a few houses, but a player never gets exactly the same houses as another one while
        /// alternatives exist. Solo matches only draw solo-compatible effects.
        /// </summary>
        public void Generate(SpecialCardSettings settings, IReadOnlyList<string> playerIds, bool solo, Random random)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (playerIds == null) throw new ArgumentNullException(nameof(playerIds));
            if (random == null) throw new ArgumentNullException(nameof(random));
            events.Clear();
            List<List<int>> phases = EligibleHousesByPhase(settings);
            var taken = new List<HashSet<int>>();
            foreach (string playerId in playerIds)
            {
                if (string.IsNullOrEmpty(playerId)) throw new ArgumentException("Every player needs an id.", nameof(playerIds));
                List<List<int>> houses = null;
                for (int attempt = 0; attempt < DistinctAttempts; attempt++)
                {
                    houses = phases.Select(phase => PickHouses(phase, settings.housesPerPhase, random)).ToList();
                    var set = new HashSet<int>(houses.SelectMany(phase => phase));
                    if (!taken.Any(other => other.SetEquals(set))) break;
                }
                taken.Add(new HashSet<int>(houses.SelectMany(phase => phase)));
                foreach (List<int> phase in houses) AddPhaseEvents(settings, playerId, phase, solo, random);
            }
        }

        /// <summary>Eligible houses grouped by board phase: inside the configured range, never the arrival.</summary>
        private static List<List<int>> EligibleHousesByPhase(SpecialCardSettings settings)
        {
            int first = Math.Max(1, settings.firstEligibleHouse);
            int last = Math.Min(BoardJourney.HouseCount - 1, settings.lastEligibleHouse);
            if (last < first) return new List<List<int>>();
            return Enumerable.Range(first, last - first + 1)
                .Where(house => ChallengePhases.For(house).allowSpecialCards)
                .GroupBy(ChallengePhases.IndexOf).Select(group => group.ToList()).ToList();
        }

        /// <summary>Random houses of one phase; at least one eligible house of the phase always stays normal.</summary>
        private static List<int> PickHouses(List<int> eligible, int wanted, Random random)
        {
            int count = Math.Max(0, Math.Min(wanted, eligible.Count - 1));
            var order = eligible.ToList();
            for (int i = order.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            return order.Take(count).OrderBy(house => house).ToList();
        }

        /// <summary>Weighted effects for one phase of one player; the same effect at most maxSameType times per phase.</summary>
        private void AddPhaseEvents(SpecialCardSettings settings, string playerId, List<int> houses, bool solo, Random random)
        {
            var counts = new Dictionary<SpecialCardType, int>();
            var exhausted = new HashSet<SpecialCardType>();
            foreach (int house in houses)
            {
                SpecialCardType type = settings.PickType(random, solo, exhausted);
                // If every allowed type reached its cap (tiny configurations), fall back to the plain weights.
                if (type == SpecialCardType.None) type = settings.PickType(random, solo);
                if (type == SpecialCardType.None) return; // All weights are zero: no special cards.
                counts.TryGetValue(type, out int used);
                counts[type] = ++used;
                if (used >= Math.Max(1, settings.maxSameType)) exhausted.Add(type);
                events.Add(new SpecialCardEvent(playerId, house, type));
            }
        }

        /// <summary>Replaces the plan with saved events (continue). Invalid data is rejected and the plan is left untouched.</summary>
        public bool TryRestore(IReadOnlyList<SpecialCardEvent> saved)
        {
            if (!IsValid(saved)) return false;
            // Copied first: the source may be this plan's own Events view.
            List<SpecialCardEvent> copy = saved.ToList();
            events.Clear();
            events.AddRange(copy);
            return true;
        }

        public void Clear() => events.Clear();

        /// <summary>
        /// The player's unresolved card at a house, if any. SkipTurn is ignored when it cannot pass the turn to anyone,
        /// BackOneHouse when the piece cannot go back. An ignored card stays pending (it was never shown).
        /// </summary>
        public bool TryGetPending(string playerId, int house, bool allowSkipTurn, bool allowBack, out SpecialCardType type)
        {
            int index = IndexOf(playerId, house);
            type = SpecialCardType.None;
            if (index < 0 || events[index].Consumed) return false;
            SpecialCardType candidate = events[index].Type;
            if (candidate == SpecialCardType.SkipTurn && !allowSkipTurn) return false;
            if (candidate == SpecialCardType.BackOneHouse && !allowBack) return false;
            type = candidate;
            return true;
        }

        public bool TryGetPending(string playerId, int house, out SpecialCardType type) => TryGetPending(playerId, house, true, true, out type);

        /// <summary>The player revealed their card: applied once, never again. False when nothing was pending (no double use).</summary>
        public bool TryConsume(string playerId, int house) => TryResolve(playerId, house, SpecialCardState.Activated);

        /// <summary>
        /// The player completed the challenge of that house without revealing their card: the opportunity closes
        /// with no effect. Already activated cards are left as they are.
        /// </summary>
        public bool TryExpire(string playerId, int house) => TryResolve(playerId, house, SpecialCardState.Expired);

        /// <summary>
        /// Closes every pending opportunity of a player behind their current house (their challenges there are already
        /// done). Used when an older save receives its first individual distribution.
        /// </summary>
        public int ExpireBehind(string playerId, int currentHouse)
        {
            int closed = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (!string.Equals(events[i].PlayerId, playerId, StringComparison.Ordinal) || events[i].House >= currentHouse || events[i].Consumed) continue;
                events[i] = events[i].With(SpecialCardState.Expired);
                closed++;
            }
            return closed;
        }

        public SpecialCardState StateOf(string playerId, int house)
        {
            int index = IndexOf(playerId, house);
            return index < 0 ? SpecialCardState.Pending : events[index].State;
        }

        public bool Has(string playerId, int house) => IndexOf(playerId, house) >= 0;

        private bool TryResolve(string playerId, int house, SpecialCardState state)
        {
            int index = IndexOf(playerId, house);
            if (index < 0 || events[index].Consumed) return false;
            events[index] = events[index].With(state);
            return true;
        }

        private int IndexOf(string playerId, int house)
        {
            for (int i = 0; i < events.Count; i++)
                if (events[i].House == house && string.Equals(events[i].PlayerId, playerId, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>
        /// Every event belongs to a player, sits on houses 1-14 (never the arrival), at most one card per player and
        /// house, with a known effect and state. Different players may share a house.
        /// </summary>
        public static bool IsValid(IReadOnlyList<SpecialCardEvent> candidate)
        {
            if (candidate == null) return false;
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (SpecialCardEvent item in candidate)
            {
                if (string.IsNullOrEmpty(item.PlayerId) || item.PlayerId.Length > 128) return false;
                if (item.House < 1 || item.House >= BoardJourney.HouseCount || !keys.Add(item.PlayerId + "\n" + item.House)) return false;
                if (Array.IndexOf(SpecialCardSettings.AllTypes, item.Type) < 0) return false;
                if (!Enum.IsDefined(typeof(SpecialCardState), item.State)) return false;
            }
            return true;
        }

        // ---------- persistence (SaveData stores effect and state by name, readable and independent of enum values) ----------

        public List<SavedSpecialCard> ToSaved() => events.Select(item => new SavedSpecialCard
        {
            player = item.PlayerId, house = item.House, type = item.Type.ToString(), state = item.State.ToString(), consumed = item.Consumed
        }).ToList();

        public static bool TryFromSaved(IReadOnlyList<SavedSpecialCard> saved, out List<SpecialCardEvent> result)
        {
            result = new List<SpecialCardEvent>();
            if (saved == null) return false;
            foreach (SavedSpecialCard item in saved)
            {
                if (item == null || string.IsNullOrEmpty(item.type) || item.type.Length > 32
                    || !Enum.TryParse(item.type, false, out SpecialCardType type) || !Enum.IsDefined(typeof(SpecialCardType), type))
                    return false;
                SpecialCardState state;
                if (string.IsNullOrEmpty(item.state)) state = item.consumed ? SpecialCardState.Activated : SpecialCardState.Pending;
                else if (item.state.Length > 16 || !Enum.TryParse(item.state, false, out state) || !Enum.IsDefined(typeof(SpecialCardState), state)) return false;
                result.Add(new SpecialCardEvent(item.player, item.house, type, state));
            }
            return IsValid(result);
        }
    }
}
