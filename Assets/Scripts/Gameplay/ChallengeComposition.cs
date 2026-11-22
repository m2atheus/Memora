using System;

namespace Memora.Gameplay
{
    /// <summary>
    /// Behaviour of a card slot. The kind (never the card's picture) decides what a click does: Normal cards go
    /// to MemorySession and form pairs, Empty cards are harmless distractors, Special cards trigger an effect.
    /// </summary>
    public enum MemoryCardKind
    {
        /// <summary>One card of an association pair; the only kind counted towards completion.</summary>
        Normal = 0,
        /// <summary>No pair, no effect, no penalty: reveals a neutral face once and stays shown.</summary>
        Empty = 1,
        /// <summary>The house's special card (effect from <see cref="SpecialCardType"/>), activated once.</summary>
        Special = 2
    }

    /// <summary>
    /// Card counts of one challenge and its shuffled slot order. Pure logic, no Unity dependency.
    /// The special card replaces one of the reserved extra slots (never added on top of them); empty cards fill
    /// the remaining reserved slots. Without reserved slots the special card takes an additional slot.
    /// </summary>
    public readonly struct ChallengeComposition
    {
        public int PairCount { get; }
        public int EmptyCount { get; }
        public SpecialCardType Special { get; }
        public bool HasSpecial => Special != SpecialCardType.None;
        public int NormalCount => PairCount * 2;
        public int SpecialCount => HasSpecial ? 1 : 0;
        public int ExtraCount => EmptyCount + SpecialCount;
        public int TotalCards => NormalCount + ExtraCount;

        private ChallengeComposition(int pairCount, int emptyCount, SpecialCardType special)
        {
            PairCount = pairCount;
            EmptyCount = emptyCount;
            Special = special;
        }

        /// <summary>Total cards of a challenge with <paramref name="pairCount"/> pairs and the reserved slots.</summary>
        public static int TotalFor(int pairCount, int extraSlots, bool hasSpecial)
            => pairCount * 2 + Math.Max(Math.Max(0, extraSlots), hasSpecial ? 1 : 0);

        public static ChallengeComposition Create(int pairCount, int extraSlots, SpecialCardType special)
        {
            if (pairCount < 1) throw new ArgumentOutOfRangeException(nameof(pairCount));
            extraSlots = Math.Max(0, extraSlots);
            int empty = Math.Max(0, extraSlots - (special != SpecialCardType.None ? 1 : 0));
            return new ChallengeComposition(pairCount, empty, special);
        }

        /// <summary>Same as <see cref="ForHouse(int, int, SpecialCardType, GameDifficulty)"/> in the default difficulty.</summary>
        public static ChallengeComposition ForHouse(int house, int pairCount, SpecialCardType special)
            => ForHouse(house, pairCount, special, ChallengePhases.DefaultDifficulty);

        /// <summary>
        /// Composition of the challenge of a house: the phase of the house, in the match's difficulty, decides the
        /// reserved slots and whether a special card may appear there. <paramref name="pairCount"/> is the running
        /// challenge's own pair count. A house outside the board (0: a challenge opened without a house) gets no
        /// reserved slots.
        /// </summary>
        public static ChallengeComposition ForHouse(int house, int pairCount, SpecialCardType special, GameDifficulty difficulty)
        {
            int index = ChallengePhases.IndexOf(house);
            if (index < 0) return Create(pairCount, 0, special);
            ChallengePhase phase = ChallengePhases.Of(difficulty)[index];
            return Create(pairCount, phase.extraSlots, phase.allowSpecialCards ? special : SpecialCardType.None);
        }

        /// <summary>
        /// Every slot of the grid with its kind, fully shuffled: normal, empty and special cards can land anywhere,
        /// and nothing about the order reveals which is which.
        /// </summary>
        public MemoryCardKind[] BuildSlots(Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            var slots = new MemoryCardKind[TotalCards];
            int index = 0;
            for (int i = 0; i < NormalCount; i++) slots[index++] = MemoryCardKind.Normal;
            for (int i = 0; i < EmptyCount; i++) slots[index++] = MemoryCardKind.Empty;
            if (HasSpecial) slots[index] = MemoryCardKind.Special;
            for (int i = slots.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (slots[i], slots[j]) = (slots[j], slots[i]);
            }
            return slots;
        }

        public override string ToString() => $"{PairCount} pares + {EmptyCount} vazias + {SpecialCount} especial = {TotalCards}";
    }
}
