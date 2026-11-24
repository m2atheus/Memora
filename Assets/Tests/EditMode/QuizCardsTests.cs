using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Memora.Gameplay;
using Memora.Levels.Memory;
using Memora.Models;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    /// <summary>
    /// "Perguntas e Respostas" (third phase, houses 11-15): the associations of the five sheets, the question + answer
    /// rule, each player's history without repetition, the difficulty sizes and the wiring of the scene.
    /// </summary>
    public sealed class QuizCardsTests
    {
        private const string BankPath = "Assets/ScriptableObjects/Gameplay/CartasPerguntasFase3.asset";
        private const string PicturesFolder = "Assets/Art/Gameplay/Cards/Perguntas/Ilustracoes";
        private readonly List<CardData> created = new List<CardData>();

        [TearDown]
        public void Release()
        {
            foreach (CardData card in created) if (card != null) Object.DestroyImmediate(card);
            created.Clear();
        }

        private static QuizCardBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<QuizCardBank>(BankPath);
            Assert.That(bank, Is.Not.Null, "The questions bank asset exists.");
            return bank;
        }

        private CardData Card(QuizCardBank bank, string cardId)
        {
            Assert.That(bank.TryCreateCard(cardId, out CardData card), Is.True, cardId);
            created.Add(card);
            return card;
        }

        private static string Normalize(string text) => Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}\p{N}]+", " ").Trim();

        [Test]
        public void BankHoldsEveryAssociationOfTheFiveSheets()
        {
            QuizCardBank bank = Bank();
            IReadOnlyList<QuizCardBank.Pair> pairs = bank.Pairs;
            Assert.That(pairs.Count, Is.EqualTo(80), "5 sheets x 16 associations.");
            Assert.That(pairs.All(pair => QuizCardBank.IsUsable(pair)), Is.True, "Id, question, answer and both illustrations.");
            Assert.That(pairs.Select(pair => pair.id).Distinct().Count(), Is.EqualTo(80));
            Assert.That(pairs.All(pair => pair.id == $"L3_C{pair.set:00}_P{pair.number:00}"), Is.True, "Stable ids: L3_Cxx_Pyy.");
            Assert.That(pairs.SelectMany(pair => new[] { pair.questionImage, pair.answerImage }).Distinct().Count(), Is.EqualTo(160), "One illustration per card.");
            foreach (QuizCardBank.Pair pair in pairs)
                foreach (Sprite image in new[] { pair.questionImage, pair.answerImage })
                {
                    string path = AssetDatabase.GetAssetPath(image);
                    Assert.That(path, Does.StartWith(PicturesFolder + "/l3_c"), pair.id);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
                    Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
                    Assert.That(image.rect.width, Is.InRange(140f, 180f), "An illustration of one card, never a sheet: " + path);
                }
            // Questions repeated on several sheets are the same question for a player: only the first one is dealt.
            List<QuizCardBank.Pair> playable = bank.PlayablePairs;
            Assert.That(playable.Count, Is.EqualTo(56));
            Assert.That(playable.Select(pair => Normalize(pair.question)).Distinct().Count(), Is.EqualTo(56), "No question twice among the dealt ones.");
            foreach (QuizCardBank.Pair duplicate in pairs.Where(pair => !pair.available))
                Assert.That(playable.Any(pair => pair.id == duplicate.duplicateOf), Is.True, duplicate.id + " repeats a dealt association.");
            Assert.That(pairs.Where(pair => pair.available).All(pair => string.IsNullOrEmpty(pair.duplicateOf)), Is.True);
            Assert.That(pairs.All(pair => pair.avoidWith.All(other => other != pair.id && pairs.Any(candidate => candidate.id == other))), Is.True);
            QuizCardBank.Pair jupiter = playable.Single(pair => pair.question == "Qual é o maior planeta do Sistema Solar?");
            Assert.That(jupiter.answer, Is.EqualTo("Júpiter."));
        }

        [Test]
        public void OnlyAQuestionAndItsOwnAnswerMatch()
        {
            QuizCardBank bank = Bank();
            QuestionAnswerMatchValidator validator = bank.CreateValidator();
            QuizCardBank.Pair jupiter = bank.PlayablePairs.Single(pair => pair.answer == "Júpiter.");
            QuizCardBank.Pair bio = bank.PlayablePairs.Single(pair => pair.question == "O que é biodiversidade?");
            CardData q = Card(bank, jupiter.QuestionCardId), a = Card(bank, jupiter.AnswerCardId);
            CardData otherQ = Card(bank, bio.QuestionCardId), otherA = Card(bank, bio.AnswerCardId);
            Assert.That((q.Role, a.Role), Is.EqualTo((CardRole.Question, CardRole.Answer)));
            Assert.That(validator.IsMatch(q, a) && validator.IsMatch(a, q), Is.True, "Question + its answer, in both orders.");
            Assert.That(validator.IsMatch(q, otherA), Is.False, "An answer of another question.");
            Assert.That(validator.IsMatch(q, otherQ), Is.False, "Two questions.");
            Assert.That(validator.IsMatch(a, otherA), Is.False, "Two answers.");
            Assert.That(validator.IsMatch(q, q), Is.False, "A card never matches itself.");
            // Same association but not a question/answer card: never a pair (roles and ids decide, not texts).
            CardData impostor = CardData.CreateRuntime("quiz:" + jupiter.id + ":X", "Júpiter.", null, jupiter.AssociationId, false, false, CardRole.None);
            created.Add(impostor);
            Assert.That(validator.IsMatch(q, impostor), Is.False);
            // Every pair of the 56 playable associations, against every card: a match exactly for its own pair.
            var all = bank.PlayablePairs.SelectMany(pair => new[] { Card(bank, pair.QuestionCardId), Card(bank, pair.AnswerCardId) }).ToArray();
            foreach (CardData x in all)
                foreach (CardData y in all)
                    if (x != y) Assert.That(validator.IsMatch(x, y), Is.EqualTo(x.AssociationId == y.AssociationId && x.Role != y.Role), x.Id + " / " + y.Id);
        }

        [TestCase(GameDifficulty.Easy, 4, 10)]
        [TestCase(GameDifficulty.Medium, 8, 18)]
        [TestCase(GameDifficulty.Hard, 11, 24)]
        public void EveryDifficultyKeepsItsSizesAndNoPlayerSeesAQuestionTwice(GameDifficulty difficulty, int pairs, int total)
        {
            // The sizes of the existing difficulty table (unchanged): 4/8/11 associations + 2 extra slots.
            for (int house = 11; house <= 15; house++)
            {
                Assert.That(ChallengeMechanics.IsQuiz(house), Is.True);
                Assert.That(BoardJourney.PairCountFor(house, difficulty), Is.EqualTo(pairs));
                Assert.That(ChallengeComposition.ForHouse(house, pairs, SpecialCardType.None, difficulty).TotalCards, Is.EqualTo(total));
                ChallengeComposition special = ChallengeComposition.ForHouse(house, pairs, SpecialCardType.Shuffle, difficulty);
                Assert.That((special.EmptyCount, special.SpecialCount, special.TotalCards), Is.EqualTo((1, 1, total)));
            }
            Assert.That(ChallengeMechanics.IsQuiz(10) || ChallengeMechanics.IsQuiz(16), Is.False, "Only houses 11-15.");
            QuizCardBank bank = Bank();
            Assert.That(bank.CoversPhase(difficulty), Is.True, "Enough associations for houses 11-15 without repeating.");
            for (int seed = 0; seed < 40; seed++)
            {
                var history = new List<string>();
                var random = new System.Random(seed);
                for (int house = 11; house <= 15; house++)
                {
                    List<CardData> deck = bank.BuildDeck(pairs, random, history, out int repeated);
                    created.AddRange(deck);
                    var ids = deck.Select(card => QuizCardBank.PairIdOf(card.AssociationId)).Distinct().ToArray();
                    Assert.That(deck.Count, Is.EqualTo(pairs * 2));
                    Assert.That(ids.Length, Is.EqualTo(pairs), "No association twice in a challenge.");
                    Assert.That(deck.Count(card => card.Role == CardRole.Question), Is.EqualTo(pairs), "Every question has its answer.");
                    Assert.That(repeated, Is.Zero, $"house {house}, seed {seed}");
                    Assert.That(ids.Intersect(history), Is.Empty, "Never a question already dealt to this player.");
                    history.AddRange(ids);
                }
                Assert.That(history.Select(id => Normalize(bank.Pairs.Single(pair => pair.id == id).question)).Distinct().Count(), Is.EqualTo(history.Count),
                    "Not even the same question from another sheet.");
            }
        }

        [Test]
        public void AnExhaustedBankRepeatsOnlyTheOldestAndSaysSo()
        {
            // Difícil: 55 associations for houses 11-15 out of 56. A step back that deals an extra challenge of 11 has
            // only 1 unseen association left: it is used, 10 come back from the oldest, and the deal reports it.
            QuizCardBank bank = Bank();
            var history = new List<string>();
            var random = new System.Random(3);
            for (int i = 0; i < 5; i++)
            {
                List<CardData> deck = bank.BuildDeck(11, random, history, out _);
                created.AddRange(deck);
                history.AddRange(deck.Select(card => QuizCardBank.PairIdOf(card.AssociationId)).Distinct());
            }
            string[] unseen = bank.PlayablePairs.Select(pair => pair.id).Except(history).ToArray();
            Assert.That(unseen.Length, Is.EqualTo(1));
            List<CardData> extra = bank.BuildDeck(11, random, history, out int repeated);
            created.AddRange(extra);
            string[] dealt = extra.Select(card => QuizCardBank.PairIdOf(card.AssociationId)).Distinct().ToArray();
            Assert.That(repeated, Is.EqualTo(10), "Reported, never silent.");
            Assert.That(dealt.Length, Is.EqualTo(11), "The difficulty is never reduced.");
            Assert.That(dealt, Does.Contain(unseen[0]), "The unseen association first.");
            Assert.That(dealt.Except(unseen), Is.EquivalentTo(history.Take(10)), "Then the ones seen the longest time ago.");
        }

        [Test]
        public void PlayersHaveIndependentHistories()
        {
            QuizCardBank bank = Bank();
            List<CardData> first = bank.BuildDeck(8, new System.Random(9), new List<string>(), out _);
            created.AddRange(first);
            var seen = first.Select(card => QuizCardBank.PairIdOf(card.AssociationId)).Distinct().ToList();
            List<CardData> other = bank.BuildDeck(8, new System.Random(9), new List<string>(), out int repeated);
            created.AddRange(other);
            Assert.That(repeated, Is.Zero);
            Assert.That(other.Select(card => QuizCardBank.PairIdOf(card.AssociationId)).Distinct(), Is.EquivalentTo(seen), "Another player may get the same questions.");
            List<CardData> again = bank.BuildDeck(8, new System.Random(9), seen, out _);
            created.AddRange(again);
            Assert.That(again.Select(card => QuizCardBank.PairIdOf(card.AssociationId)).Intersect(seen), Is.Empty, "The same player never does.");
        }

        [Test]
        public void SavedCardsAreRebuiltAndTextIsShownWithTheGameFonts()
        {
            QuizCardBank bank = Bank();
            QuizCardBank.Pair pair = bank.PlayablePairs.First();
            CardData question = Card(bank, pair.QuestionCardId);
            Assert.That((question.DisplayName, question.Image, question.Role, question.AssociationId), Is.EqualTo((pair.question, pair.questionImage, CardRole.Question, pair.AssociationId)));
            Assert.That(bank.TryCreateCard("quiz:L3_C01_P09:P", out _), Is.True, "An original association.");
            Assert.That(bank.TryCreateCard("quiz:L3_C05_P06:P", out _), Is.False, "A repeated question (unavailable) is never brought back.");
            Assert.That(bank.TryCreateCard("conexao:chave", out _), Is.False);
            Assert.That(QuizCardBank.ForDisplay("gás carbônico (CO₂)."), Is.EqualTo("gás carbônico (CO<sub>2</sub>)."));
            Assert.That(QuizCardBank.ForDisplay("o copo “sua”"), Is.EqualTo("o copo \"sua\""));
        }

        [Test]
        public void EveryAssociationHasAShortSubjectForTheSuccessStrip()
        {
            foreach (QuizCardBank.Pair pair in Bank().Pairs)
            {
                Assert.That(pair.topic, Is.Not.Null.And.Not.Empty, pair.id);
                Assert.That(pair.topic.Length, Is.LessThanOrEqualTo(28), "A few words: " + pair.id);
                Assert.That(pair.topic, Does.Not.Contain("·"), "Only characters the title font has.");
            }
        }

        [TestCase(10, 5, 2)] [TestCase(18, 6, 3)] [TestCase(24, 8, 3)]
        public void QuizCardsUseTheRoomOfTheirGridWithoutTouchingTheScreenEdges(int count, int columns, int rows)
        {
            var cell = new Vector2(192f, 214f);
            MemoryGridLayout regular = MemoryGridLayout.Compute(count, cell, 20f, ChallengePanelLayout.MaxGridArea, ChallengePanelLayout.MaxCardScale);
            MemoryGridLayout quiz = MemoryGridLayout.Compute(count, cell, 20f, ChallengePanelLayout.MaxGridArea, ChallengePanelLayout.QuizMaxCardScale);
            Assert.That((quiz.Columns, quiz.Rows), Is.EqualTo((columns, rows)), "Same arrangement as before.");
            Assert.That(quiz.Scale, Is.GreaterThanOrEqualTo(regular.Scale), "Never smaller than before.");
            if (count == 10) Assert.That(quiz.Scale, Is.EqualTo(ChallengePanelLayout.QuizMaxCardScale).Within(.001f), "Fácil: 140% (was 120%).");
            Assert.That(quiz.Size.x, Is.LessThanOrEqualTo(ChallengePanelLayout.MaxGridArea.x + .01f));
            Assert.That(quiz.Size.y, Is.LessThanOrEqualTo(ChallengePanelLayout.MaxGridArea.y + .01f));
            Assert.That(quiz.ScaledCell.x / quiz.ScaledCell.y, Is.EqualTo(cell.x / cell.y).Within(.001f), "Cards keep their proportions.");
            ChallengePanelLayout panel = ChallengePanelLayout.ForConnections(quiz.Size);
            Rect rect = panel.ContentRect;
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(ChallengePanelLayout.HudBottom - ChallengePanelLayout.HudGap + .01f), "Never under the HUD.");
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(ChallengePanelLayout.ConnectionsBottomLimit - .01f), "Never at the bottom edge.");
            Assert.That(Mathf.Abs(rect.xMin), Is.LessThanOrEqualTo(ChallengePanelLayout.ContentWidth * .5f));
            float gridTop = panel.GridCenter.y + quiz.Size.y * .5f, gridBottom = panel.GridCenter.y - quiz.Size.y * .5f;
            Assert.That(gridTop, Is.LessThanOrEqualTo(panel.Top - ChallengePanelLayout.HeaderHeight + .01f), "Header untouched.");
            Assert.That(gridBottom, Is.GreaterThanOrEqualTo(-panel.Top + panel.Footer - .01f), "The strip row stays free.");
        }

        [Test]
        public void SceneDealsQuestionsInTheThirdPhase()
        {
            string guid = AssetDatabase.AssetPathToGUID(BankPath);
            Assert.That(guid, Is.Not.Empty);
            Assert.That(File.ReadAllText("Assets/Scenes/BoardGameplay.unity"), Does.Contain("quizBank: {fileID: 11400000, guid: " + guid + ", type: 2}"));
        }
    }
}
