using System;
using System.Collections.Generic;

namespace Memora.Gameplay
{
    /// <summary>
    /// One phase (stage) of the board: a range of houses sharing the same challenge shape. Pure data, no Unity
    /// dependency. The extra slots are cards that are not pairs: the special card of the house (if any) takes one
    /// of them and empty cards fill the rest, so the total never changes. With no extra slot reserved, a special
    /// card is added on top of the pairs (the original behaviour of the intermediate and advanced phases).
    /// </summary>
    [Serializable]
    public sealed class ChallengePhase
    {
        public string name;
        public int firstHouse;
        public int lastHouse;
        /// <summary>Normal pairs to find (the only cards that count towards completion).</summary>
        public int pairCount;
        /// <summary>Fixed slots reserved for non-pair cards (empty or special).</summary>
        public int extraSlots;
        /// <summary>Whether the special-card draw may pick houses of this phase.</summary>
        public bool allowSpecialCards;

        public ChallengePhase() { }
        public ChallengePhase(string name, int firstHouse, int lastHouse, int pairCount, int extraSlots, bool allowSpecialCards)
        {
            this.name = name;
            this.firstHouse = firstHouse;
            this.lastHouse = lastHouse;
            this.pairCount = pairCount;
            this.extraSlots = extraSlots;
            this.allowSpecialCards = allowSpecialCards;
        }

        public bool Contains(int house) => house >= firstHouse && house <= lastHouse;

        /// <summary>Cards shown by a challenge of this phase, with or without a special card.</summary>
        public int TotalCards(bool withSpecial) => ChallengeComposition.TotalFor(pairCount, extraSlots, withSpecial && allowSpecialCards);
    }

    /// <summary>
    /// Single source of truth for the challenge shape of each board phase (pairs, extra cards, special cards).
    ///
    ///   Phase 1 (houses 1-5):   4 pairs + 2 extra slots = always 10 cards (2 empty, or 1 empty + 1 special).
    ///   Phase 2 (houses 6-10):  6 pairs, no reserved slot = 12 cards (13 with a special card), as before.
    ///   Phase 3 (houses 11-15): 8 pairs, no reserved slot = 16 cards (17 with a special card), as before.
    /// </summary>
    public static class ChallengePhases
    {
        private static readonly ChallengePhase[] phases =
        {
            new ChallengePhase("Inicial", 1, BoardJourney.FirstPhaseLastHouse, 4, 2, true),
            new ChallengePhase("Intermediária", 6, 10, 6, 0, true),
            new ChallengePhase("Avançada", 11, BoardJourney.HouseCount, 8, 0, true)
        };

        public static IReadOnlyList<ChallengePhase> All => phases;
        public static int Count => phases.Length;

        /// <summary>Index of the phase holding <paramref name="house"/>, -1 outside the board.</summary>
        public static int IndexOf(int house)
        {
            for (int i = 0; i < phases.Length; i++)
                if (phases[i].Contains(house)) return i;
            return -1;
        }

        /// <summary>Phase of a house (houses outside the board use the closest phase).</summary>
        public static ChallengePhase For(int house)
        {
            int index = IndexOf(house);
            if (index >= 0) return phases[index];
            return house < phases[0].firstHouse ? phases[0] : phases[phases.Length - 1];
        }

        /// <summary>Largest number of cards a challenge can ever show (sizes the card grid once).</summary>
        public static int MaxCards
        {
            get
            {
                int max = 0;
                foreach (ChallengePhase phase in phases) max = Math.Max(max, phase.TotalCards(true));
                return max;
            }
        }
    }
}
