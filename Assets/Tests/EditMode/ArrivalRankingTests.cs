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
    /// Arrival order and placements: the first player to reach house 15 is 1st, the next 2nd, and so on. Arrived
    /// players leave the turn rotation; the match ends only when everyone arrived (solo: when the player arrives).
    /// </summary>
    public sealed class ArrivalRankingTests : TestAssets
    {
        // ---------- rules (pure) ----------

        [Test]
        public void TheRequestExampleRanksAThenBThenDThenC()
        {
            // 4 players near the end; A arrives first, then B, then D, then C.
            TurnController turns = Turns(4, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 14, 14, 14, 14 });
            turns.Reset();
            Complete(turns);                                   // A (0) arrives: 1st.
            Assert.That(journey.PlacementOf(0), Is.EqualTo(1));
            Assert.That(turns.ActiveIndex, Is.EqualTo(1), "The arrived player hands the turn over.");
            Assert.That(turns.Phase, Is.Not.EqualTo(TurnPhase.Finished), "One arrival does not end the match.");
            Complete(turns);                                   // B (1) arrives: 2nd.
            Assert.That(turns.ActiveIndex, Is.EqualTo(2));
            Miss(turns);                                       // C (2) misses.
            Assert.That(turns.ActiveIndex, Is.EqualTo(3));
            Complete(turns);                                   // D (3) arrives: 3rd.
            Assert.That(turns.ActiveIndex, Is.EqualTo(2), "A and B are skipped: only C is left.");
            Complete(turns);                                   // C (2) arrives: 4th.
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 0, 1, 3, 2 }));
            Assert.That(Enumerable.Range(0, 4).Select(journey.PlacementOf), Is.EqualTo(new[] { 1, 2, 4, 3 }));
            Assert.That(journey.IsFinished && turns.Phase == TurnPhase.Finished, Is.True, "Only now the match is over.");
            Assert.That(players.Players.Count, Is.EqualTo(4));
        }

        [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)]
        public void EveryPlayerGetsADistinctPlacementAndArrivedPlayersNeverPlayAgain(int count)
        {
            TurnController turns = Turns(count, out _, out BoardJourney journey);
            journey.Restore(Enumerable.Range(0, count).Select(i => 12 + i % 3).ToArray());
            turns.Reset();
            var seenFinishedWhileActive = false;
            for (int step = 0; step < 200 && !journey.IsFinished; step++)
            {
                seenFinishedWhileActive |= journey.IsPlayerFinished(turns.ActiveIndex);
                if (step % 3 == 2) Miss(turns); else Complete(turns);
                Assert.That(journey.IsFinished, Is.EqualTo(turns.Phase == TurnPhase.Finished), "The match ends exactly when everyone arrived.");
            }
            Assert.That(journey.IsFinished, Is.True);
            Assert.That(seenFinishedWhileActive, Is.False, "An arrived player never receives a turn.");
            Assert.That(journey.Arrivals.Count, Is.EqualTo(count));
            Assert.That(journey.Arrivals.Distinct().Count(), Is.EqualTo(count), "Each player appears once.");
            Assert.That(Enumerable.Range(0, count).Select(journey.PlacementOf).OrderBy(p => p), Is.EqualTo(Enumerable.Range(1, count)));
        }

        [Test]
        public void ReachingTheArrivalWithAForwardCardAlsoRecordsThePlacement()
        {
            TurnController turns = Turns(3, out _, out BoardJourney journey);
            journey.Restore(new[] { 14, 6, 15 });
            turns.Reset();
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 2 }), "Already on the arrival when restored.");
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.ForwardOneHouse, out SpecialCardOutcome outcome) && outcome.Arrived, Is.True);
            Assert.That(journey.PlacementOf(0), Is.EqualTo(2));
            Assert.That(turns.ActiveIndex, Is.EqualTo(1), "The next player who has not arrived.");
            Assert.That(journey.TryAdvance(0), Is.False, "Never counted twice.");
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 2, 0 }));
        }

        [Test]
        public void ASavedOrderIsRestoredAndInvalidOrdersAreRejected()
        {
            var journey = new BoardJourney();
            journey.Configure(4);
            journey.Restore(new[] { 15, 3, 15, 15 });
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 0, 2, 3 }), "Without a saved order: roster order.");
            Assert.That(journey.TryRestoreArrivals(new[] { 3, 0, 2 }), Is.True);
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 3, 0, 2 }));
            Assert.That(journey.TryRestoreArrivals(new[] { 1 }), Is.False, "Player 2 is not on the arrival.");
            Assert.That(journey.TryRestoreArrivals(new[] { 3, 3 }), Is.False, "No duplicates.");
            Assert.That(journey.TryRestoreArrivals(new[] { 9 }), Is.False);
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 3, 0, 2 }), "A rejected order changes nothing.");
            Assert.That(journey.TryRestoreArrivals(new[] { 2 }), Is.True, "A partial order: the others keep their places after it.");
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 2, 3, 0 }));
            journey.Restore(new[] { 15, 3, 15, 15 });
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 2, 3, 0 }), "Restoring the same houses keeps the order.");
            journey.Configure(4);
            Assert.That(journey.Arrivals, Is.Empty, "A new match starts without placements.");
        }

        [Test]
        public void TheSaveOnlyAcceptsArrivalOrdersOfArrivedPlayers()
        {
            PlayerSetup.TryCreate(3, null, out var roster, out _);
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 0, roster, new[] { 15, 9, 15 }, 1);
            data.arrivalOrder = new List<string> { roster[2].Id, roster[0].Id };
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            data.arrivalOrder = new List<string>();
            Assert.That(SaveManager.TryValidate(data, out error), Is.True, "Optional: older saves have none.");
            data.arrivalOrder = new List<string> { roster[1].Id };
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "Player 2 has not arrived.");
            data.arrivalOrder = new List<string> { roster[0].Id, roster[0].Id };
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "No duplicates.");
            data.arrivalOrder = new List<string> { "someone-else" };
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "Only players of the save.");
            SaveData start = SaveData.CreateLevelStart("memory", 0, 0, roster);
            start.arrivalOrder = new List<string> { roster[0].Id };
            Assert.That(SaveManager.TryValidate(start, out _), Is.False, "Only a board checkpoint has arrivals.");
        }

        [Test]
        public void OrdinalsAvoidTheMissingGlyph()
        {
            Assert.That(GameplayUI.PlacementText(1), Is.EqualTo("1<sup>o</sup> lugar"));
            Assert.That(GameplayUI.Ordinal(6), Does.Not.Contain("º"), "The gameplay fonts have no º glyph.");
        }

        // ---------- match flow (GameManager) ----------

        [Test]
        public void SoloEndsTheMatchWhenThePlayerArrives()
        {
            GameManager game = StartedGame(1);
            Assert.That(game.TryRestoreBoard(new[] { 14 }, 0, game.SpecialCards.Events, out string error), Is.True, error);
            Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
            Assert.That(game.Ranking.Select(player => player.Id), Is.EqualTo(new[] { game.Players.Players[0].Id }));
            Assert.That(game.PlacementOf(game.Players.Players[0].Id), Is.EqualTo(1));
        }

        [TestCase(2)] [TestCase(4)] [TestCase(6)]
        public void TheMatchEndsOnlyWithTheLastArrivalAndTheRankingFollowsTheArrivals(int count)
        {
            GameManager game = StartedGame(count);
            Assert.That(game.TryRestoreBoard(Enumerable.Repeat(14, count).ToArray(), count - 1, game.SpecialCards.Events, out string error), Is.True, error);
            var expected = new List<string>();
            for (int arrival = 0; arrival < count; arrival++)
            {
                string mover = game.Turns.ActivePlayer.Id;
                Assert.That(expected, Does.Not.Contain(mover), "Arrived players never play again.");
                Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
                expected.Add(mover);
                Assert.That(game.PlacementOf(mover), Is.EqualTo(arrival + 1));
                Assert.That(game.Ranking.Select(player => player.Id), Is.EqualTo(expected));
                Assert.That(game.StateMachine.CurrentState, Is.EqualTo(arrival == count - 1 ? GameState.Finished : GameState.Playing),
                    "The match goes on until the last player arrives.");
            }
            Assert.That(game.ArrivalOrderIds, Is.EqualTo(expected));
            Assert.That(expected.First(), Is.EqualTo(game.Players.Players[count - 1].Id), "The player who started the turn arrived first.");
        }

        [Test]
        public void ContinuingRestoresTheSavedPlacements()
        {
            GameManager game = StartedGame(3);
            string[] ids = game.Players.Players.Select(player => player.Id).ToArray();
            Assert.That(game.TryRestoreBoard(new[] { 15, 7, 15 }, 1, game.SpecialCards.Events, out string error), Is.True, error);
            Assert.That(game.TryRestoreArrivalOrder(new[] { ids[2], ids[0] }), Is.True);
            Assert.That(game.Ranking.Select(player => player.Id), Is.EqualTo(new[] { ids[2], ids[0] }));
            Assert.That(game.TryRestoreArrivalOrder(new[] { ids[1] }), Is.False, "Not on the arrival.");
            Assert.That(game.TryRestoreArrivalOrder(new[] { "someone-else" }), Is.False);
            Assert.That(game.TryRestoreArrivalOrder(new string[0]), Is.True, "An older save without order keeps the derived one.");
            Assert.That(game.Turns.ActiveIndex, Is.EqualTo(1), "Only the player still on the way plays.");
            Assert.That(game.Turns.TryBeginChallenge() && game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Ranking.Select(player => player.Id), Is.EqualTo(new[] { ids[2], ids[0] }), "House 8: not arrived yet.");
        }

        // ---------- helpers ----------

        /// <summary>The active player completes challenges (keeping the turn) until they reach the arrival.</summary>
        private static void Complete(TurnController turns)
        {
            int player = turns.ActiveIndex;
            Assert.That(turns.TryBeginChallenge() && turns.TryCompleteChallenge(out _) && turns.TryCommitAdvance(), Is.True);
            while (turns.Phase == TurnPhase.Idle && turns.ActiveIndex == player && turns.ActiveHouse < BoardJourney.HouseCount)
                Assert.That(turns.TryBeginChallenge() && turns.TryCompleteChallenge(out _) && turns.TryCommitAdvance(), Is.True);
        }

        private static void Miss(TurnController turns) => Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True);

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

        private GameManager StartedGame(int count)
        {
            GameManager game = Track(new GameObject("Ranking game")).AddComponent<GameManager>();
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
    }
}
