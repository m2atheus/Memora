using System;
using System.Collections.Generic;
using System.Linq;
using Memora.Models;

namespace Memora.Gameplay
{
    /// <summary>One special card tied to a board house for the whole match.</summary>
    public readonly struct SpecialCardEvent : IEquatable<SpecialCardEvent>
    {
        public int House { get; }
        public SpecialCardType Type { get; }
        /// <summary>Activated once already: from then on the house hosts a normal challenge, for every player.</summary>
        public bool Consumed { get; }

        public SpecialCardEvent(int house, SpecialCardType type, bool consumed = false)
        {
            House = house;
            Type = type;
            Consumed = consumed;
        }

        public SpecialCardEvent AsConsumed() => new SpecialCardEvent(House, Type, true);
        public bool Equals(SpecialCardEvent other) => House == other.House && Type == other.Type && Consumed == other.Consumed;
        public override bool Equals(object obj) => obj is SpecialCardEvent other && Equals(other);
        public override int GetHashCode() => (House * 31 + (int)Type) * 2 + (Consumed ? 1 : 0);
        public override string ToString() => $"{House}:{Type}{(Consumed ? " (usada)" : string.Empty)}";
    }

    /// <summary>
    /// The special-card distribution of one match: drawn once when a new match is prepared, restored (never
    /// redrawn) when a saved match continues, and consumed globally: a card that was activated never comes back,
    /// whoever visits its house later. No Unity dependency, so it is fully unit-testable.
    /// </summary>
    public sealed class SpecialCardPlan
    {
        private readonly List<SpecialCardEvent> events = new List<SpecialCardEvent>();

        public IReadOnlyList<SpecialCardEvent> Events => events.AsReadOnly();
        public int Count => events.Count;
        public int RemainingCount => events.Count(item => !item.Consumed);

        /// <summary>
        /// Draws 3 to 4 (configurable) eligible houses with a minimum gap between them and a weighted effect for
        /// each one. Solo matches only draw solo-compatible effects. With <see cref="SpecialCardSettings.balanceAcrossPhases"/>
        /// the houses are spread over the board phases (every phase gets its share before any phase gets a second
        /// one), instead of a free draw that often piled every card into the same phase.
        /// </summary>
        public void Generate(SpecialCardSettings settings, bool solo, System.Random random)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (random == null) throw new ArgumentNullException(nameof(random));
            events.Clear();
            int first = Math.Max(1, settings.firstEligibleHouse);
            int last = Math.Min(BoardJourney.HouseCount - 1, settings.lastEligibleHouse);
            if (last < first) return;
            var eligible = Enumerable.Range(first, last - first + 1)
                .Where(house => ChallengePhases.For(house).allowSpecialCards).ToList();
            if (eligible.Count == 0) return;
            int min = Math.Max(0, Math.Min(settings.minSpecialHouses, settings.maxSpecialHouses));
            int max = Math.Max(0, Math.Max(settings.minSpecialHouses, settings.maxSpecialHouses));
            // Never every house: at least one eligible house always stays a normal challenge.
            max = Math.Min(max, Math.Max(0, eligible.Count - 1));
            min = Math.Min(min, max);
            int target = random.Next(min, max + 1);
            if (target == 0) return;

            int gap = Math.Max(1, settings.minHouseGap);
            List<int> houses = (settings.balanceAcrossPhases ? PickBalanced(eligible, target, gap, random) : null)
                ?? PickHouses(eligible, target, gap, random);
            var counts = new Dictionary<SpecialCardType, int>();
            var exhausted = new HashSet<SpecialCardType>();
            foreach (int house in houses.OrderBy(value => value))
            {
                SpecialCardType type = settings.PickType(random, solo, exhausted);
                // If every allowed type reached its cap (tiny configurations), fall back to the plain weights.
                if (type == SpecialCardType.None) type = settings.PickType(random, solo);
                if (type == SpecialCardType.None) break; // All weights are zero: no special cards this match.
                counts.TryGetValue(type, out int used);
                counts[type] = ++used;
                if (used >= Math.Max(1, settings.maxSameType)) exhausted.Add(type);
                events.Add(new SpecialCardEvent(house, type));
            }
        }

