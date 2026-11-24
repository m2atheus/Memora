using System.Collections.Generic;
using System.IO;
using System.Linq;
using Memora.Core;
using Memora.Gameplay;
using Memora.Levels.Memory;
using Memora.Models;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    /// <summary>
    /// "Memória das Conexões" (second phase, houses 6-10): the 40 explicit pairs of different cards, their
    /// explanations, the association rule, the dealing in every difficulty and the wiring of the scene.
    /// </summary>
    public sealed class ConnectionCardsTests : TestAssets
    {
        private const string BankPath = "Assets/ScriptableObjects/Gameplay/CartasConexoesFase2.asset";
        private const string CardsFolder = "Assets/Art/Gameplay/Cards/Conexoes/Cartas";
        private readonly List<CardData> created = new List<CardData>();

        [TearDown]
        public void Release()
        {
            foreach (CardData card in created) if (card != null) Object.DestroyImmediate(card);
            created.Clear();
        }

        private static ConnectionCardBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<ConnectionCardBank>(BankPath);
            Assert.That(bank, Is.Not.Null, "The connection bank asset exists.");
            return bank;
        }

        private CardData Card(ConnectionCardBank bank, string cardId)
        {
            Assert.That(bank.TryCreateCard(ConnectionCardBank.Prefix + cardId, out CardData card), Is.True, "Card " + cardId);
            created.Add(card);
            return card;
        }

        /// <summary>The 13 pairs of the second delivery (natureza, objetos), with the approved explanations.</summary>
        private static readonly string[][] NewPairs =
        {
            new[] { "cacto-deserto", "cacto", "deserto", "Os cactos possuem adaptações que ajudam a viver em ambientes com pouca água." },
            new[] { "tartaruga-casco", "tartaruga", "casco", "O casco protege o corpo da tartaruga." },
            new[] { "vento-catavento", "vento", "catavento", "O vento faz as pás do catavento girarem." },
            new[] { "girafa-pescoco", "girafa", "pescoco", "O pescoço comprido ajuda a girafa a alcançar folhas nas árvores." },
            new[] { "camaleao-camuflagem", "camaleao", "camuflagem", "Algumas mudanças de cor dos camaleões podem ajudá-los a se camuflar." },
            new[] { "morcego-caverna", "morcego", "caverna", "Muitas espécies de morcegos utilizam cavernas como abrigo." },
            new[] { "arco-flecha", "arco", "flecha", "O arco pode lançar uma flecha quando sua corda é puxada e solta." },
            new[] { "mochila-caderno", "mochila", "caderno", "A mochila é utilizada para transportar cadernos e materiais escolares." },
            new[] { "controle-remoto-televisao", "controle_remoto", "televisao", "O controle remoto permite controlar funções da televisão à distância." },
            new[] { "tomada-plugue", "tomada", "plugue", "O plugue se conecta à tomada para permitir a alimentação elétrica de aparelhos." },
            new[] { "farol-navio", "farol", "navio", "Os faróis ajudam a orientar embarcações durante a navegação." },
            new[] { "guarda-sol-praia", "guarda_sol", "praia", "O guarda-sol oferece sombra e proteção contra a luz solar direta." },
            new[] { "forno-bolo", "forno", "bolo", "O forno fornece calor para assar o bolo." }
        };
        private static readonly string[] ForbiddenPairs = { "castor-represa", "caracol-concha", "peneira-farinha" };
        private static readonly string[] ForbiddenCards = { "castor", "represa", "caracol", "concha", "peneira", "farinha" };

        [Test]
        public void BankHoldsFiftyThreePairsOfDifferentCards()
        {
            ConnectionCardBank bank = Bank();
            IReadOnlyList<ConnectionCardBank.Pair> pairs = bank.Pairs;
            Assert.That(pairs.Count, Is.EqualTo(53), "The 40 pairs of the first delivery and the 13 new ones.");
            Assert.That(bank.PlayableCount, Is.EqualTo(53), "Every registered pair can be dealt.");
            Assert.That(pairs.All(pair => ConnectionCardBank.IsUsable(pair) && pair.available && pair.phase == ConnectionCardBank.PhaseNumber), Is.True,
                "Ids, names, explanation, both pictures, available, second phase.");
            Assert.That(pairs.Select(pair => pair.id).Distinct().Count(), Is.EqualTo(53), "Unique pair ids.");
            string[] cards = pairs.SelectMany(pair => new[] { pair.first.id, pair.second.id }).ToArray();
            Assert.That(cards.Distinct().Count(), Is.EqualTo(106), "Unique card ids: a card belongs to one pair only.");
            Assert.That(pairs.SelectMany(pair => new[] { pair.first.image, pair.second.image }).Distinct().Count(), Is.EqualTo(106), "One picture per card, never a duplicated picture.");
            var groups = pairs.GroupBy(pair => pair.group).ToDictionary(group => group.Key, group => group.Count());
            Assert.That(groups, Is.EquivalentTo(new Dictionary<string, int>
            {
                { "cotidiano", 8 }, { "transportes", 8 }, { "animais", 8 }, { "conhecimento", 8 }, { "profissoes", 8 }, { "natureza", 6 }, { "objetos", 7 }
            }));
            foreach (ConnectionCardBank.Pair pair in pairs)
            {
                Assert.That(pair.relation, Is.Not.Empty, pair.id);
                Assert.That(pair.explanation.Length, Is.InRange(20, 100), "Short explanation: " + pair.id);
                Assert.That(pair.explanation.Trim(), Does.EndWith("."), pair.id);
                Assert.That(pair.explanation.All(ch => ch < 0x2000), Is.True, "Plain text, no emoji: " + pair.id);
                Assert.That(ConnectionInsight.ReadSeconds(pair.explanation), Is.InRange(4f, 7f), "Time to read it while playing.");
                Assert.That(ConnectionInsight.FinalReadSeconds(pair.explanation), Is.InRange(3f, 4.5f), "Last pair: read before the panel closes.");
                Assert.That(pair.avoidWith.All(other => other != pair.id && pairs.Any(candidate => candidate.id == other)), Is.True, "Known pairs only: " + pair.id);
            }
        }

        [Test]
        public void EveryCardIsOneWholeCardImportedWithTransparency()
        {
            foreach (ConnectionCardBank.Pair pair in Bank().Pairs)
                foreach (ConnectionCardBank.Card card in new[] { pair.first, pair.second })
                {
                    string path = AssetDatabase.GetAssetPath(card.image);
                    Assert.That(path, Is.EqualTo(CardsFolder + "/" + card.id + ".png"), "The card's own file.");
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
                    Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
                    Assert.That(importer.alphaIsTransparency, Is.True);
                    Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), "Original quality.");
                    // One card of the 4 x 4 sheet (about 280-310 x 300-320), never the whole sheet (1254 x 1254).
                    Rect rect = card.image.rect;
                    Assert.That(rect.width, Is.InRange(270f, 312f), card.id);
                    Assert.That(rect.height, Is.InRange(290f, 320f), card.id);
                    Assert.That(rect.width / rect.height, Is.InRange(.85f, 1.03f), "Proportions kept: " + card.id);
                }
        }

        [TestCase("chave", "fechadura", "Chave + Fechadura")]
        [TestCase("aviao", "aeroporto", "Avião + Aeroporto")]
        [TestCase("trem", "trilho", "Trem + Trilho")]
        public void DefinedConnectionsAreRecognisedWithTheirExplanation(string first, string second, string title)
        {
            ConnectionCardBank bank = Bank();
            ConnectionMatchValidator validator = bank.CreateValidator();
            CardData a = Card(bank, first), b = Card(bank, second);
            Assert.That(a.Id, Is.Not.EqualTo(b.Id), "Two different cards.");
            Assert.That(a.Image, Is.Not.SameAs(b.Image), "Two different pictures.");
            Assert.That(validator.IsMatch(a, b) && validator.IsMatch(b, a), Is.True, "A pair in both orders.");
            Assert.That(a.FullCardArt && b.FullCardArt && !a.IllustratedFace, Is.True, "The picture is the whole face.");
            Assert.That(bank.TryGetPair(b.AssociationId, out ConnectionCardBank.Pair pair), Is.True);
            Assert.That(pair.Title, Is.EqualTo(title));
            Assert.That(pair.explanation, Is.Not.Empty);
        }

        [Test]
        public void CardsWithoutADefinedConnectionNeverMatch()
        {
            ConnectionCardBank bank = Bank();
            ConnectionMatchValidator validator = bank.CreateValidator();
            Assert.That(validator.IsMatch(Card(bank, "chave"), Card(bank, "aviao")), Is.False, "Chave + Avião is not a pair.");
            Assert.That(validator.IsMatch(Card(bank, "chave"), Card(bank, "chave")), Is.False, "A card never matches itself.");
            // Every combination of the 80 cards: a match exactly when both cards belong to the same defined pair.
            var cards = bank.Pairs.SelectMany(pair => new[] { (pair, card: Card(bank, pair.first.id)), (pair, card: Card(bank, pair.second.id)) }).ToArray();
            foreach (var x in cards)
                foreach (var y in cards)
                    if (x.card != y.card)
                        Assert.That(validator.IsMatch(x.card, y.card), Is.EqualTo(x.pair == y.pair), x.card.Id + " / " + y.card.Id);
            // Same theme is never enough (two transport cards of different pairs).
            Assert.That(validator.IsMatch(Card(bank, "onibus"), Card(bank, "trilho")), Is.False);
            // The rule is the explicit table, not the association text: a card outside the table never matches.
            CardData stranger = CardData.CreateRuntime("conexao:intruso", "Intruso", null, Card(bank, "chave").AssociationId, false, true);
            created.Add(stranger);
            Assert.That(validator.IsMatch(Card(bank, "chave"), stranger), Is.False);
        }

        [TestCase(GameDifficulty.Easy, 4, 10)]
        [TestCase(GameDifficulty.Medium, 6, 14)]
        [TestCase(GameDifficulty.Hard, 9, 20)]
        public void EveryDifficultyDealsItsOwnConnectionChallenge(GameDifficulty difficulty, int pairs, int total)
        {
            for (int house = 6; house <= 10; house++)
            {
                Assert.That(BoardJourney.PairCountFor(house, difficulty), Is.EqualTo(pairs), "House " + house);
                ChallengeComposition plain = ChallengeComposition.ForHouse(house, pairs, SpecialCardType.None, difficulty);
                Assert.That((plain.NormalCount, plain.EmptyCount, plain.TotalCards), Is.EqualTo((pairs * 2, 2, total)), "Two empty cards.");
                ChallengeComposition special = ChallengeComposition.ForHouse(house, pairs, SpecialCardType.Shuffle, difficulty);
                Assert.That((special.EmptyCount, special.SpecialCount, special.TotalCards), Is.EqualTo((1, 1, total)), "The special card replaces an empty card.");
            }
            ConnectionCardBank bank = Bank();
            var conflicts = ConnectionPairPicker.Conflicts(bank.Pairs, pair => pair.id, pair => pair.avoidWith);
            Assert.That(bank.CanBuild(pairs), Is.True);
            for (int seed = 0; seed < 150; seed++)
            {
                List<CardData> deck = bank.BuildDeck(pairs, new System.Random(seed));
                created.AddRange(deck);
                Assert.That(deck.Count, Is.EqualTo(pairs * 2), "Only the pairs: extra cards are added by the composition.");
                Assert.That(deck.Select(card => card.Id).Distinct().Count(), Is.EqualTo(deck.Count), "Unique cards.");
                var groups = deck.GroupBy(card => card.AssociationId).ToArray();
                Assert.That(groups.All(group => group.Count() == 2 && group.Select(card => card.Image).Distinct().Count() == 2), Is.True, "Two different cards per connection.");
                Assert.That(deck.All(card => ConnectionCardBank.IsConnectionCard(card) && card.FullCardArt), Is.True);
                var picked = groups.Select(group => { bank.TryGetPair(group.Key, out ConnectionCardBank.Pair pair); return pair; }).ToList();
                Assert.That(ConnectionPairPicker.AreCompatible(picked, pair => pair.id, conflicts), Is.True, "No ambiguous combination in one challenge (seed " + seed + ").");
            }
        }

        [Test]
        public void PickerIsDeterministicAvoidsConflictsAndNeverDealsLess()
        {
            ConnectionCardBank bank = Bank();
            var first = ConnectionCardBank.Pick(bank.Pairs, 9, new System.Random(7)).Select(pair => pair.id).ToArray();
            var again = ConnectionCardBank.Pick(bank.Pairs, 9, new System.Random(7)).Select(pair => pair.id).ToArray();
            Assert.That(again, Is.EqualTo(first), "Same seed, same challenge.");

            var fake = new List<ConnectionCardBank.Pair>();
            for (int i = 0; i < 6; i++)
                fake.Add(new ConnectionCardBank.Pair("p" + i, "g", "r", "Explicação " + i + ".", new ConnectionCardBank.Card("a" + i, "A" + i, null),
                    new ConnectionCardBank.Card("b" + i, "B" + i, null), i == 0 ? new[] { "p1" } : new string[0]));
            for (int seed = 0; seed < 200; seed++)
            {
                var ids = ConnectionCardBank.Pick(fake, 5, new System.Random(seed), false).Select(pair => pair.id).ToArray();
                Assert.That(ids.Length, Is.EqualTo(5));
                Assert.That(ids.Contains("p0") && ids.Contains("p1"), Is.False, "p0 and p1 never together (one-sided list, symmetric rule).");
            }
            // Impossible without a conflict: the challenge is still dealt in full.
            Assert.That(ConnectionCardBank.Pick(fake, 6, new System.Random(1), false).Count, Is.EqualTo(6));
            Assert.That(ConnectionCardBank.Pick(fake, 7, new System.Random(1), false).Count, Is.EqualTo(6), "Never more pairs than the bank has.");
            Assert.That(ConnectionCardBank.Pick(fake, 0, new System.Random(1), false), Is.Empty);
        }

        [Test]
        public void ValidatorRejectsAnAmbiguousTable()
        {
            Assert.Throws<System.ArgumentException>(() => new ConnectionMatchValidator(new[] { new KeyValuePair<string, string>("a", "a") }));
            Assert.Throws<System.ArgumentException>(() => new ConnectionMatchValidator(new[]
            {
                new KeyValuePair<string, string>("a", "b"), new KeyValuePair<string, string>("a", "c")
            }), "A card belongs to a single connection.");
        }

        [Test]
        public void EachPhaseUsesItsOwnMechanic()
        {
            for (int house = 1; house <= 5; house++) Assert.That(ChallengeMechanics.For(house), Is.EqualTo(ChallengeMechanic.SimpleAssociation));
            for (int house = 6; house <= 10; house++) Assert.That(ChallengeMechanics.For(house), Is.EqualTo(ChallengeMechanic.Connections));
            for (int house = 11; house <= 15; house++) Assert.That(ChallengeMechanics.For(house), Is.EqualTo(ChallengeMechanic.ThirdPhase));
            Assert.That(ChallengeMechanics.For(0), Is.EqualTo(ChallengeMechanic.Unspecified));
            Assert.That((ChallengeMechanics.ConnectionsFirstHouse, ChallengeMechanics.ConnectionsLastHouse), Is.EqualTo((6, 10)));
        }

        [Test]
        public void CardsAreRebuiltForAResumedChallenge()
        {
            ConnectionCardBank bank = Bank();
            List<CardData> deck = bank.BuildDeck(4, new System.Random(3));
            created.AddRange(deck);
            foreach (CardData card in deck)
            {
                Assert.That(bank.TryCreateCard(card.Id, out CardData copy), Is.True, card.Id);
                created.Add(copy);
                Assert.That((copy.DisplayName, copy.Image, copy.AssociationId, copy.FullCardArt), Is.EqualTo((card.DisplayName, card.Image, card.AssociationId, true)));
            }
            Assert.That(bank.TryCreateCard("chave", out _), Is.False, "Only connection ids.");
            Assert.That(bank.TryCreateCard("abelha#1", out _), Is.False, "Never a first-phase card.");
        }

        // ---------- second delivery: 13 new pairs, 3 excluded ----------

        [Test]
        public void TheThirteenNewPairsAreRegisteredWithTheirExplanations()
        {
            ConnectionCardBank bank = Bank();
            ConnectionMatchValidator validator = bank.CreateValidator();
            foreach (string[] expected in NewPairs)
            {
                ConnectionCardBank.Pair pair = bank.Pairs.SingleOrDefault(item => item.id == expected[0]);
                Assert.That(pair, Is.Not.Null, expected[0]);
                Assert.That((pair.first.id, pair.second.id), Is.EqualTo((expected[1], expected[2])), expected[0]);
                Assert.That(pair.explanation, Is.EqualTo(expected[3]), expected[0]);
                Assert.That(pair.phase, Is.EqualTo(2), "Second phase.");
                Assert.That(bank.IsPlayable(pair), Is.True);
                Assert.That(validator.IsMatch(Card(bank, expected[1]), Card(bank, expected[2])), Is.True, expected[0]);
            }
            Assert.That(bank.Pairs.Single(pair => pair.id == "controle-remoto-televisao").Title, Is.EqualTo("Controle remoto + Televisão"));
            Assert.That(bank.Pairs.Single(pair => pair.id == "guarda-sol-praia").Title, Is.EqualTo("Guarda-sol + Praia"));
        }

        [Test]
        public void TheThreeExcludedPairsNeverReachTheGame()
        {
            ConnectionCardBank bank = Bank();
            Assert.That(bank.ExcludedPairs, Is.EquivalentTo(ForbiddenPairs), "Excluded on purpose, by pair...");
            Assert.That(bank.ExcludedCards, Is.EquivalentTo(ForbiddenCards), "...and by card.");
            Assert.That(bank.Pairs.Any(pair => ForbiddenPairs.Contains(pair.id)), Is.False, "Not registered.");
            Assert.That(bank.Pairs.Any(pair => ForbiddenCards.Contains(pair.first.id) || ForbiddenCards.Contains(pair.second.id)), Is.False, "No card of theirs is used by another pair.");
            foreach (string card in ForbiddenCards)
            {
                Assert.That(File.Exists(CardsFolder + "/" + card + ".png"), Is.False, "No sprite imported for " + card);
                Assert.That(bank.TryCreateCard(ConnectionCardBank.Prefix + card, out _), Is.False, "Never rebuilt from a save: " + card);
            }
            // Even if someone registers them later (or marks a pair unavailable, or of another phase), they are never dealt.
            Sprite art = bank.Pairs[0].first.image;
            var copy = Track(ScriptableObject.CreateInstance<ConnectionCardBank>());
            var test = new List<ConnectionCardBank.Pair>(bank.Pairs)
            {
                new ConnectionCardBank.Pair("castor-represa", "natureza", "r", "Explicação.", new ConnectionCardBank.Card("castor", "Castor", art), new ConnectionCardBank.Card("represa", "Represa", art)),
                new ConnectionCardBank.Pair("novo-par", "natureza", "r", "Explicação.", new ConnectionCardBank.Card("caracol", "Caracol", art), new ConnectionCardBank.Card("outra", "Outra", art))
            };
            test[0] = new ConnectionCardBank.Pair(test[0].id, test[0].group, test[0].relation, test[0].explanation, test[0].first, test[0].second) { available = false };
            test[1] = new ConnectionCardBank.Pair(test[1].id, test[1].group, test[1].relation, test[1].explanation, test[1].first, test[1].second) { phase = 3 };
            copy.SetPairs(test);
            copy.SetExclusions(bank.ExcludedPairs, bank.ExcludedCards);
            Assert.That(copy.PlayableCount, Is.EqualTo(51), "53 - 1 unavailable - 1 of another phase; the excluded ones never count.");
            string[] never = { "castor-represa", "novo-par", test[0].id, test[1].id };
            for (int seed = 0; seed < 300; seed++)
            {
                List<CardData> deck = copy.BuildDeck(9, new System.Random(seed));
                created.AddRange(deck);
                Assert.That(deck.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Intersect(never), Is.Empty, "seed " + seed);
            }
        }

        // ---------- each player's own history: a pair never comes back to the same player ----------

        [TestCase(GameDifficulty.Easy)]
        [TestCase(GameDifficulty.Medium)]
        [TestCase(GameDifficulty.Hard)]
        public void APlayerNeverGetsAPairTwiceInTheFiveHouses(GameDifficulty difficulty)
        {
            ConnectionCardBank bank = Bank();
            Assert.That(bank.CoversPhase(difficulty), Is.True, "Enough pairs for houses 6-10 without repeating.");
            for (int seed = 0; seed < 60; seed++)
            {
                var history = new List<string>();
                var random = new System.Random(seed);
                for (int house = 6; house <= 10; house++)
                {
                    List<CardData> deck = bank.BuildDeck(BoardJourney.PairCountFor(house, difficulty), random, history, out int repeated);
                    created.AddRange(deck);
                    string[] pairs = deck.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Distinct().ToArray();
                    Assert.That(repeated, Is.Zero, $"house {house}, seed {seed}");
                    Assert.That(pairs.Intersect(history), Is.Empty, "Never a pair already dealt to this player.");
                    history.AddRange(pairs);
                }
                Assert.That(history.Distinct().Count(), Is.EqualTo(ConnectionCardBank.PairsNeededForPhase(difficulty)));
            }
        }

        [Test]
        public void AnExhaustedBankRepeatsOnlyTheOldestPairsAndSaysSo()
        {
            // Difícil: 45 pairs for the five houses; a "Volte uma casa" inside the phase asks for 9 more, but only 8
            // unseen pairs are left. All 8 are used, plus the pair seen the longest time ago, and the deal reports it.
            ConnectionCardBank bank = Bank();
            var history = new List<string>();
            var random = new System.Random(11);
            for (int i = 0; i < 5; i++)
            {
                List<CardData> deck = bank.BuildDeck(9, random, history, out _);
                created.AddRange(deck);
                history.AddRange(deck.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Distinct());
            }
            string[] unseen = bank.PlayablePairs.Select(pair => pair.id).Except(history).ToArray();
            Assert.That(unseen.Length, Is.EqualTo(8));
            List<CardData> extra = bank.BuildDeck(9, random, history, out int repeated);
            created.AddRange(extra);
            string[] dealt = extra.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Distinct().ToArray();
            Assert.That(repeated, Is.EqualTo(1), "Reported, never silent.");
            Assert.That(dealt.Length, Is.EqualTo(9), "The difficulty is never reduced.");
            Assert.That(unseen.All(dealt.Contains), Is.True, "Every unseen pair first.");
            Assert.That(dealt.Except(unseen).Single(), Is.EqualTo(history[0]), "Then the pair seen the longest time ago.");
        }

        [Test]
        public void DifferentPlayersHaveIndependentHistories()
        {
            ConnectionCardBank bank = Bank();
            var first = new List<string>();
            List<CardData> a = bank.BuildDeck(6, new System.Random(5), first, out _);
            created.AddRange(a);
            first.AddRange(a.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Distinct());
            // Another player, own (empty) history, same draw: the very same pairs are allowed for them.
            List<CardData> b = bank.BuildDeck(6, new System.Random(5), new List<string>(), out int repeated);
            created.AddRange(b);
            Assert.That(repeated, Is.Zero);
            Assert.That(b.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Distinct(), Is.EquivalentTo(first));
            // The first player, with their history, gets other pairs.
            List<CardData> again = bank.BuildDeck(6, new System.Random(5), first, out _);
            created.AddRange(again);
            Assert.That(again.Select(card => ConnectionCardBank.PairIdOf(card.AssociationId)).Intersect(first), Is.Empty);
        }

        [Test]
        public void HistoriesBelongToEachPlayerAndSurviveTurnsAndSaves()
        {
            GameManager game = StartedGame(3);
            string[] ids = game.Players.Players.Select(player => player.Id).ToArray();
            Assert.That(game.RecordConnections(ids[0], new[] { "girafa-pescoco", "arco-flecha" }), Is.EqualTo(2));
            Assert.That(game.RecordConnections(ids[0], new[] { "arco-flecha", "forno-bolo" }), Is.EqualTo(1), "A pair is recorded once.");
            Assert.That(game.RecordConnections(ids[1], new[] { "girafa-pescoco" }), Is.EqualTo(1), "Another player may get the same pair.");
            Assert.That(game.RecordConnections("not-a-player", new[] { "cacto-deserto" }), Is.Zero, "Only players of this match.");
            Assert.That(game.ConnectionHistoryOf(ids[0]), Is.EqualTo(new[] { "girafa-pescoco", "arco-flecha", "forno-bolo" }), "Oldest first.");
            Assert.That(game.ConnectionHistoryOf(ids[1]), Is.EqualTo(new[] { "girafa-pescoco" }));
            Assert.That(game.ConnectionHistoryOf(ids[2]), Is.Empty);

            // A turn change and a restored board never clear it.
            Assert.That(game.Turns.TryBeginChallenge(0) && game.TryEndTurn(), Is.True);
            Assert.That(game.TryRestoreBoard(new[] { 7, 6, 8 }, 1, out string error), Is.True, error);
            Assert.That(game.ConnectionHistoryOf(ids[0]).Count, Is.EqualTo(3));

            // Save and continue: the saved histories come back exactly (written by JSON, as the save file).
            SaveData data = SaveData.CreateBoardCheckpoint("logic", 0, 0, game.Players.Players, new[] { 7, 6, 8 }, 1);
            data.connectionHistory = game.ConnectionHistories;
            SaveData loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(loaded.connectionHistory.Select(entry => entry.player), Is.EqualTo(new[] { ids[0], ids[1] }));
            GameManager continued = StartedGame(0, game.Players.Players.ToList());
            Assert.That(continued.ConnectionHistoryOf(ids[0]), Is.Empty, "A new match starts empty.");
            loaded.connectionHistory.Add(new SavedConnectionHistory { player = "stranger", pairs = new List<string> { "cacto-deserto" } });
            Assert.That(continued.RestoreConnectionHistories(loaded.connectionHistory), Is.EqualTo(2), "Entries of unknown players are ignored.");
            Assert.That(continued.ConnectionHistoryOf(ids[0]), Is.EqualTo(game.ConnectionHistoryOf(ids[0])));
            Assert.That(continued.ConnectionHistoryOf(ids[1]), Is.EqualTo(game.ConnectionHistoryOf(ids[1])));
            // Older saves have no history at all: nothing breaks.
            Assert.That(continued.RestoreConnectionHistories(null), Is.Zero);
            Assert.That(JsonUtility.FromJson<SaveData>("{\"version\":5}").connectionHistory, Is.Not.Null.And.Empty);
        }

        private GameManager StartedGame(int count, List<PlayerData> roster = null)
        {
            GameManager game = Track(new GameObject("Connections game")).AddComponent<GameManager>();
            var serialized = new SerializedObject(game);
            SerializedProperty sequence = serialized.FindProperty("levelSequence");
            sequence.arraySize = 1;
            sequence.GetArrayElementAtIndex(0).objectReferenceValue = CreateLevel("logic", Memora.Levels.LevelKind.Logic);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(game.TryBeginPreparation(), Is.True);
            string error;
            if (roster == null) Assert.That(Memora.Multiplayer.PlayerSetup.TryCreate(count, null, out roster, out error), Is.True, error);
            Assert.That(game.TryPrepareGame(roster, GameDifficulty.Medium, out error), Is.True, error);
            Assert.That(game.TryStartPlaying(), Is.True);
            return game;
        }

        // ---------- the panel of a connections challenge: a taller footer for the explanation, same cards ----------

        [TestCase(10, 140f)] [TestCase(14, 140f)] [TestCase(20, 84f)]
        public void ConnectionsPanelGivesTheExplanationMoreRoomWithoutTouchingTheCards(int count, float footer)
        {
            // The grid (and so every card's size) comes from the same area as in any other challenge.
            MemoryGridLayout grid = MemoryGridLayout.Compute(count, new Vector2(192f, 214f), 20f, ChallengePanelLayout.MaxGridArea, ChallengePanelLayout.MaxCardScale);
            ChallengePanelLayout regular = ChallengePanelLayout.For(grid.Size);
            ChallengePanelLayout panel = ChallengePanelLayout.ForConnections(grid.Size);
            Assert.That(panel.Footer, Is.EqualTo(footer), "Footer of the explanation.");
            Assert.That(panel.Footer, Is.GreaterThan(regular.Footer), "Bigger than the feedback row of the other phases.");
            Assert.That(panel.Size.x, Is.EqualTo(regular.Size.x), "Same width.");
            Assert.That(grid.Size.y, Is.LessThanOrEqualTo(panel.GridArea.y + .01f), "The grid still fits between header and footer.");
            float gridTop = panel.GridCenter.y + grid.Size.y * .5f, gridBottom = panel.GridCenter.y - grid.Size.y * .5f;
            Assert.That(gridTop, Is.LessThanOrEqualTo(panel.Top - ChallengePanelLayout.HeaderHeight + .01f), "Header untouched.");
            Assert.That(gridBottom, Is.GreaterThanOrEqualTo(-panel.Top + panel.Footer - .01f), "The cards never enter the footer.");
            Rect rect = panel.ContentRect;
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(ChallengePanelLayout.HudBottom - ChallengePanelLayout.HudGap + .01f), "Never under the HUD.");
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(ChallengePanelLayout.ConnectionsBottomLimit - .01f), "A safety margin above the bottom edge.");
            Assert.That(rect.yMin, Is.GreaterThan(-ChallengePanelLayout.ContentHeight * .5f), "Never touching the bottom edge.");
            // Only the bottom edge moves: same top edge (title, counter) and the cards exactly where any challenge puts them.
            Assert.That(rect.yMax, Is.EqualTo(regular.ContentRect.yMax).Within(.01f), "Same top edge.");
            Assert.That(panel.Center.y + panel.GridCenter.y, Is.EqualTo(regular.Center.y + regular.GridCenter.y).Within(.01f), "The cards do not move.");
            Assert.That(rect.yMin, Is.LessThan(regular.ContentRect.yMin), "The panel uses the space below it.");
            Assert.That(panel.FooterCenterY, Is.EqualTo(-panel.Top + 4f + panel.Footer * .5f));
        }

        [Test]
        public void SceneDealsConnectionsInTheSecondPhase()
        {
            string guid = AssetDatabase.AssetPathToGUID(BankPath);
            Assert.That(guid, Is.Not.Empty);
            string scene = File.ReadAllText("Assets/Scenes/BoardGameplay.unity");
            Assert.That(scene, Does.Contain("connectionBank: {fileID: 11400000, guid: " + guid + ", type: 2}"), "The challenge of the board scene knows the bank.");
        }
    }
}
