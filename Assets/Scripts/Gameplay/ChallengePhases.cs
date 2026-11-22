using System;
using System.Collections.Generic;

namespace Memora.Gameplay
{
    /// <summary>
    /// Challenge difficulty of a match, chosen once in "Preparar partida" and shared by every participant. It only
    /// changes how many cards each challenge deals (see <see cref="ChallengePhases"/>); turns, special cards, empty
    /// cards and individual progress follow the same rules in every difficulty.
    /// </summary>
    public enum GameDifficulty
    {
        /// <summary>10 cards in every phase.</summary>
        Easy = 0,
        /// <summary>10, 14 and 18 cards: grows with the phase (default for new matches).</summary>
        Medium = 1,
        /// <summary>18, 20 and 24 cards: many cards from the start.</summary>
        Hard = 2,
        /// <summary>
        /// Compatibility only (never offered in the setup): the card counts used before difficulties existed
        /// (10, 12/13 and 16/17 cards). Saves without a difficulty continue with it, so their unfinished
        /// challenges stay exactly as they were dealt.
        /// </summary>
        Classic = 3
    }

    /// <summary>Names and descriptions of the difficulties, and their persisted form (the enum name).</summary>
    public static class GameDifficulties
    {
        /// <summary>The options of the setup screen, in display order.</summary>
        public static readonly GameDifficulty[] Selectable = { GameDifficulty.Easy, GameDifficulty.Medium, GameDifficulty.Hard };

        public static bool IsKnown(GameDifficulty difficulty) => Enum.IsDefined(typeof(GameDifficulty), difficulty);
        public static bool IsSelectable(GameDifficulty difficulty) => Array.IndexOf(Selectable, difficulty) >= 0;

        public static string Label(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Easy: return "Fácil";
                case GameDifficulty.Hard: return "Difícil";
                case GameDifficulty.Classic: return "Clássico";
                default: return "Médio";
            }
        }

