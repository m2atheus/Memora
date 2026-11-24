using System;
using System.Collections.Generic;

namespace Memora.Gameplay
{
    /// <summary>
    /// Draws the connection pairs of one challenge. Pure logic, no Unity dependency.
    ///
    /// Some pairs have a plausible alternative partner in another pair (a bicycle also uses a helmet, a helicopter
    /// can land at an airport). Such pairs list each other in "avoid with" and are never drawn into the same
    /// challenge, so every card on the grid has exactly one sensible partner and a child is never told that a
    /// reasonable association is wrong. The relation is symmetric: listing it on one side is enough.
    /// </summary>
    public static class ConnectionPairPicker
    {
        /// <summary>Random orders tried before giving up on the "avoid with" rule.</summary>
        public const int Attempts = 64;

        /// <summary>
        /// <paramref name="count"/> distinct pairs in random order, none of them in conflict with another one. When
        /// the conflicts make that impossible (a very small bank), the conflicts are ignored rather than dealing a
        /// smaller challenge. Returns fewer pairs only when the bank itself has fewer distinct pairs.
        /// </summary>
        public static List<T> Pick<T>(IReadOnlyList<T> source, Func<T, string> idOf, Func<T, IEnumerable<string>> avoidOf, int count, Random random)
            => Pick(source, idOf, avoidOf, count, random, null, out _);

        /// <summary>
        /// Same draw for one player, who never gets back a pair from <paramref name="history"/> (the pairs already dealt
        /// to them, oldest first) while the bank still has enough pairs they have not seen. The rules, in priority:
        ///   1. never a pair of the history while unseen pairs are enough;
        ///   2. never two conflicting pairs, when the unseen pairs allow it (otherwise as few conflicts as possible);
        ///   3. only when the unseen pairs are not enough (the bank is exhausted for this player, e.g. after many
        ///      "Volte uma casa"), every unseen pair is used and the rest comes from the pairs seen the longest time
        ///      ago. <paramref name="repeated"/> tells how many: the caller reports it, nothing is repeated silently.
        /// </summary>
        public static List<T> Pick<T>(IReadOnlyList<T> source, Func<T, string> idOf, Func<T, IEnumerable<string>> avoidOf, int count, Random random,
            IReadOnlyList<string> history, out int repeated)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (idOf == null) throw new ArgumentNullException(nameof(idOf));
            if (random == null) throw new ArgumentNullException(nameof(random));
            repeated = 0;
            var pool = new List<T>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (T pair in source)
            {
                string id = pair == null ? null : idOf(pair);
                if (!string.IsNullOrWhiteSpace(id) && ids.Add(id)) pool.Add(pair);
            }
            if (count <= 0 || pool.Count == 0) return new List<T>();
            Dictionary<string, HashSet<string>> conflicts = Conflicts(pool, idOf, avoidOf);
            var seen = new HashSet<string>(history ?? Array.Empty<string>(), StringComparer.Ordinal);
            var fresh = pool.FindAll(pair => !seen.Contains(idOf(pair)));
            if (fresh.Count >= count) return PickAvoiding(fresh, idOf, conflicts, count, random);

            // Exhausted for this player: every unseen pair, then the ones seen the longest time ago.
            Shuffle(fresh, random);
            var result = new List<T>(fresh);
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (T pair in result) taken.Add(idOf(pair));
            if (history != null)
                foreach (string id in history)
                {
                    if (result.Count >= count) break;
                    T old = pool.Find(pair => idOf(pair) == id);
                    if (old == null || !taken.Add(id)) continue;
                    result.Add(old);
                    repeated++;
                }
            return result;
        }

        /// <summary>
        /// <paramref name="count"/> pairs of <paramref name="pool"/> without conflicts when possible. When no random
        /// order allows it, the largest conflict-free selection found is completed with the remaining pairs.
        /// </summary>
        private static List<T> PickAvoiding<T>(List<T> pool, Func<T, string> idOf, Dictionary<string, HashSet<string>> conflicts, int count, Random random)
        {
            List<T> best = null;
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                Shuffle(pool, random);
                var picked = new List<T>(count);
                var blocked = new HashSet<string>(StringComparer.Ordinal);
                foreach (T pair in pool)
                {
                    if (picked.Count == count) break;
                    string id = idOf(pair);
                    if (blocked.Contains(id)) continue;
                    picked.Add(pair);
                    blocked.Add(id);
                    if (conflicts.TryGetValue(id, out HashSet<string> others)) blocked.UnionWith(others);
                }
                if (picked.Count == count) return picked;
                if (best == null || picked.Count > best.Count) best = picked;
            }
            // Fallback (only with a very small pool): the best conflict-free start, completed with other pairs.
            var result = new List<T>(best);
            Shuffle(pool, random);
            foreach (T pair in pool)
            {
                if (result.Count >= count) break;
                if (!result.Contains(pair)) result.Add(pair);
            }
            return result;
        }

        /// <summary>Symmetric conflict table: pair id -> ids of the pairs it must never share a challenge with.</summary>
        public static Dictionary<string, HashSet<string>> Conflicts<T>(IEnumerable<T> pairs, Func<T, string> idOf, Func<T, IEnumerable<string>> avoidOf)
        {
            var table = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            if (avoidOf == null) return table;
            foreach (T pair in pairs)
            {
                string id = idOf(pair);
                IEnumerable<string> avoid = avoidOf(pair);
                if (avoid == null) continue;
                foreach (string other in avoid)
                {
                    if (string.IsNullOrWhiteSpace(other) || other == id) continue;
                    Link(table, id, other);
                    Link(table, other, id);
                }
            }
            return table;
        }

        /// <summary>True when no two of the given pairs conflict.</summary>
        public static bool AreCompatible<T>(IReadOnlyList<T> picked, Func<T, string> idOf, Dictionary<string, HashSet<string>> conflicts)
        {
            for (int i = 0; i < picked.Count; i++)
                for (int j = i + 1; j < picked.Count; j++)
                    if (conflicts.TryGetValue(idOf(picked[i]), out HashSet<string> others) && others.Contains(idOf(picked[j]))) return false;
            return true;
        }

        private static void Link(Dictionary<string, HashSet<string>> table, string from, string to)
        {
            if (!table.TryGetValue(from, out HashSet<string> set)) table[from] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(to);
        }

        private static void Shuffle<T>(IList<T> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); T item = list[i]; list[i] = list[j]; list[j] = item; }
        }
    }
}
