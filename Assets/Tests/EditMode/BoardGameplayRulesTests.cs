using System;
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
    public sealed class BoardGameplayRulesTests : TestAssets
    {
        [TestCase(1)] [TestCase(2)] [TestCase(4)] [TestCase(6)]
        public void SelectionAlwaysAssignsDistinctValidPieces(int count)
        {
            var selection = new PieceSelection(); selection.SetPlayerCount(count);
            Assert.That(selection.Selected.Count, Is.EqualTo(count));
            Assert.That(selection.Selected.Distinct().Count(), Is.EqualTo(count));
            Assert.That(selection.Selected.All(PlayerCharacters.IsValid), Is.True);
            if (count > 1) Assert.That(selection.TrySelect(0, selection.Selected[1]), Is.False);
            else Assert.That(selection.TrySelect(0, "orange"), Is.True, "A solo player may pick any of the six pieces.");
        }
        [Test]
        public void ReducingRosterReleasesOnlyRemovedPlayersCharacters()
        {
            var selection = new PieceSelection(); selection.SetPlayerCount(2);
            Assert.That(selection.TrySelect(0, "purple"), Is.True);
            Assert.That(selection.TrySelect(1, "orange"), Is.True);
            selection.SetPlayerCount(6);
            Assert.That(selection.Selected.Take(2), Is.EqualTo(new[] { "purple", "orange" }));
            string released = selection.Selected[5];
            selection.SetPlayerCount(2);
            Assert.That(selection.OwnerOf(released), Is.EqualTo(-1));
            selection.SetPlayerCount(4);
            Assert.That(selection.Selected.Distinct().Count(), Is.EqualTo(4));
            Assert.That(selection.Selected.Take(2), Is.EqualTo(new[] { "purple", "orange" }));
        }
        [Test]
        public void SetupRejectsDuplicatedOrMissingCharactersBeforeCreatingRoster()
        {
            Assert.That(PlayerSetup.TryCreate(2, null, new[] { "blue", "blue" }, out _, out _), Is.False);
            Assert.That(PlayerSetup.TryCreate(2, null, new[] { "blue", "unknown" }, out _, out _), Is.False);
            Assert.That(PlayerSetup.TryCreate(2, null, new[] { "blue" }, out _, out _), Is.False);
            Assert.That(PlayerSetup.TryCreate(2, new[] { " Ana ", "" }, new[] { "orange", "purple" }, out var roster, out _), Is.True);
            Assert.That(roster[0].CharacterId, Is.EqualTo("orange"));
            Assert.That(roster[0].DisplayName, Is.EqualTo("Ana"));
            Assert.That(roster[1].DisplayName, Is.EqualTo("Jogador 2"));
            Assert.That(roster[0].Id, Is.Not.EqualTo(roster[1].Id));
        }
        [Test]
        public void EachPlayerHasOwnHouseAndDifficultyAndStopsAtTheArrival()
        {
            var journey = new BoardJourney();
            journey.Configure(3);
            for (int step = 0; step < 3; step++) journey.TryAdvance(1);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 1, 4, 1 }), "Advancing one player never moves the others.");
            journey.Restore(new[] { 4, 11, 15 });
            Assert.That(BoardJourney.PairCountFor(journey.HouseOf(0)), Is.EqualTo(4), "Houses 1-5: initial challenges (2 pairs doubled).");
            Assert.That(BoardJourney.PairCountFor(journey.HouseOf(1)), Is.EqualTo(8), "Houses 11-15: advanced challenges (4 pairs doubled).");
            for (int house = 1; house <= 15; house++)
                Assert.That(BoardJourney.PairCountFor(house), Is.EqualTo(house <= 5 ? 4 : house <= 10 ? 6 : 8));
            Assert.That(journey.IsPlayerFinished(2), Is.True);
            Assert.That(journey.TryAdvance(2), Is.False, "Nobody goes past house 15.");
            Assert.That(journey.HouseOf(2), Is.EqualTo(15));
            Assert.That(journey.IsFinished, Is.False, "The team finishes only when everyone arrives.");
            journey.Restore(new[] { 15, 15, 15 });
            Assert.That(journey.IsFinished, Is.True);
            Assert.That(journey.Progress, Is.EqualTo(1f));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(4)] [TestCase(6)]
        public void AMissPassesTheTurnInRosterOrderWithoutMovingAnyone(int count)
        {
            TurnController turns = Turns(count, out PlayerManager players, out BoardJourney journey);
            Assert.That(turns.CanPassTurn, Is.EqualTo(count > 1), "Solo has nobody to pass the turn to.");
            for (int turn = 0; turn < count * 2; turn++)
            {
                int expected = turn % count;
                Assert.That(turns.ActiveIndex, Is.EqualTo(expected), "Order follows the original roster and wraps after the last player.");
                int[] before = journey.Houses.ToArray();
                Assert.That(turns.TryBeginChallenge(), Is.True);
                Assert.That(turns.TryEndTurn(), Is.True, "A wrong pair ends the turn.");
                Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
                Assert.That(journey.Houses, Is.EqualTo(before), "A miss never moves a piece.");
                Assert.That(turns.TryEndTurn(), Is.False, "Only an open challenge can end a turn.");
            }
            Assert.That(players.Players.Count, Is.EqualTo(count));
        }

        [TestCase(1)] [TestCase(2)] [TestCase(4)] [TestCase(6)]
        public void CompletingAChallengeAdvancesOnlyTheActivePlayerAndKeepsTheTurn(int count)
        {
            TurnController turns = Turns(count, out _, out BoardJourney journey);
            for (int step = 0; step < 3; step++)
            {
                int[] before = journey.Houses.ToArray();
                Assert.That(turns.TryBeginChallenge(), Is.True);
                Assert.That(turns.TryCompleteChallenge(out int destination), Is.True);
                Assert.That(destination, Is.EqualTo(before[0] + 1));
                Assert.That(turns.TryCommitAdvance(), Is.True);
                for (int i = 0; i < count; i++)
                    Assert.That(journey.HouseOf(i), Is.EqualTo(before[i] + (i == 0 ? 1 : 0)), "Only the active piece advances.");
                Assert.That(turns.ActiveIndex, Is.Zero, "Success keeps the turn: the same player goes on at the next house.");
                Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
            }
            Assert.That(turns.TryBeginChallenge() && turns.ChallengeHouse == 4, Is.True, "The next challenge belongs to the new house.");
            if (count > 1)
            {
                Assert.That(turns.TryEndTurn(), Is.True);
                Assert.That(journey.Houses.Skip(1), Is.All.EqualTo(1), "Players can be on different houses.");
                Assert.That(turns.ActiveIndex, Is.EqualTo(1));
            }
        }

        [Test]
        public void AResumedChallengeKeepsTheHouseItWasOpenedAt()
        {
            TurnController turns = Turns(2, out _, out BoardJourney journey);
            journey.Restore(new[] { 6, 3 });
            turns.Reset();
            Assert.That(turns.TryBeginChallenge(5), Is.True, "E.g. 'Avance uma casa' moved the piece from 5 to 6 mid-challenge.");
            Assert.That(turns.ChallengeHouse, Is.EqualTo(5));
            Assert.That(turns.ChallengePairCount, Is.EqualTo(4), "The pairs of house 5, not of house 6.");
            Assert.That(turns.TryCompleteChallenge(out int destination) && destination == 7, Is.True, "Completing still advances from the current house.");
            turns.TryCommitAdvance();
            Assert.That(turns.TryBeginChallenge(99), Is.True);
            Assert.That(turns.ChallengeHouse, Is.EqualTo(7), "An impossible house falls back to the player's own house.");
        }

        [Test]
        public void ChallengeFlowRejectsDuplicatesAndSimultaneousChallenges()
        {
            TurnController turns = Turns(2, out _, out BoardJourney journey);
            Assert.That(turns.TryCompleteChallenge(out _), Is.False, "Nothing to complete before the challenge opens.");
            Assert.That(turns.TryCommitAdvance(), Is.False);
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryBeginChallenge(), Is.False, "Only one challenge at a time.");
            Assert.That(turns.TryCompleteChallenge(out _), Is.True);
            Assert.That(turns.TryCompleteChallenge(out _), Is.False, "Repeated completion cannot grant a second advance.");
            Assert.That(turns.TryEndTurn(), Is.False, "A solved challenge cannot also end the turn as a miss.");
            Assert.That(turns.TryBeginChallenge(), Is.False, "The next challenge waits for the movement.");
            Assert.That(turns.TryCommitAdvance(), Is.True);
            Assert.That(turns.TryCommitAdvance(), Is.False);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(turns.ActiveIndex, Is.Zero, "A completed challenge keeps the turn.");
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryEndTurn(), Is.True, "A miss ends the turn without any advance.");
            Assert.That(journey.Houses, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(turns.ActiveIndex, Is.EqualTo(1));
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryAbandonChallenge(), Is.True, "Ending a turn safely grants no advance.");
            Assert.That(journey.Houses, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(turns.ActiveIndex, Is.EqualTo(0));
        }

        [Test]
        public void ArrivedPlayersAreSkippedAndTheTeamFinishesWhenEveryoneArrives()
        {
            TurnController turns = Turns(3, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 14, 15, 13 });
            players.TrySetTurn(0);
            turns.Reset();
            Play(turns);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 15, 15, 13 }));
            Assert.That(turns.ActiveIndex, Is.EqualTo(2), "Player 2 already arrived and is skipped.");
            Play(turns);
            Assert.That(turns.ActiveIndex, Is.EqualTo(2), "The only remaining player keeps playing.");
            Play(turns);
            Assert.That(journey.IsFinished, Is.True);
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Finished));
            Assert.That(turns.TryBeginChallenge(), Is.False, "No challenge after everyone arrived.");
        }

        [Test]
        public void RestoringATurnOfAnArrivedPlayerMovesToTheNextOne()
        {
            TurnController turns = Turns(3, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 3, 15, 2 });
            players.TrySetTurn(1);
            turns.Reset();
            Assert.That(turns.ActiveIndex, Is.EqualTo(2));
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
        }

        [Test]
        public void SoloMatchPlaysEveryTurnUntilTheArrival()
        {
            TurnController turns = Turns(1, out _, out BoardJourney journey);
            Assert.That(turns.IsSolo, Is.True);
            for (int house = 1; house < 15; house++)
            {
                Assert.That(turns.ActiveIndex, Is.Zero);
                Assert.That(turns.ActivePairCount, Is.EqualTo(BoardJourney.PairCountFor(house)));
                Play(turns);
            }
            Assert.That(journey.HouseOf(0), Is.EqualTo(15));
            Assert.That(journey.IsFinished, Is.True);
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Finished));
        }

        [Test]
        public void GameManagerCommitsOnlyTheActivePlayerAndFinishesWithTheLastArrival()
        {
            GameManager game = StartedGame(2);
            Assert.That(game.TryRestoreBoard(new[] { 14, 13 }, 0, out string error), Is.True, error);
            Assert.That(game.TryCompleteBoardChallenge(), Is.False, "No advance without a solved challenge.");
            Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _), Is.True);
            Assert.That(game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 15, 13 }));
            Assert.That(game.Scores.Score, Is.EqualTo(80), "Cooperative score from the mover's own difficulty (8 pairs x 10).");
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Playing), "One arrival does not end the match.");
            for (int i = 0; i < 2; i++)
            {
                Assert.That(game.Turns.ActiveIndex, Is.EqualTo(1), "The arrived player is skipped.");
                Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _), Is.True);
                Assert.That(game.TryCompleteBoardChallenge(), Is.True);
            }
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 15, 15 }));
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
        }

        [Test]
        public void SoloGameStartsAndFinishesThroughTheSameServices()
        {
            GameManager game = StartedGame(1);
            Assert.That(game.Turns.IsSolo, Is.True);
            for (int house = 1; house < 15; house++)
            {
                Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _), Is.True);
                Assert.That(game.TryCompleteBoardChallenge(), Is.True);
            }
            Assert.That(game.Journey.HouseOf(0), Is.EqualTo(15));
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
        }

        [Test]
        public void PendingAdvanceIsCommittedOnceWhenLeavingDuringAMovement()
        {
            GameManager game = StartedGame(3);
            Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _), Is.True);
            Assert.That(game.TryPause(), Is.True);
            Assert.That(game.TryCommitPendingAdvance(), Is.True);
            Assert.That(game.TryCommitPendingAdvance(), Is.False);
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 2, 1, 1 }));
            Assert.That(game.Turns.ActiveIndex, Is.Zero, "The player who completed the challenge keeps the turn.");
        }

        [Test]
        public void EachPlayerKeepsTheirOwnUnfinishedChallenge()
        {
            GameManager game = StartedGame(3);
            string[] ids = game.Players.Players.Select(player => player.Id).ToArray();
            SavedChallenge first = Record(ids[0], 1, 1), second = Record(ids[1], 1, 0);
            Assert.That(game.StoreChallengeState(first) && game.StoreChallengeState(second), Is.True);
            Assert.That(game.StoreChallengeState(Record("someone-else", 1, 0)), Is.False, "Only players of this match.");
            Assert.That(game.TryGetChallengeState(ids[0], out SavedChallenge kept) && kept == first, Is.True);
            Assert.That(game.TryGetChallengeState(ids[2], out _), Is.False, "No state mixed between players.");
            Assert.That(game.ChallengeStates.Select(state => state.player), Is.EqualTo(new[] { ids[0], ids[1] }), "Saved in roster order.");

            // A miss keeps the challenge and passes the turn; completing a challenge drops it (the next house gets a new one).
            game.Turns.TryBeginChallenge(first.house);
            Assert.That(game.TryEndTurn(), Is.True);
            Assert.That(game.Turns.ActiveIndex, Is.EqualTo(1));
            Assert.That(game.TryGetChallengeState(ids[0], out _), Is.True, "Still there for the player's next turn.");
            game.Turns.TryBeginChallenge(second.house);
            Assert.That(game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.TryGetChallengeState(ids[1], out _), Is.False, "A completed challenge is not resumed.");
            Assert.That(game.TryGetChallengeState(ids[0], out _), Is.True, "Other players' challenges are untouched.");
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 1, 2, 1 }), "Players on different houses.");

            // Continue: invalid or foreign records are ignored; a new match starts clean.
            Assert.That(game.RestoreChallengeStates(new[] { first, Record("someone-else", 1, 0), Record(ids[2], 1, 4) }), Is.EqualTo(1));
            Assert.That(game.TryReturnToMenu() && game.TryBeginPreparation(), Is.True);
            PlayerSetup.TryCreate(3, null, out var roster, out _);
            Assert.That(game.TryPrepareGame(roster, out string error), Is.True, error);
            Assert.That(game.ChallengeStates, Is.Empty, "A new match never inherits challenges.");
        }

        [Test]
        public void SavedChallengesMustDescribeARealGrid()
        {
            Assert.That(ChallengeRecords.IsValid(Record("p", 1, 0)), Is.True);
            Assert.That(ChallengeRecords.IsValid(Record("p", 1, 3)), Is.True, "3 of 4 pairs found.");
            Assert.That(ChallengeRecords.IsValid(Record("p", 1, 4)), Is.False, "A finished challenge is never kept.");
            SavedChallenge odd = Record("p", 1, 0); odd.slots[0].done = true;
            Assert.That(ChallengeRecords.IsValid(odd), Is.False, "Found cards come in pairs.");
            SavedChallenge wrongPairs = Record("p", 1, 0); wrongPairs.pairs = 6;
            Assert.That(ChallengeRecords.IsValid(wrongPairs), Is.False);
            SavedChallenge missingCard = Record("p", 1, 0); missingCard.slots.RemoveAt(9);
            Assert.That(ChallengeRecords.IsValid(missingCard), Is.False, "Houses 1-5 always have 10 cards.");
            SavedChallenge duplicated = Record("p", 1, 0); duplicated.slots[1].card = duplicated.slots[0].card;
            Assert.That(ChallengeRecords.IsValid(duplicated), Is.False);
            SavedChallenge special = Record("p", 1, 0); special.slots[9] = new SavedChallengeSlot { kind = "Special", special = "Shuffle" };
            Assert.That(ChallengeRecords.IsValid(special), Is.True, "8 normal + 1 empty + 1 special.");
            special.slots[9].special = "Teleport";
            Assert.That(ChallengeRecords.IsValid(special), Is.False);
            SavedChallenge arrival = Record("p", 1, 0); arrival.house = 15;
            Assert.That(ChallengeRecords.IsValid(arrival), Is.False, "No challenge on the arrival.");
            Assert.That(ChallengeRecords.MatchedPairs(Record("p", 1, 3)), Is.EqualTo(3));
        }

        [Test]
        public void UnfinishedChallengesRoundTripThroughTheSave()
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 0, roster, new[] { 1, 1 }, 1);
            data.challenges = new List<SavedChallenge> { Record(roster[0].Id, 1, 2), Record(roster[1].Id, 1, 1) };
            data.challenges[0].slots[8].done = true; // A used empty card stays used.
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(copy.challenges.Count, Is.EqualTo(2));
            Assert.That(copy.challenges[0].slots.Select(slot => slot.card), Is.EqualTo(data.challenges[0].slots.Select(slot => slot.card)), "Same cards in the same places.");
            Assert.That(copy.challenges[0].slots.Select(slot => slot.done), Is.EqualTo(data.challenges[0].slots.Select(slot => slot.done)));
            copy.challenges[1].player = roster[0].Id;
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "One unfinished challenge per player.");
            copy.challenges[1].player = "someone-else";
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "Only players of the save.");
        }

        /// <summary>A house-1 challenge record: 4 pairs (a/a', b/b', ...), the first <paramref name="found"/> found, 2 empty cards.</summary>
        private static SavedChallenge Record(string player, int house, int found)
        {
            var record = new SavedChallenge { player = player, house = house, pairs = 4 };
            for (int pair = 0; pair < 4; pair++)
                for (int copy = 1; copy <= 2; copy++)
                    record.slots.Add(new SavedChallengeSlot { kind = "Normal", card = "image" + pair + "#" + copy, done = pair < found });
            record.slots.Add(new SavedChallengeSlot { kind = "Empty" });
            record.slots.Add(new SavedChallengeSlot { kind = "Empty" });
            return record;
        }

        [Test]
        public void ARestartResetsIndividualProgressAndTurns()
        {
            GameManager game = StartedGame(2);
            game.Turns.TryBeginChallenge(); game.Turns.TryCompleteChallenge(out _); game.TryCompleteBoardChallenge();
            game.Turns.TryBeginChallenge();
            Assert.That(game.TryReturnToMenu(), Is.True);
            Assert.That(game.TryBeginPreparation(), Is.True);
            PlayerSetup.TryCreate(4, null, out var roster, out _);
            Assert.That(game.TryPrepareGame(roster, out string error), Is.True, error);
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 1, 1, 1, 1 }));
            Assert.That(game.Turns.ActiveIndex, Is.Zero);
            Assert.That(game.Turns.Phase, Is.EqualTo(TurnPhase.Idle), "A challenge left open by the previous match is discarded.");
        }

        private GameManager StartedGame(int count)
        {
            GameManager game = Track(new GameObject("Turn game")).AddComponent<GameManager>();
            var serialized = new SerializedObject(game);
            SerializedProperty sequence = serialized.FindProperty("levelSequence");
            sequence.arraySize = 1;
            sequence.GetArrayElementAtIndex(0).objectReferenceValue = CreateLevel("logic", LevelKind.Logic);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(game.TryBeginPreparation(), Is.True);
            Assert.That(PlayerSetup.TryCreate(count, null, out var roster, out string error), Is.True, error);
            Assert.That(game.TryPrepareGame(roster, out error), Is.True, error);
            Assert.That(game.TryStartPlaying(), Is.True);
            return game;
        }

        [Test]
        public void BoardCheckpointRoundTripsCharactersTurnAndIndividualHouses()
        {
            PlayerSetup.TryCreate(4, null, out var roster, out _);
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 80, roster, new[] { 7, 5, 6, 15 }, 2);
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(copy.players.Select(p => p.characterId), Is.EqualTo(roster.Select(p => p.CharacterId)));
            Assert.That(copy.players.Select(p => p.id), Is.EqualTo(roster.Select(p => p.Id)));
            Assert.That(copy.players.Select(p => p.house), Is.EqualTo(new[] { 7, 5, 6, 15 }));
            Assert.That(copy.levelProgress, Is.EqualTo(5));
            Assert.That(copy.activePlayerIndex, Is.EqualTo(2));
            Assert.That(SaveManager.TryValidate(copy, out error), Is.True, error);
            copy.players[1].characterId = copy.players[0].characterId;
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False);
            data.levelProgress = 15;
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
        }

        private static TurnController Turns(int count, out PlayerManager players, out BoardJourney journey)
        {
            players = new PlayerManager();
            Assert.That(PlayerSetup.TryCreate(count, null, out var roster, out string error), Is.True, error);
            players.Configure(roster);
            journey = new BoardJourney();
            journey.Configure(count);
            var turns = new TurnController(players, journey);
            turns.Reset();
            return turns;
        }
        private static void Play(TurnController turns)
        {
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryCompleteChallenge(out _), Is.True);
            Assert.That(turns.TryCommitAdvance(), Is.True);
        }
        [Test]
        public void LegacyLevelStartWithoutCharacterIdsRemainsReadable()
        {
            var roster = new[] { new PlayerData("a", "Ana", Color.blue), new PlayerData("b", "Bia", Color.red) };
            Assert.That(SaveManager.TryValidate(SaveData.CreateLevelStart("memory", 0, 0, roster), out _), Is.True);
        }
    }
}
