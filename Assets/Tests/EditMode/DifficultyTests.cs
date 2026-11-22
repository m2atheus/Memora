using System.Collections.Generic;
using System.Linq;
using Memora.Core;
using Memora.Gameplay;
using Memora.Levels;
using Memora.Models;
using Memora.Multiplayer;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    /// <summary>
    /// Difficulty chosen in "Preparar partida": it only changes the card counts of each challenge. Turns, special
    /// cards, empty cards, individual progress and saves work the same way in every difficulty.
    /// </summary>
    public sealed class DifficultyTests : TestAssets
    {
        // ---------- match flow ----------

        [TestCase(GameDifficulty.Easy, 1)] [TestCase(GameDifficulty.Easy, 6)]
        [TestCase(GameDifficulty.Medium, 1)] [TestCase(GameDifficulty.Medium, 2)]
        [TestCase(GameDifficulty.Hard, 1)] [TestCase(GameDifficulty.Hard, 4)] [TestCase(GameDifficulty.Hard, 6)]
        public void EveryPlayerGetsThePairsOfTheirOwnHouseInTheChosenDifficulty(GameDifficulty difficulty, int count)
        {
            GameManager game = StartedGame(count, difficulty);
            Assert.That(game.Difficulty, Is.EqualTo(difficulty), "One difficulty for the whole team.");
            Assert.That(game.Turns.Difficulty, Is.EqualTo(difficulty));
            // Spread the players over the three phases; each one's challenge follows their own house.
            int[] houses = Enumerable.Range(0, count).Select(i => new[] { 3, 7, 12, 1, 6, 11 }[i]).ToArray();
            Assert.That(game.TryRestoreBoard(houses, 0, game.SpecialCards.Events, out string error), Is.True, error);
            Assert.That(game.Difficulty, Is.EqualTo(difficulty), "Restoring houses keeps the difficulty.");
            for (int turn = 0; turn < count; turn++)
            {
                int house = game.Journey.HouseOf(game.Turns.ActiveIndex);
                Assert.That(game.Turns.TryBeginChallenge(), Is.True);
                Assert.That(game.Turns.ChallengePairCount, Is.EqualTo(BoardJourney.PairCountFor(house, difficulty)), $"Player {turn + 1} at house {house}.");
                Assert.That(game.TryEndTurn(), Is.True, "A miss passes the turn, as in every difficulty.");
            }
            if (count == 1) Assert.That(game.Turns.ActiveIndex, Is.Zero, "Solo keeps playing after a miss.");
        }

        [TestCase(GameDifficulty.Easy, 40)] [TestCase(GameDifficulty.Medium, 80)] [TestCase(GameDifficulty.Hard, 110)]
        public void CompletingKeepsTheTurnAndScoresThePairsOfTheChallenge(GameDifficulty difficulty, int pointsAtHouse14)
        {
            GameManager game = StartedGame(2, difficulty);
            Assert.That(game.TryRestoreBoard(new[] { 14, 3 }, 0, game.SpecialCards.Events, out string error), Is.True, error);
            Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _), Is.True);
            Assert.That(game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Scores.Score, Is.EqualTo(pointsAtHouse14), "10 points per pair actually solved.");
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 15, 3 }), "Only the active piece advances one house.");
            Assert.That(game.Turns.ActiveIndex, Is.EqualTo(1), "The arrived player is skipped.");
            Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Turns.ActiveIndex, Is.EqualTo(1), "Completing a challenge keeps the turn.");
        }

        [TestCase(GameDifficulty.Easy)] [TestCase(GameDifficulty.Medium)] [TestCase(GameDifficulty.Hard)]
        public void SoloPlaysTheWholeBoardWithoutPassTurnCards(GameDifficulty difficulty)
        {
            GameManager game = StartedGame(1, difficulty);
            Assert.That(game.SpecialCards.Events.Any(item => item.Type == SpecialCardType.SkipTurn), Is.False, "Never 'Passar a vez' in solo.");
            Assert.That(game.SpecialCards.Count, Is.EqualTo(9), "Three opportunities per phase, as in every difficulty.");
            for (int house = 1; house < BoardJourney.HouseCount; house++)
            {
                Assert.That(game.Turns.TryBeginChallenge(), Is.True);
                Assert.That(game.Turns.ChallengePairCount, Is.EqualTo(BoardJourney.PairCountFor(house, difficulty)));
                Assert.That(game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            }
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
        }

        [TestCase(2)] [TestCase(6)]
        public void SpecialCardOpportunitiesDoNotDependOnTheDifficulty(int count)
        {
            foreach (GameDifficulty difficulty in GameDifficulties.Selectable)
            {
                GameManager game = StartedGame(count, difficulty);
                foreach (PlayerData player in game.Players.Players)
                {
                    IReadOnlyList<SpecialCardEvent> own = game.SpecialCards.EventsOf(player.Id);
                    for (int phase = 0; phase < ChallengePhases.Count; phase++)
                        Assert.That(own.Count(item => ChallengePhases.IndexOf(item.House) == phase), Is.EqualTo(3), $"{difficulty}: 3 per phase for each player.");
                }
                Object.DestroyImmediate(game.gameObject);
            }
        }

        [Test]
        public void ANewMatchChoosesItsOwnDifficultyAndInvalidValuesAreRejected()
        {
            GameManager game = StartedGame(2, GameDifficulty.Hard);
            Assert.That(game.TryReturnToMenu() && game.TryBeginPreparation(), Is.True);
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            Assert.That(game.TryPrepareGame(roster, (GameDifficulty)42, out string error), Is.False, "Unknown difficulty.");
            Assert.That(error, Is.Not.Empty);
            Assert.That(game.TryPrepareGame(roster, GameDifficulty.Easy, out error), Is.True, error);
            Assert.That(game.Difficulty, Is.EqualTo(GameDifficulty.Easy));
            Assert.That(game.TryPrepareGame(roster, out error), Is.True, error);
            Assert.That(game.Difficulty, Is.EqualTo(GameDifficulty.Medium), "Médio when nothing is chosen.");
        }

        // ---------- unfinished challenges ----------

        [Test]
        public void SavedChallengesBelongToTheDifficultyTheyWereDealtIn()
        {
            // Médio, house 6: 6 pairs + 2 extra cards = 14.
            SavedChallenge medium = Record("p", 6, 6, 2, 1, GameDifficulty.Medium);
            Assert.That(ChallengeRecords.IsValid(medium), Is.True);
            Assert.That(ChallengeRecords.IsValid(medium, GameDifficulty.Medium), Is.True);
            Assert.That(ChallengeRecords.IsValid(medium, GameDifficulty.Hard), Is.False, "Never moved into another difficulty.");
            medium.difficulty = null;
            Assert.That(ChallengeRecords.IsValid(medium, GameDifficulty.Medium), Is.True, "A record without a name belongs to the match.");
            Assert.That(ChallengeRecords.IsValid(medium, GameDifficulty.Classic), Is.False, "14 cards were never dealt at house 6 in Classic.");
            medium.difficulty = "Impossible";
            Assert.That(ChallengeRecords.IsValid(medium, GameDifficulty.Medium), Is.False);

            // Difícil, house 13: 11 pairs + 1 empty + 1 special = 24; one card fewer or more is rejected.
            SavedChallenge hard = Record("p", 13, 11, 1, 3, GameDifficulty.Hard, "Shuffle");
            Assert.That(ChallengeRecords.IsValid(hard, GameDifficulty.Hard), Is.True);
            Assert.That(hard.slots.Count, Is.EqualTo(24));
            hard.slots.Add(new SavedChallengeSlot { kind = "Empty" });
            Assert.That(ChallengeRecords.IsValid(hard, GameDifficulty.Hard), Is.False, "Events never add a card.");

            // Fácil, house 12: still 4 pairs + 2 empty cards.
            Assert.That(ChallengeRecords.IsValid(Record("p", 12, 4, 2, 0, GameDifficulty.Easy), GameDifficulty.Easy), Is.True);
            Assert.That(ChallengeRecords.IsValid(Record("p", 12, 8, 2, 0, GameDifficulty.Easy), GameDifficulty.Easy), Is.False);

            // Classic (older saves), house 8: 6 pairs and no reserved slot = 12 cards.
            Assert.That(ChallengeRecords.IsValid(Record("p", 8, 6, 0, 2, GameDifficulty.Classic), GameDifficulty.Classic), Is.True);
        }

        [Test]
        public void TheMatchOnlyKeepsChallengesOfItsDifficulty()
        {
            GameManager game = StartedGame(2, GameDifficulty.Hard);
            string[] ids = game.Players.Players.Select(player => player.Id).ToArray();
            Assert.That(game.StoreChallengeState(Record(ids[0], 1, 8, 2, 1, GameDifficulty.Hard)), Is.True, "Difícil, house 1: 8 pairs.");
            Assert.That(game.StoreChallengeState(Record(ids[1], 1, 4, 2, 1, GameDifficulty.Medium)), Is.False, "A Médio grid is not resized into Difícil.");
            Assert.That(game.RestoreChallengeStates(new[] { Record(ids[0], 1, 8, 2, 2, GameDifficulty.Hard), Record(ids[1], 1, 4, 2, 0, GameDifficulty.Easy) }), Is.EqualTo(1));
            Assert.That(game.TryGetChallengeState(ids[0], out SavedChallenge kept) && ChallengeRecords.MatchedPairs(kept) == 2, Is.True, "Found pairs kept.");
            Assert.That(game.TryGetChallengeState(ids[1], out _), Is.False, "That player simply gets a new challenge.");
        }

        // ---------- saves ----------

        [Test]
        public void TheDifficultyAndTheChallengesRoundTripThroughTheSave()
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 0, roster, new[] { 13, 4 }, 0);
            data.SetDifficulty(GameDifficulty.Hard);
            data.challenges = new List<SavedChallenge> { Record(roster[0].Id, 13, 11, 1, 4, GameDifficulty.Hard, "BackOneHouse"), Record(roster[1].Id, 4, 8, 2, 1, GameDifficulty.Hard) };
            data.challenges[1].slots.First(slot => slot.kind == "Empty").done = true;
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);

            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(copy.difficulty, Is.EqualTo("Hard"));
            Assert.That(copy.TryGetDifficulty(out GameDifficulty difficulty) && difficulty == GameDifficulty.Hard, Is.True);
            Assert.That(copy.challenges.Select(record => record.difficulty), Is.All.EqualTo("Hard"));
            Assert.That(copy.challenges[0].slots.Count, Is.EqualTo(24), "The distribution is kept slot by slot.");
            Assert.That(copy.challenges[0].slots.Select(slot => slot.card), Is.EqualTo(data.challenges[0].slots.Select(slot => slot.card)));
            Assert.That(ChallengeRecords.MatchedPairs(copy.challenges[0]), Is.EqualTo(4));
            Assert.That(copy.challenges[1].slots.Count(slot => slot.kind == "Empty" && slot.done), Is.EqualTo(1), "Revealed empty cards stay revealed.");
            Assert.That(SaveManager.TryValidate(copy, out error), Is.True, error);

            copy.SetDifficulty(GameDifficulty.Medium);
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "Changing the difficulty would resize the saved challenges: rejected.");
            copy.difficulty = null;
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "A current save must name its difficulty.");
            copy.difficulty = "Expert";
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False);
        }

        [Test]
        public void VersionFourSavesContinueInClassicWithTheirChallengesUntouched()
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            SaveData old = SaveData.CreateBoardCheckpoint("memory", 0, 50, roster, new[] { 8, 3 }, 0);
            old.version = SaveData.IndividualSpecialCardsVersion;
            // A version-4 house-8 challenge: 6 pairs + the special card = 13 cards, no empty card (the old table).
            old.challenges = new List<SavedChallenge> { Record(roster[0].Id, 8, 6, 0, 2, null, "SkipTurn"), Record(roster[1].Id, 3, 4, 2, 1, null) };
            string json = JsonUtility.ToJson(old).Replace(",\"difficulty\":\"Medium\"", string.Empty).Replace(",\"difficulty\":\"\"", string.Empty);
            Assert.That(json, Does.Not.Contain("\"difficulty\":\"Medium\""), "A version-4 file has no difficulty.");

            SaveData loaded = JsonUtility.FromJson<SaveData>(json);
            Assert.That(SaveManager.TryValidate(loaded, out string error), Is.True, error);
            Assert.That(loaded.Difficulty, Is.EqualTo(GameDifficulty.Classic), "No difficulty: the compatibility table, not the new default.");
            loaded.MigrateLegacy();
            Assert.That(loaded.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(loaded.difficulty, Is.EqualTo("Classic"));
            Assert.That(loaded.challenges.Count, Is.EqualTo(2), "Unfinished challenges are kept, not discarded.");
            Assert.That(loaded.challenges[0].slots.Count, Is.EqualTo(13), "Same cards: never resized to the new 14-card table.");
            Assert.That(loaded.challenges.Select(record => record.difficulty), Is.All.EqualTo("Classic"));
            Assert.That(ChallengeRecords.MatchedPairs(loaded.challenges[0]), Is.EqualTo(2));
            Assert.That(loaded.specialCardsPlanned, Is.True, "Version 4 already has individual special cards.");
            Assert.That(SaveManager.TryValidate(loaded, out error), Is.True, error);

            // Continuing in Classic: the old challenge is accepted as it is, and new ones follow the old table.
            GameManager game = StartedGame(2, GameDifficulty.Classic, roster);
            Assert.That(game.TryRestoreBoard(new[] { 8, 3 }, 0, null, out error), Is.True, error);
            Assert.That(game.RestoreChallengeStates(loaded.challenges), Is.EqualTo(2));
            Assert.That(game.Turns.TryBeginChallenge(8) && game.Turns.ChallengePairCount == 6, Is.True);
        }

        // ---------- helpers ----------

        /// <summary>
        /// A record of <paramref name="pairs"/> pairs (the first <paramref name="found"/> found), <paramref name="empty"/>
        /// empty cards and an optional special card, dealt in <paramref name="difficulty"/> (null: no name, as in v4).
        /// </summary>
        private static SavedChallenge Record(string player, int house, int pairs, int empty, int found, GameDifficulty? difficulty, string special = null)
        {
            var record = new SavedChallenge
            {
                player = player, house = house, pairs = pairs,
                difficulty = difficulty.HasValue ? GameDifficulties.ToSaved(difficulty.Value) : null
            };
            for (int pair = 0; pair < pairs; pair++)
                for (int copy = 1; copy <= 2; copy++)
                    record.slots.Add(new SavedChallengeSlot { kind = "Normal", card = "image" + pair + "#" + copy, done = pair < found });
            for (int i = 0; i < empty; i++) record.slots.Add(new SavedChallengeSlot { kind = "Empty" });
            if (special != null) record.slots.Add(new SavedChallengeSlot { kind = "Special", special = special });
            return record;
        }

        private GameManager StartedGame(int count, GameDifficulty difficulty, List<PlayerData> roster = null)
        {
            GameManager game = Track(new GameObject("Difficulty game")).AddComponent<GameManager>();
            var serialized = new SerializedObject(game);
            SerializedProperty sequence = serialized.FindProperty("levelSequence");
            sequence.arraySize = 1;
            sequence.GetArrayElementAtIndex(0).objectReferenceValue = CreateLevel("logic", LevelKind.Logic);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(game.TryBeginPreparation(), Is.True);
            string error;
            if (roster == null) Assert.That(PlayerSetup.TryCreate(count, null, out roster, out error), Is.True, error);
            Assert.That(game.TryPrepareGame(roster, difficulty, out error), Is.True, error);
            Assert.That(game.TryStartPlaying(), Is.True);
            return game;
        }
    }
}
