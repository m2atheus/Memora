using System.Collections.Generic;
using System.Linq;
using Memora.Gameplay;
using NUnit.Framework;

namespace Memora.Tests
{
    /// <summary>Card counts per phase and the shuffled slot order (pure logic, no scene).</summary>
    public sealed class ChallengeCompositionTests
    {
        private static readonly SpecialCardType[] AnySpecial = { SpecialCardType.None, SpecialCardType.BackOneHouse, SpecialCardType.SkipTurn, SpecialCardType.ForwardOneHouse };

        [Test]
        public void FirstPhaseAlwaysShowsTenCards()
        {
            for (int house = 1; house <= BoardJourney.FirstPhaseLastHouse; house++)
                foreach (SpecialCardType special in AnySpecial)
                {
                    ChallengeComposition composition = ChallengeComposition.ForHouse(house, BoardJourney.PairCountFor(house), special);
                    Assert.That(composition.TotalCards, Is.EqualTo(10), $"House {house}, {special}: never 9 or 11 cards.");
                    Assert.That(composition.PairCount, Is.EqualTo(4), "Still 4 pairs to complete the challenge.");
                    Assert.That(composition.ExtraCount, Is.EqualTo(2), "Two extra cards, always.");
                }
        }

        [Test]
        public void CommonAndSpecialFirstPhaseChallenges()
        {
            ChallengeComposition common = ChallengeComposition.ForHouse(3, 4, SpecialCardType.None);
            Assert.That((common.NormalCount, common.EmptyCount, common.SpecialCount, common.TotalCards), Is.EqualTo((8, 2, 0, 10)));
            ChallengeComposition special = ChallengeComposition.ForHouse(3, 4, SpecialCardType.BackOneHouse);
            Assert.That((special.NormalCount, special.EmptyCount, special.SpecialCount, special.TotalCards), Is.EqualTo((8, 1, 1, 10)),
                "The special card replaces one empty card instead of being added on top.");
            Assert.That(special.Special, Is.EqualTo(SpecialCardType.BackOneHouse));
        }