        public static string Description(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Easy: return "Menos cartas para começar.";
                case GameDifficulty.Hard: return "Muitas cartas desde o início.";
                case GameDifficulty.Classic: return "Quantidade de cartas das versões anteriores.";
                default: return "Mais cartas a cada fase.";
            }
        }

        /// <summary>Saved by name ("Easy", "Medium", "Hard", "Classic"), independent of the enum values.</summary>
        public static string ToSaved(GameDifficulty difficulty) => difficulty.ToString();

        /// <summary>Strict parse of a saved name; numbers, unknown names and empty values are rejected.</summary>
        public static bool TryParse(string value, out GameDifficulty difficulty)
        {
            difficulty = ChallengePhases.DefaultDifficulty;
            if (string.IsNullOrEmpty(value) || value.Length > 16 || char.IsDigit(value[0]) || value[0] == '-') return false;
            return Enum.TryParse(value, false, out difficulty) && IsKnown(difficulty);
        }
    }

    /// <summary>
    /// One phase (stage) of the board: a range of houses sharing the same challenge shape. Pure data, no Unity
    /// dependency. The extra slots are cards that are not pairs: the special card of the house (if any) takes one
    /// of them and empty cards fill the rest, so the total never changes. With no extra slot reserved, a special
    /// card is added on top of the pairs (only the <see cref="GameDifficulty.Classic"/> intermediate and advanced
    /// phases, kept for older saves).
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
    /// Single source of truth for the challenge shape of each board phase in each difficulty (pairs, extra cards,
    /// special cards). The phase boundaries never change: houses 1-5, 6-10 and 11-15. Every selectable difficulty
    /// reserves 2 extra slots per challenge (2 empty cards, or 1 empty card + the special card):
    ///
    ///   Easy:    4 pairs | 4 pairs | 4 pairs   = 10 | 10 | 10 cards
    ///   Medium:  4 pairs | 6 pairs | 8 pairs   = 10 | 14 | 18 cards (default)
    ///   Hard:    8 pairs | 9 pairs | 11 pairs  = 18 | 20 | 24 cards
    ///   Classic: 4 pairs + 2 extra | 6 pairs | 8 pairs = 10 | 12 (13) | 16 (17) cards (older saves only)
    ///
    /// Change a number here and every rule (dealing, validation of saved challenges, grid capacity, special-card
    /// houses) follows; nothing else hard-codes card counts.
    /// </summary>
    public static class ChallengePhases
    {
        /// <summary>Difficulty of a new match when nothing else was chosen.</summary>
        public const GameDifficulty DefaultDifficulty = GameDifficulty.Medium;
        /// <summary>Extra (non-pair) slots of every selectable difficulty.</summary>
        public const int ExtraSlots = 2;

        private static readonly ChallengePhase[] easy = Table(4, 4, 4, ExtraSlots, ExtraSlots);
        private static readonly ChallengePhase[] medium = Table(4, 6, 8, ExtraSlots, ExtraSlots);
        private static readonly ChallengePhase[] hard = Table(8, 9, 11, ExtraSlots, ExtraSlots);
        /// <summary>The original table: reserved slots only in the first phase.</summary>
        private static readonly ChallengePhase[] classic = Table(4, 6, 8, ExtraSlots, 0);

        private static ChallengePhase[] Table(int firstPairs, int secondPairs, int thirdPairs, int firstExtra, int laterExtra) => new[]
        {
            new ChallengePhase("Inicial", 1, BoardJourney.FirstPhaseLastHouse, firstPairs, firstExtra, true),
            new ChallengePhase("Intermediária", BoardJourney.FirstPhaseLastHouse + 1, 10, secondPairs, laterExtra, true),
            new ChallengePhase("Avançada", 11, BoardJourney.HouseCount, thirdPairs, laterExtra, true)
        };

        /// <summary>Phases of the default difficulty (boundaries and special-card rules are the same in all of them).</summary>
        public static IReadOnlyList<ChallengePhase> All => medium;
        public static int Count => medium.Length;

        /// <summary>Phases of a difficulty; an unknown value uses the default difficulty.</summary>
        public static IReadOnlyList<ChallengePhase> Of(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Easy: return easy;
                case GameDifficulty.Hard: return hard;
                case GameDifficulty.Classic: return classic;
                default: return medium;
            }
        }

        /// <summary>Index of the phase holding <paramref name="house"/>, -1 outside the board (same in every difficulty).</summary>
        public static int IndexOf(int house)
        {
            for (int i = 0; i < medium.Length; i++)
                if (medium[i].Contains(house)) return i;
            return -1;
        }

        /// <summary>Phase of a house in the default difficulty (houses outside the board use the closest phase).</summary>
        public static ChallengePhase For(int house) => For(house, DefaultDifficulty);

        /// <summary>Phase of a house in a difficulty (houses outside the board use the closest phase).</summary>
        public static ChallengePhase For(int house, GameDifficulty difficulty)
        {
            IReadOnlyList<ChallengePhase> phases = Of(difficulty);
            int index = IndexOf(house);
            if (index >= 0) return phases[index];
            return house < phases[0].firstHouse ? phases[0] : phases[phases.Count - 1];
        }

        /// <summary>Largest number of cards a challenge can ever show, in any difficulty (sizes the card grid once).</summary>
        public static int MaxCards
        {
            get
            {
                int max = 0;
                foreach (GameDifficulty difficulty in AllDifficulties)
                    foreach (ChallengePhase phase in Of(difficulty)) max = Math.Max(max, phase.TotalCards(true));
                return max;
            }
        }

        /// <summary>Largest number of pairs a challenge can ever ask for, in any difficulty.</summary>
        public static int MaxPairCount
        {
            get
            {
                int max = 0;
                foreach (GameDifficulty difficulty in AllDifficulties)
                    foreach (ChallengePhase phase in Of(difficulty)) max = Math.Max(max, phase.pairCount);
                return max;
            }
        }

        /// <summary>Largest number of pairs a phase asks for in any difficulty (the card bank must cover it).</summary>
        public static int MaxPairCountOfPhase(int phaseIndex)
        {
            int max = 0;
            foreach (GameDifficulty difficulty in AllDifficulties)
            {
                IReadOnlyList<ChallengePhase> phases = Of(difficulty);
                if (phaseIndex >= 0 && phaseIndex < phases.Count) max = Math.Max(max, phases[phaseIndex].pairCount);
            }
            return max;
        }

        private static readonly GameDifficulty[] AllDifficulties = (GameDifficulty[])Enum.GetValues(typeof(GameDifficulty));
    }
}
