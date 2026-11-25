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

        // ---------- each player's own history: an image never comes back to the same player ----------

        [Test]
        public void AnEmptyHistoryDrawsExactlyAsBeforeAndOtherPhasesDoNotCount()
        {
            List<EducationalCardBank.Entry> bank = FakeBank();
            for (int seed = 0; seed < 50; seed++)
            {
                string[] plain = EducationalCardBank.Pick(bank, 4, new System.Random(seed)).Select(entry => entry.id).ToArray();
                string[] empty = EducationalCardBank.Pick(bank, 4, new System.Random(seed), false, new List<string>(), out int none).Select(entry => entry.id).ToArray();
                // Ids of connections and questions share the player's history; they never hide an image.
                string[] others = EducationalCardBank.Pick(bank, 4, new System.Random(seed), false, new List<string> { "card0", "girafa-pescoco", "quiz-1" }, out int ignored)
                    .Select(entry => entry.id).ToArray();
                Assert.That(empty, Is.EqualTo(plain), "Another player (empty history) may get the very same images.");
                Assert.That(others, Is.EqualTo(plain));
                Assert.That(none + ignored, Is.Zero);
            }
        }

        [Test]
        public void AnExhaustedBankRepeatsOnlyTheOldestImagesAndSaysSo()
        {
            // Only card0 and card2 are unseen; the history lists every other image, oldest first.
            List<EducationalCardBank.Entry> bank = FakeBank();
            var history = bank.Select(entry => entry.id).Where(id => id != "card0" && id != "card2").Select(EducationalCardBank.HistoryIdOf).ToList();
            List<EducationalCardBank.Entry> picked = EducationalCardBank.Pick(bank, 4, new System.Random(3), false, history, out int repeated);
            Assert.That(picked.Count, Is.EqualTo(4), "The challenge keeps its size.");
            Assert.That(repeated, Is.EqualTo(2), "Reported, never silent.");
            Assert.That(picked.Select(entry => entry.id).Take(2), Is.EquivalentTo(new[] { "card0", "card2" }), "Every unseen image first.");
            // Oldest first, still never two images of one theme pair: card1 and card3 share theirs with card0 and card2.
            Assert.That(picked.Select(entry => entry.id).Skip(2), Is.EqualTo(new[] { "card4", "card6" }));
        }

        [TestCase(GameDifficulty.Easy)]
        [TestCase(GameDifficulty.Medium)]
        [TestCase(GameDifficulty.Hard)]
        public void APlayerNeverGetsAnImageTwiceInTheFiveHouses(GameDifficulty difficulty)
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            int expected = Enumerable.Range(1, 5).Sum(house => BoardJourney.PairCountFor(house, difficulty));
            for (int seed = 0; seed < 60; seed++)
            {
                var history = new List<string>();
                var random = new System.Random(seed);
                for (int house = 1; house <= 5; house++)
                {
                    List<CardData> deck = bank.BuildDeck(BoardJourney.PairCountFor(house, difficulty), random, true, history, out int repeated);
                    try
                    {
                        string[] images = deck.Select(card => EducationalCardBank.HistoryIdOf(card.AssociationId)).Distinct().ToArray();
                        Assert.That(repeated, Is.Zero, $"house {house}, seed {seed}");
                        Assert.That(images.Intersect(history), Is.Empty, "Never an image already dealt to this player.");
                        history.AddRange(images);
                    }
                    finally { foreach (CardData card in deck) Object.DestroyImmediate(card); }
                }
                Assert.That(history.Distinct().Count(), Is.EqualTo(expected), "Every image of the phase is a new one.");
            }
        }

        // ---------- Unity Editor (asset database / ScriptableObject) ----------

        [Test]
        public void FirstPhaseBankHasItsImportedCards()
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            Assert.That(bank, Is.Not.Null, "The bank asset must be imported.");
            // 80 original illustrations + 30 complete cards (objetos e transportes, alimentos).
            Assert.That(bank.Entries.Count, Is.EqualTo(110));
            Assert.That(bank.Entries.Count(entry => !entry.fullCardArt), Is.EqualTo(80), "Every original card kept.");
            Assert.That(bank.Entries.Count(entry => entry.fullCardArt), Is.EqualTo(30));
            Assert.That(bank.Entries.All(EducationalCardBank.IsUsable), Is.True, "Every entry has an id, a caption and an imported sprite.");
            Assert.That(bank.Entries.Select(entry => entry.id).Distinct().Count(), Is.EqualTo(110), "Unique identifiers.");
            Assert.That(bank.Entries.Select(entry => entry.image).Distinct().Count(), Is.EqualTo(110), "One picture per entry.");
            Assert.That(bank.Entries.Select(entry => entry.displayName.ToLowerInvariant()).Distinct().Count(), Is.EqualTo(110), "One entry per concept.");
            Assert.That(bank.Entries.Where(entry => !entry.fullCardArt).GroupBy(entry => entry.group).All(group => group.Count() == 2), Is.True, "Original theme pairs.");
            Assert.That(bank.Entries.Where(entry => entry.fullCardArt).All(entry => entry.group == entry.id), Is.True, "New cards: no theme pair.");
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
                Assert.That(deck.All(card => card.IllustratedFace != card.FullCardArt), Is.True, "An illustration in the card's frame, or a complete card.");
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

        // ---------- empty card art ("Carta Vazia") ----------

        [Test]
        public void EmptyCardArtIsImportedAndUsedByTheTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<GameplayTheme>("Assets/ScriptableObjects/Gameplay/GameplayTheme.asset");
            Assert.That(theme, Is.Not.Null);
            Assert.That(theme.emptyCardArt, Is.Not.Null, "The theme gives every empty card the new art.");
            string path = AssetDatabase.GetAssetPath(theme.emptyCardArt);
            Assert.That(path, Is.EqualTo("Assets/Art/Gameplay/Cards/carta_vazia.png"));
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(importer.alphaIsTransparency, Is.True);
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(theme.emptyCardArt.border, Is.EqualTo(Vector4.zero), "Never 9-sliced: shown whole, aspect kept.");
            Rect rect = theme.emptyCardArt.rect;
            Assert.That(rect.height, Is.InRange(300f, 340f), "Same resolution as the other cards.");
            Assert.That(rect.width / rect.height, Is.EqualTo(1125f / 1336f).Within(.01f), "Original proportions.");
        }

        // ---------- new complete cards (objetos e transportes, alimentos) ----------

        private static readonly string[] NewCards =
        {
            "helicoptero", "caminhao", "motocicleta", "trator", "patins", "skate", "patinete", "navio", "submarino", "telefone",
            "camera", "lanterna", "guarda_chuva", "chave", "xicara",
            "abacaxi", "pera", "manga", "kiwi", "coco", "limao", "tomate", "brocolis", "pizza", "hamburguer", "sorvete", "bolo",
            "sanduiche", "queijo", "suco"
        };

        [Test]
        public void NewCardsAreImportedOnceEachWithoutDuplicatingExistingThemes()
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            foreach (string id in NewCards)
            {
                EducationalCardBank.Entry entry = bank.Entries.SingleOrDefault(item => item.id == id);
                Assert.That(entry, Is.Not.Null, id);
                Assert.That(entry.fullCardArt, Is.True, id);
                string path = AssetDatabase.GetAssetPath(entry.image);
                Assert.That(path, Is.EqualTo("Assets/Art/Gameplay/Cards/Educativas/Cartas/" + id + ".png"), "Stored with the first phase's cards.");
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
                Assert.That(importer.alphaIsTransparency, Is.True);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
                Assert.That(entry.image.rect.width, Is.InRange(270f, 290f), "One card of the sheet: " + id);
                Assert.That(entry.image.rect.width / entry.image.rect.height, Is.InRange(.85f, .95f), "Proportions kept: " + id);
            }
            // Concepts already in the bank keep their approved card: "Relógio" and "Ovo" are not registered twice.
            Assert.That(bank.Entries.Count(entry => entry.id == "relogio"), Is.EqualTo(1));
            Assert.That(bank.Entries.Single(entry => entry.id == "relogio").fullCardArt, Is.False, "The approved card is kept.");
            Assert.That(bank.Entries.Any(entry => entry.id == "ovo_frito"), Is.False, "Same concept as \"Ovo\".");
            Assert.That(bank.Entries.Single(entry => entry.id == "hamburguer").displayName, Is.EqualTo("Hambúrguer"));
            Assert.That(bank.Entries.Single(entry => entry.id == "guarda_chuva").displayName, Is.EqualTo("Guarda-chuva"));
        }

        [Test]
        public void NewCardsFormIdenticalPairsAndOnlyInTheFirstPhase()
        {
            var bank = AssetDatabase.LoadAssetAtPath<EducationalCardBank>(BankPath);
            bool sawNew = false;
            foreach (int pairs in new[] { 4, 8 })
                for (int seed = 0; seed < 200; seed++)
                {
                    List<CardData> deck = bank.BuildDeck(pairs, new System.Random(seed));
                    try
                    {
                        Assert.That(deck.Count, Is.EqualTo(pairs * 2));
                        var groups = deck.GroupBy(card => card.AssociationId).ToArray();
                        Assert.That(groups.Length, Is.EqualTo(pairs), "Never the same theme twice (never four identical cards).");
                        Assert.That(groups.All(group => group.Count() == 2 && group.Select(card => card.Image).Distinct().Count() == 1
                            && group.Select(card => card.FullCardArt).Distinct().Count() == 1), Is.True, "Two identical copies per theme.");
                        sawNew |= deck.Any(card => card.FullCardArt);
                    }
                    finally { foreach (CardData card in deck) Object.DestroyImmediate(card); }
                }
            Assert.That(sawNew, Is.True, "The new cards take part in the draw.");
            // Other phases falling back on this bank (Difícil, phase 3: 11 pairs) keep the original illustrations only.
            Assert.That(bank.CanBuild(ChallengePhases.MaxPairCount, false), Is.True);
            for (int seed = 0; seed < 100; seed++)
            {
                List<CardData> deck = bank.BuildDeck(ChallengePhases.MaxPairCount, new System.Random(seed), false);
                try { Assert.That(deck.All(card => card.IllustratedFace && !card.FullCardArt), Is.True); }
                finally { foreach (CardData card in deck) Object.DestroyImmediate(card); }
            }
            // Saves: a card comes back from its stable id, identical to its twin; matching is by the same theme only.
            Assert.That(bank.TryCreateCard("pizza#1", out CardData first), Is.True);
            Assert.That(bank.TryCreateCard("pizza#2", out CardData second), Is.True);
            Assert.That(bank.TryCreateCard("abacaxi#1", out CardData other), Is.True);
            try
            {
                Assert.That((first.Image, first.FullCardArt, first.IllustratedFace, first.DisplayName), Is.EqualTo((second.Image, true, false, "Pizza")));
                var validator = new MatchValidator();
                Assert.That(validator.IsMatch(first, second), Is.True, "Pizza + Pizza.");
                Assert.That(validator.IsMatch(first, other), Is.False, "Pizza + Abacaxi is not a pair.");
            }
            finally { Object.DestroyImmediate(first); Object.DestroyImmediate(second); Object.DestroyImmediate(other); }
        }
    }
}