        /// <summary>Saves made before difficulties existed keep their original progression ("Classic").</summary>
        [TestCase(6, 6, 12, 13)] [TestCase(10, 6, 12, 13)] [TestCase(11, 8, 16, 17)] [TestCase(15, 8, 16, 17)]
        public void ClassicDifficultyKeepsThePreviousProgression(int house, int pairs, int common, int withSpecial)
        {
            Assert.That(BoardJourney.PairCountFor(house, GameDifficulty.Classic), Is.EqualTo(pairs));
            Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.None, GameDifficulty.Classic).TotalCards, Is.EqualTo(common));
            Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.SkipTurn, GameDifficulty.Classic).TotalCards, Is.EqualTo(withSpecial));
            Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.None, GameDifficulty.Classic).EmptyCount, Is.Zero, "No empty cards outside the first phase.");
            Assert.That(ChallengeComposition.ForHouse(3, 4, SpecialCardType.None, GameDifficulty.Classic).TotalCards, Is.EqualTo(10), "Classic first phase: 10 cards.");
        }

        /// <summary>
        /// The requested table, for every house of every phase, with and without a special card: the pairs of the
        /// phase plus exactly 2 extra cards (2 empty, or 1 empty + 1 special), so the total never changes.
        /// </summary>
        [TestCase(GameDifficulty.Easy, 10, 10, 10, 4, 4, 4)]
        [TestCase(GameDifficulty.Medium, 10, 14, 18, 4, 6, 8)]
        [TestCase(GameDifficulty.Hard, 18, 20, 24, 8, 9, 11)]
        public void EachDifficultyDealsItsCardsPerPhase(GameDifficulty difficulty, int first, int second, int third, int firstPairs, int secondPairs, int thirdPairs)
        {
            int[] totals = { first, second, third }, pairs = { firstPairs, secondPairs, thirdPairs };
            for (int house = 1; house < BoardJourney.HouseCount; house++)
            {
                int phase = ChallengePhases.IndexOf(house);
                Assert.That(BoardJourney.PairCountFor(house, difficulty), Is.EqualTo(pairs[phase]), $"{difficulty}, house {house}: pairs.");
                foreach (SpecialCardType special in AnySpecial.Concat(new[] { SpecialCardType.Shuffle }))
                {
                    ChallengeComposition composition = ChallengeComposition.ForHouse(house, pairs[phase], special, difficulty);
                    Assert.That(composition.TotalCards, Is.EqualTo(totals[phase]), $"{difficulty}, house {house}, {special}: total.");
                    Assert.That(composition.NormalCount, Is.EqualTo(pairs[phase] * 2), "Only complete pairs.");
                    Assert.That(composition.ExtraCount, Is.EqualTo(2), "Two extra cards, always.");
                    Assert.That(composition.EmptyCount, Is.EqualTo(special == SpecialCardType.None ? 2 : 1), "The special card replaces one empty card.");
                    MemoryCardKind[] slots = composition.BuildSlots(new System.Random(house * 31 + (int)special));
                    Assert.That(slots.Length, Is.EqualTo(totals[phase]));
                    Assert.That(slots.Count(kind => kind == MemoryCardKind.Normal), Is.EqualTo(pairs[phase] * 2));
                    Assert.That(slots.Count(kind => kind == MemoryCardKind.Special), Is.EqualTo(special == SpecialCardType.None ? 0 : 1));
                }
            }
        }

        [Test]
        public void MediumExampleUsesEachPlayersOwnHouse()
        {
            // The example of the request: one match in Médio, three players on houses 3, 7 and 12.
            var journey = new BoardJourney();
            journey.Configure(3, GameDifficulty.Medium);
            journey.Restore(new[] { 3, 7, 12 });
            int[] cards = Enumerable.Range(0, 3)
                .Select(player => ChallengeComposition.ForHouse(journey.HouseOf(player), journey.PairCountAt(journey.HouseOf(player)), SpecialCardType.None, journey.Difficulty).TotalCards)
                .ToArray();
            Assert.That(cards, Is.EqualTo(new[] { 10, 14, 18 }), "Each player's own phase, never a phase shared by the team.");
            journey.Configure(2, GameDifficulty.Easy);
            Assert.That(journey.Difficulty, Is.EqualTo(GameDifficulty.Easy), "A new match sets its own difficulty.");
            journey.Restore(new[] { 4, 14 });
            Assert.That(journey.Difficulty, Is.EqualTo(GameDifficulty.Easy), "Restoring houses never changes the difficulty.");
            Assert.That(journey.PairCountAt(14), Is.EqualTo(4));
        }

        [Test]
        public void DifficultiesAreNamedAndSavedByName()
        {
            Assert.That(GameDifficulties.Selectable, Is.EqualTo(new[] { GameDifficulty.Easy, GameDifficulty.Medium, GameDifficulty.Hard }));
            Assert.That(ChallengePhases.DefaultDifficulty, Is.EqualTo(GameDifficulty.Medium), "Médio is the default for new matches.");
            Assert.That(GameDifficulties.Selectable.Select(GameDifficulties.Label), Is.EqualTo(new[] { "Fácil", "Médio", "Difícil" }));
            Assert.That(GameDifficulties.Selectable.Select(GameDifficulties.Description),
                Is.EqualTo(new[] { "Menos cartas para começar.", "Mais cartas a cada fase.", "Muitas cartas desde o início." }));
            Assert.That(GameDifficulties.IsSelectable(GameDifficulty.Classic), Is.False, "Compatibility only, never offered.");
            foreach (GameDifficulty value in GameDifficulties.Selectable.Append(GameDifficulty.Classic))
            {
                Assert.That(GameDifficulties.TryParse(GameDifficulties.ToSaved(value), out GameDifficulty parsed) && parsed == value, Is.True);
            }
            foreach (string invalid in new[] { null, "", "1", "-1", "medium", "Impossible", new string('A', 40) })
                Assert.That(GameDifficulties.TryParse(invalid, out _), Is.False, "Rejected: " + invalid);
        }

        [Test]
        public void PhaseTableIsCentralAndCoversTheWholeBoard()
        {
            Assert.That(ChallengePhases.Count, Is.EqualTo(3));
            for (int house = 1; house <= BoardJourney.HouseCount; house++)
                Assert.That(ChallengePhases.IndexOf(house), Is.EqualTo(house <= 5 ? 0 : house <= 10 ? 1 : 2));
            Assert.That(ChallengePhases.IndexOf(0), Is.EqualTo(-1));
            Assert.That(ChallengePhases.IndexOf(16), Is.EqualTo(-1));
            foreach (GameDifficulty difficulty in GameDifficulties.Selectable.Append(GameDifficulty.Classic))
            {
                IReadOnlyList<ChallengePhase> phases = ChallengePhases.Of(difficulty);
                Assert.That(phases.Count, Is.EqualTo(3));
                Assert.That(phases.All(phase => phase.allowSpecialCards), Is.True, "Every phase may host special cards.");
                for (int i = 0; i < 3; i++)
                    Assert.That((phases[i].firstHouse, phases[i].lastHouse), Is.EqualTo((ChallengePhases.All[i].firstHouse, ChallengePhases.All[i].lastHouse)),
                        "The phase boundaries are the same in every difficulty.");
            }
            Assert.That(ChallengePhases.All[0].TotalCards(false), Is.EqualTo(10));
            Assert.That(ChallengePhases.All[0].TotalCards(true), Is.EqualTo(10));
            Assert.That(ChallengePhases.MaxCards, Is.EqualTo(24), "The grid is sized once for the largest challenge (Difícil, phase 3).");
            Assert.That(BoardJourney.MaxPairCount, Is.EqualTo(11));
            Assert.That(Enumerable.Range(0, 3).Select(ChallengePhases.MaxPairCountOfPhase), Is.EqualTo(new[] { 8, 9, 11 }));
        }

        [Test]
        public void SlotsKeepTheCountsAndAreShuffledEveryChallenge()
        {
            ChallengeComposition special = ChallengeComposition.ForHouse(4, 4, SpecialCardType.SkipTurn);
            ChallengeComposition common = ChallengeComposition.ForHouse(4, 4, SpecialCardType.None);
            var specialSlots = new HashSet<int>();
            var emptySlots = new HashSet<int>();
            var orders = new HashSet<string>();
            for (int seed = 0; seed < 400; seed++)
            {
                MemoryCardKind[] slots = special.BuildSlots(new System.Random(seed));
                Assert.That(slots.Length, Is.EqualTo(10));
                Assert.That(slots.Count(kind => kind == MemoryCardKind.Normal), Is.EqualTo(8));
                Assert.That(slots.Count(kind => kind == MemoryCardKind.Empty), Is.EqualTo(1));
                Assert.That(slots.Count(kind => kind == MemoryCardKind.Special), Is.EqualTo(1));
                specialSlots.Add(System.Array.IndexOf(slots, MemoryCardKind.Special));

                MemoryCardKind[] plain = common.BuildSlots(new System.Random(seed));
                Assert.That(plain.Count(kind => kind == MemoryCardKind.Empty), Is.EqualTo(2));
                Assert.That(plain.Any(kind => kind == MemoryCardKind.Special), Is.False);
                for (int i = 0; i < plain.Length; i++) if (plain[i] == MemoryCardKind.Empty) emptySlots.Add(i);
                orders.Add(string.Join(",", plain));
            }
            Assert.That(specialSlots, Is.EquivalentTo(Enumerable.Range(0, 10)), "The special card can be anywhere.");
            Assert.That(emptySlots, Is.EquivalentTo(Enumerable.Range(0, 10)), "Empty cards are not always the last ones.");
            Assert.That(orders.Count, Is.GreaterThan(30), "A new order every challenge.");
        }

        [Test]
        public void ChallengesWithoutAHouseReserveNoExtraSlots()
        {
            Assert.That(ChallengeComposition.ForHouse(0, 4, SpecialCardType.None).TotalCards, Is.EqualTo(8));
            Assert.That(ChallengeComposition.ForHouse(0, 4, SpecialCardType.BackOneHouse).TotalCards, Is.EqualTo(9));
        }
    }
}
