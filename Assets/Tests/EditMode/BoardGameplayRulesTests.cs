using System;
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
        public void TurnsRotateRoundRobinAndOnlyTheActivePlayerAdvances(int count)
        {
            TurnController turns = Turns(count, out PlayerManager players, out BoardJourney journey);
            for (int turn = 0; turn < count * 2; turn++)
            {
                int expected = turn % count;
                Assert.That(turns.ActiveIndex, Is.EqualTo(expected), "Order follows the original roster and wraps after the last player.");
                int[] before = journey.Houses.ToArray();
                Assert.That(turns.TryBeginChallenge(), Is.True);
                Assert.That(turns.TryCompleteChallenge(out int destination), Is.True);
                Assert.That(destination, Is.EqualTo(before[expected] + 1));
                Assert.That(turns.TryCommitAdvance(), Is.True);
                for (int i = 0; i < count; i++)
                    Assert.That(journey.HouseOf(i), Is.EqualTo(before[i] + (i == expected ? 1 : 0)));
            }
            Assert.That(players.Players.Count, Is.EqualTo(count));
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
            Assert.That(turns.TryBeginChallenge(), Is.False, "The next challenge waits for the movement.");
            Assert.That(turns.TryCommitAdvance(), Is.True);
            Assert.That(turns.TryCommitAdvance(), Is.False);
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
            Assert.That(game.Turns.ActiveIndex, Is.EqualTo(1));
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
