using System.Collections.Generic;
using System.Linq;
using Memora.Gameplay;
using Memora.Levels.Memory;
using Memora.Models;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    public sealed class EducationalCardsTests
    {
        private const string BankPath = "Assets/ScriptableObjects/Gameplay/CartasEducativasFase1.asset";

        /// <summary>80 entries in 40 theme pairs, like the real bank (no sprites needed for the draw logic).</summary>
        private static List<EducationalCardBank.Entry> FakeBank(int count = 80)
        {
            var entries = new List<EducationalCardBank.Entry>();
            for (int i = 0; i < count; i++)
                entries.Add(new EducationalCardBank.Entry("card" + i, "Carta " + i, null, "tema" + i / 16, "par" + i / 2));
            return entries;
        }

        [Test]
        public void DrawUsesDifferentImagesAndNeverTwoOfTheSameThemePair()
        {
            List<EducationalCardBank.Entry> bank = FakeBank();
            for (int seed = 0; seed < 1000; seed++)
            {
                List<EducationalCardBank.Entry> picked = EducationalCardBank.Pick(bank, 4, new System.Random(seed));
                Assert.That(picked.Count, Is.EqualTo(4), "Houses 1-5 keep their 4 pairs.");
                Assert.That(picked.Select(entry => entry.id).Distinct().Count(), Is.EqualTo(4), "No image twice in a challenge.");
                Assert.That(picked.Select(entry => entry.group).Distinct().Count(), Is.EqualTo(4), "No related pair (e.g. Abelha + Mel) in the same challenge.");
            }
        }

        [Test]
        public void EveryChallengeDrawsAnotherSetOfImages()
        {
            List<EducationalCardBank.Entry> bank = FakeBank();
            var sets = new HashSet<string>();
            var used = new HashSet<string>();
            for (int seed = 0; seed < 200; seed++)
            {
                List<EducationalCardBank.Entry> picked = EducationalCardBank.Pick(bank, 4, new System.Random(seed));
                sets.Add(string.Join(",", picked.Select(entry => entry.id).OrderBy(id => id)));
                foreach (EducationalCardBank.Entry entry in picked) used.Add(entry.id);
            }
            Assert.That(sets.Count, Is.GreaterThan(190), "Draws vary from challenge to challenge.");
            Assert.That(used.Count, Is.EqualTo(80), "Every image of the bank shows up over time.");
        }

        /// <summary>Every pair count a difficulty asks for (4 to 11) draws distinct images and distinct theme pairs.</summary>
        [TestCase(4)] [TestCase(6)] [TestCase(8)] [TestCase(9)] [TestCase(11)]
        public void LargerChallengesDrawDistinctPairsToo(int pairs)
        {
            List<EducationalCardBank.Entry> bank = FakeBank();
            var sets = new HashSet<string>();
            for (int seed = 0; seed < 300; seed++)
            {
                List<EducationalCardBank.Entry> picked = EducationalCardBank.Pick(bank, pairs, new System.Random(seed));
                Assert.That(picked.Count, Is.EqualTo(pairs));
                Assert.That(picked.Select(entry => entry.id).Distinct().Count(), Is.EqualTo(pairs), "No pair repeated in a challenge.");
                Assert.That(picked.Select(entry => entry.group).Distinct().Count(), Is.EqualTo(pairs), "No related images in the same challenge.");
                sets.Add(string.Join(",", picked.Select(entry => entry.id).OrderBy(id => id)));
            }
            Assert.That(sets.Count, Is.GreaterThan(250), "An independent draw for every challenge.");
        }

        [Test]
        public void DrawNeverInventsCardsWhenTheBankIsTooSmall()
        {
            Assert.That(EducationalCardBank.Pick(FakeBank(4), 4, new System.Random(1)).Count, Is.EqualTo(2), "Only two theme pairs exist.");
            Assert.That(EducationalCardBank.Pick(FakeBank(), 0, new System.Random(1)), Is.Empty);
        }

        // ---------- Unity Editor (asset database / ScriptableObject) ----------

        [Test]
        public void FirstPhaseBankHasEightyImportedIllustrations()
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            Assert.That(bank, Is.Not.Null, "The bank asset must be imported.");
            Assert.That(bank.Entries.Count, Is.EqualTo(80));
            Assert.That(bank.Entries.All(EducationalCardBank.IsUsable), Is.True, "Every entry has an id, a caption and an imported sprite.");
            Assert.That(bank.Entries.Select(entry => entry.id).Distinct().Count(), Is.EqualTo(80), "Unique identifiers.");
            Assert.That(bank.Entries.Select(entry => entry.image).Distinct().Count(), Is.EqualTo(80), "One illustration per entry.");
            Assert.That(bank.Entries.GroupBy(entry => entry.group).All(group => group.Count() == 2), Is.True);
            Assert.That(bank.Entries.Single(entry => entry.id == "agua").displayName, Is.EqualTo("Água"), "Captions keep their accents.");
            Assert.That(bank.CanBuild(4), Is.True);
            // 40 theme pairs: enough for the largest challenge of every phase in every difficulty (up to 11 pairs).
            for (int phase = 0; phase < ChallengePhases.Count; phase++)
                Assert.That(bank.CanBuild(ChallengePhases.MaxPairCountOfPhase(phase)), Is.True, "Phase " + (phase + 1) + " in its largest difficulty.");
            Assert.That(bank.CanBuild(ChallengePhases.MaxPairCount), Is.True);
        }

        [Test]
        public void ElevenPairDeckHasOnlyCompletePairsOfDifferentImages()
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            for (int seed = 0; seed < 25; seed++)
            {
                List<CardData> deck = bank.BuildDeck(ChallengePhases.MaxPairCount, new System.Random(seed));
                try
                {
                    Assert.That(deck.Count, Is.EqualTo(22), "Difícil, phase 3: 11 pairs.");
                    Assert.That(deck.GroupBy(card => card.AssociationId).All(pair => pair.Count() == 2), Is.True, "Every card has exactly one partner.");
                    Assert.That(deck.Select(card => card.Image).Distinct().Count(), Is.EqualTo(11), "No pair repeated.");
                    Assert.That(deck.All(card => !string.IsNullOrWhiteSpace(card.DisplayName) && card.Image != null), Is.True, "Names and images kept.");
                }
                finally
                {
                    foreach (CardData card in deck) Object.DestroyImmediate(card);
                }
            }
        }

        [Test]
        public void DeckHasTwoIdenticalCopiesOfEachDrawnImage()
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            List<CardData> deck = bank.BuildDeck(4, new System.Random(42));
            try
            {
                Assert.That(deck.Count, Is.EqualTo(8));
                Assert.That(deck.Select(card => card.Id).Distinct().Count(), Is.EqualTo(8), "Each copy has its own id.");
                Assert.That(deck.All(card => card.IllustratedFace), Is.True);
                foreach (var pair in deck.GroupBy(card => card.AssociationId))
                {
                    Assert.That(pair.Count(), Is.EqualTo(2));
                    Assert.That(pair.Select(card => card.Image).Distinct().Count(), Is.EqualTo(1), "Both copies show the same image.");
                }
                var validator = new MatchValidator();
                CardData[] first = deck.Where(card => card.AssociationId == deck[0].AssociationId).ToArray();
                CardData other = deck.First(card => card.AssociationId != deck[0].AssociationId);
                Assert.That(validator.IsMatch(first[0], first[1]), Is.True, "Identical images match.");
                Assert.That(validator.IsMatch(first[0], other), Is.False, "Different images (even related ones) do not.");
                Assert.That(validator.IsMatch(first[0], first[0]), Is.False, "A card never matches itself.");
            }
            finally
            {
                foreach (CardData card in deck) Object.DestroyImmediate(card);
            }
        }
    }
}
