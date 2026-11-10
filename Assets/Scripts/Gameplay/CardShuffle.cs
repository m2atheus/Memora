using System;
using System.Collections.Generic;
using System.Linq;

namespace Memora.Gameplay
{
    /// <summary>
    /// Permutation used by the "Embaralhamento" card. Pure logic, no Unity dependency.
    /// Every card taking part moves (a single random cycle, so no card stays in place) and, whenever the cards
    /// are not all alike, the visible arrangement is guaranteed to differ: swapping the two copies of the same pair
    /// would look identical, so such a result is redrawn.
    /// </summary>
    public static class CardShuffle
    {
        /// <summary>
        /// <paramref name="signatures"/> describes what each participating card shows (same text = same picture/kind).
        /// Returns <c>target</c> where the card at participant position <c>i</c> moves to position <c>target[i]</c>.
        /// </summary>
        public static int[] Plan(IReadOnlyList<string> signatures, Random random)
        {
            if (signatures == null) throw new ArgumentNullException(nameof(signatures));
            if (random == null) throw new ArgumentNullException(nameof(random));
            int count = signatures.Count;
            int[] identity = Enumerable.Range(0, count).ToArray();
            if (count < 2) return identity;
            bool canDiffer = signatures.Distinct(StringComparer.Ordinal).Count() > 1;
            for (int attempt = 0; attempt < 64; attempt++)
            {
                int[] target = RandomCycle(count, random);
                if (!canDiffer || ChangesArrangement(signatures, target)) return target;
            }
            // Deterministic fallback: shifting every card one place along always changes a non-uniform arrangement.
            return identity.Select(i => (i + 1) % count).ToArray();
        }

        /// <summary>True when at least one position shows something different after the move.</summary>
        public static bool ChangesArrangement(IReadOnlyList<string> signatures, IReadOnlyList<int> target)
        {
            for (int i = 0; i < target.Count; i++)
                if (!string.Equals(signatures[i], signatures[target[i]], StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Sattolo's algorithm: a uniformly random permutation made of one cycle (no fixed point).</summary>
        private static int[] RandomCycle(int count, Random random)
        {
            int[] result = Enumerable.Range(0, count).ToArray();
            for (int i = count - 1; i > 0; i--)
            {
                int j = random.Next(i);
                (result[i], result[j]) = (result[j], result[i]);
            }
            return result;
        }
    }
}