        /// <summary>
        /// Phase-balanced draw: each phase with eligible houses receives target / phases houses, and the remainder goes
        /// to different random phases (4 cards over 3 phases = 2 + 1 + 1, the doubled phase varying per match).
        /// Houses inside a phase are random and keep the gap to every other pick, across phase borders too.
        /// Returns null when the configuration cannot be balanced (the caller then uses the free draw).
        /// </summary>
        private static List<int> PickBalanced(IReadOnlyList<int> eligible, int target, int gap, System.Random random)
        {
            List<List<int>> phases = eligible.GroupBy(ChallengePhases.IndexOf).Select(group => group.ToList()).ToList();
            if (phases.Count < 2) return null;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                var quota = new int[phases.Count];
                for (int i = 0; i < quota.Length; i++) quota[i] = target / phases.Count;
                List<int> order = Shuffled(Enumerable.Range(0, phases.Count).ToList(), random);
                for (int i = 0; i < target % phases.Count; i++) quota[order[i]]++;
                var chosen = new List<int>();
                bool complete = true;
                // Phases are filled in random order, so no phase is always picked first (and favoured by the gap).
                foreach (int phase in Shuffled(Enumerable.Range(0, phases.Count).ToList(), random))
                {
                    int needed = quota[phase];
                    foreach (int house in Shuffled(phases[phase].ToList(), random))
                    {
                        if (needed == 0) break;
                        if (chosen.All(other => Math.Abs(other - house) >= gap)) { chosen.Add(house); needed--; }
                    }
                    if (needed > 0) { complete = false; break; }
                }
                if (complete) return chosen;
            }
            return null;
        }

        private static List<int> Shuffled(List<int> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
            return list;
        }

        /// <summary>Random houses respecting the gap; the gap is relaxed only if the configuration makes it impossible.</summary>
        private static List<int> PickHouses(IReadOnlyList<int> eligible, int target, int gap, System.Random random)
        {
            for (int currentGap = gap; currentGap >= 1; currentGap--)
            {
                // A few shuffled attempts: a greedy pass can get stuck on a tight gap, another order may not.
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var order = eligible.ToList();
                    for (int i = order.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
                    var chosen = new List<int>();
                    foreach (int house in order)
                    {
                        if (chosen.All(other => Math.Abs(other - house) >= currentGap)) chosen.Add(house);
                        if (chosen.Count == target) return chosen;
                    }
                }
            }
            return eligible.Take(target).ToList();
        }

        /// <summary>Replaces the plan with saved events (continue). Invalid data is rejected and the plan is left untouched.</summary>
        public bool TryRestore(IReadOnlyList<SpecialCardEvent> saved)
        {
            if (!IsValid(saved)) return false;
            events.Clear();
            events.AddRange(saved.OrderBy(item => item.House));
            return true;
        }

        public void Clear() => events.Clear();

        /// <summary>The unconsumed card of a house, if any. SkipTurn is ignored when it cannot pass the turn to anyone.</summary>
        public bool TryGetPending(int house, bool allowSkipTurn, out SpecialCardType type)
            => TryGetPending(house, allowSkipTurn, true, out type);

        /// <summary>
        /// Same, and BackOneHouse is ignored when the piece cannot go back (house 1). An ignored card is not
        /// consumed: the house simply hosts a normal challenge this time.
        /// </summary>
        public bool TryGetPending(int house, bool allowSkipTurn, bool allowBack, out SpecialCardType type)
        {
            foreach (SpecialCardEvent item in events)
            {
                if (item.House != house || item.Consumed) continue;
                if (item.Type == SpecialCardType.SkipTurn && !allowSkipTurn) break;
                if (item.Type == SpecialCardType.BackOneHouse && !allowBack) break;
                type = item.Type;
                return true;
            }
            type = SpecialCardType.None;
            return false;
        }

        /// <summary>Marks a house's card as used. Returns false if there was nothing left to consume (no double use).</summary>
        public bool TryConsume(int house)
        {
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].House != house || events[i].Consumed) continue;
                events[i] = events[i].AsConsumed();
                return true;
            }
            return false;
        }

        /// <summary>Houses 1-14, at most one card per house, known effects only.</summary>
        public static bool IsValid(IReadOnlyList<SpecialCardEvent> candidate)
        {
            if (candidate == null || candidate.Count >= BoardJourney.HouseCount) return false;
            var houses = new HashSet<int>();
            foreach (SpecialCardEvent item in candidate)
            {
                if (item.House < 1 || item.House >= BoardJourney.HouseCount || !houses.Add(item.House)) return false;
                if (Array.IndexOf(SpecialCardSettings.AllTypes, item.Type) < 0) return false;
            }
            return true;
        }

        // ---------- persistence (SaveData stores the effect by name, readable and independent of enum values) ----------

        public List<SavedSpecialCard> ToSaved() => events.Select(item => new SavedSpecialCard
        {
            house = item.House, type = item.Type.ToString(), consumed = item.Consumed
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
                result.Add(new SpecialCardEvent(item.house, type, item.consumed));
            }
            return IsValid(result);
        }
    }
}
