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

        [TestCase(6, 6, 12, 13)] [TestCase(10, 6, 12, 13)] [TestCase(11, 8, 16, 17)] [TestCase(15, 8, 16, 17)]
        public void LaterPhasesKeepTheirPreviousProgression(int house, int pairs, int common, int withSpecial)
        {
            Assert.That(BoardJourney.PairCountFor(house), Is.EqualTo(pairs));
            Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.None).TotalCards, Is.EqualTo(common));
            Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.SkipTurn).TotalCards, Is.EqualTo(withSpecial));
            Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.None).EmptyCount, Is.Zero, "No empty cards outside the first phase.");
        }

        [Test]
        public void PhaseTableIsCentralAndCoversTheWholeBoard()
        {
            Assert.That(ChallengePhases.Count, Is.EqualTo(3));
            for (int house = 1; house <= BoardJourney.HouseCount; house++)
                Assert.That(ChallengePhases.IndexOf(house), Is.EqualTo(house <= 5 ? 0 : house <= 10 ? 1 : 2));
            Assert.That(ChallengePhases.IndexOf(0), Is.EqualTo(-1));
            Assert.That(ChallengePhases.IndexOf(16), Is.EqualTo(-1));
            Assert.That(ChallengePhases.All.All(phase => phase.allowSpecialCards), Is.True, "Every phase may host special cards.");
            Assert.That(ChallengePhases.All[0].TotalCards(false), Is.EqualTo(10));
            Assert.That(ChallengePhases.All[0].TotalCards(true), Is.EqualTo(10));
            Assert.That(ChallengePhases.MaxCards, Is.EqualTo(17), "The grid is sized once for the largest challenge.");
            Assert.That(BoardJourney.MaxPairCount, Is.EqualTo(8));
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
