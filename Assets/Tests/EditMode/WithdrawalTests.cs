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
    /// "Desistir": the active player leaves for good. With others still racing the match goes on without them; a
    /// withdrawal that leaves a single player in the race classifies that player at once (1st when nobody had arrived:
    /// the last one standing wins); a solo withdrawal simply ends the match.
    /// </summary>
    public sealed class WithdrawalTests : TestAssets
    {
        // ---------- rules (pure) ----------

        [Test]
        public void WithTwoPlayersTheOtherOneWinsAtOnce()
        {
            TurnController turns = Turns(2, out _, out BoardJourney journey);
            Assert.That(turns.TryBeginChallenge(), Is.True, "Withdrawing during the player's own challenge.");
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome outcome), Is.True);
            Assert.That(outcome.PlayerIndex, Is.Zero);
            Assert.That(outcome.EndsMatch, Is.True);
            Assert.That(outcome.LastStandingIndex, Is.EqualTo(1));
            Assert.That(journey.PlacementOf(1), Is.EqualTo(1), "The last player left is the winner.");
            Assert.That(journey.PlacementOf(0), Is.Zero, "Who withdrew gets no placement.");
            Assert.That(journey.IsFinished && turns.Phase == TurnPhase.Finished, Is.True);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 1, 1 }), "Nobody moves.");
            Assert.That(turns.TryBeginChallenge(), Is.False, "No more turns.");
        }

        [TestCase(3)] [TestCase(4)] [TestCase(6)]
        public void WithMorePlayersTheMatchGoesOnWithoutTheWithdrawnPlayer(int count)
        {
            TurnController turns = Turns(count, out _, out BoardJourney journey);
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome outcome) && !outcome.EndsMatch, Is.True);
            Assert.That(outcome.NextPlayerIndex, Is.EqualTo(1));
            Assert.That(turns.ActiveIndex, Is.EqualTo(1));
            Assert.That(journey.RaceCount, Is.EqualTo(count - 1));
            Assert.That(journey.ParticipantCount, Is.EqualTo(count - 1));
            for (int turn = 0; turn < count * 3; turn++)
            {
                Assert.That(turns.ActiveIndex, Is.Not.Zero, "The withdrawn player never gets the turn again.");
                Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True);
            }
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle), "The match is still running.");
        }

        [Test]
        public void SuccessiveWithdrawalsUntilOneIsLeftDeclareTheWinner()
        {
            TurnController turns = Turns(4, out _, out BoardJourney journey);
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome first) && !first.EndsMatch, Is.True);
            Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True, "Player 2 misses: player 3 plays.");
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome second) && !second.EndsMatch, Is.True, "Player 3 withdraws.");
            Assert.That(turns.ActiveIndex, Is.EqualTo(3));
            Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True);
            Assert.That(turns.ActiveIndex, Is.EqualTo(1), "Players 1 and 3 are skipped.");
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome last), Is.True, "Player 2 withdraws: only player 4 is left.");
            Assert.That(last.EndsMatch && last.LastStandingIndex == 3, Is.True);
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 3 }));
            Assert.That(journey.Withdrawn, Is.EqualTo(new[] { 0, 2, 1 }), "Withdrawal order is kept.");
            Assert.That(journey.IsFinished, Is.True);
        }

        [Test]
        public void AfterOtherArrivalsTheLastOneLeftTakesTheNextPlacement()
        {
            TurnController turns = Turns(3, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 15, 6, 9 });
            players.TrySetTurn(1);
            turns.Reset();
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome outcome) && outcome.EndsMatch, Is.True);
            Assert.That(outcome.LastStandingIndex, Is.EqualTo(2));
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 0, 2 }), "The player who arrived keeps 1st place; the last one left is 2nd.");
            Assert.That(journey.HouseOf(2), Is.EqualTo(9), "Classified without moving the piece.");
        }

        [Test]
        public void TheLastPlayerOnTheWayCanWithdrawAfterTheOthersArrived()
        {
            TurnController turns = Turns(3, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 15, 15, 9 });
            players.TrySetTurn(2);
            turns.Reset();
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome outcome) && outcome.EndsMatch, Is.True);
            Assert.That(outcome.LastStandingIndex, Is.EqualTo(-1), "Nobody is left to classify.");
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void SoloWithdrawalEndsTheMatchWithoutAWinner()
        {
            TurnController turns = Turns(1, out _, out BoardJourney journey);
            Assert.That(turns.TryWithdraw(out WithdrawalOutcome outcome) && outcome.EndsMatch, Is.True);
            Assert.That(outcome.LastStandingIndex, Is.EqualTo(-1));
            Assert.That(journey.Arrivals, Is.Empty);
            Assert.That(journey.IsFinished, Is.True);
        }

        [Test]
        public void ThePlayerWhoWasNextInLineCanWithdrawOnTheirTurn()
        {
            TurnController turns = Turns(3, out _, out BoardJourney journey);
            Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True, "Player 1 misses: player 2 is up.");
            Assert.That(turns.TryWithdraw(out _), Is.True);
            Assert.That(turns.ActiveIndex, Is.EqualTo(2));
            Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True);
            Assert.That(turns.ActiveIndex, Is.Zero);
            Assert.That(turns.TryBeginChallenge() && turns.TryEndTurn(), Is.True);
            Assert.That(turns.ActiveIndex, Is.EqualTo(2), "Player 2 is skipped from now on.");
        }

        [Test]
        public void NoWithdrawalWhileASolvedChallengeWaitsForItsAdvance()
        {
            TurnController turns = Turns(2, out _, out _);
            Assert.That(turns.TryBeginChallenge() && turns.TryCompleteChallenge(out _), Is.True);
            Assert.That(turns.CanWithdraw, Is.False, "The piece is walking: the advance is committed first.");
            Assert.That(turns.TryWithdraw(out _), Is.False);
            Assert.That(turns.TryCommitAdvance(), Is.True);
            Assert.That(turns.CanWithdraw, Is.True);
        }

        [Test]
        public void SavedWithdrawalsAreRestoredAndValidated()
        {
            var journey = new BoardJourney();
            journey.Configure(4);
            journey.Restore(new[] { 15, 6, 9, 3 });
            Assert.That(journey.TryRestoreWithdrawals(new[] { 0 }, -1), Is.False, "A player on the arrival cannot have withdrawn.");
            Assert.That(journey.TryRestoreWithdrawals(new[] { 1, 1 }, -1), Is.False);
            Assert.That(journey.TryRestoreWithdrawals(new[] { 1 }, 1), Is.False, "The last standing did not withdraw.");
            Assert.That(journey.TryRestoreWithdrawals(new[] { 1, 3 }, 2), Is.True);
            Assert.That(journey.Arrivals, Is.EqualTo(new[] { 0, 2 }));
            Assert.That(journey.IsFinished, Is.True);
            journey.Restore(new[] { 15, 6, 9, 3 });
            Assert.That(journey.Withdrawn, Is.EqualTo(new[] { 1, 3 }), "Restoring the same houses keeps the withdrawals.");
            Assert.That(journey.LastStanding, Is.EqualTo(2));
            journey.Configure(4);
            Assert.That(journey.Withdrawn, Is.Empty, "A new match starts with everyone.");
            Assert.That(journey.LastStanding, Is.EqualTo(-1));
        }

        [Test]
        public void TheSaveDescribesWithdrawalsConsistently()
        {
            PlayerSetup.TryCreate(3, null, out var roster, out _);
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 0, roster, new[] { 4, 6, 9 }, 1);
            data.withdrawnPlayers = new List<string> { roster[0].Id };
            data.RefreshBoardSummary();
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            Assert.That(data.checkpoint, Is.EqualTo("board-round"));
            data.activePlayerIndex = 0;
            data.RefreshBoardSummary();
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "A withdrawn player is never the active one of a running match.");

            // Player 2 withdrew too: player 3 is the last standing and the match is over.
            data.activePlayerIndex = 1;
            data.withdrawnPlayers = new List<string> { roster[0].Id, roster[1].Id };
            data.lastStanding = roster[2].Id;
            data.arrivalOrder = new List<string> { roster[2].Id };
            data.RefreshBoardSummary();
            Assert.That(data.checkpoint, Is.EqualTo("board-finished"));
            Assert.That(SaveManager.TryValidate(data, out error), Is.True, error);
            data.arrivalOrder = new List<string>();
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "The last standing is placed.");
            data.arrivalOrder = new List<string> { roster[2].Id };
            data.withdrawnPlayers = new List<string> { roster[0].Id };
            data.RefreshBoardSummary();
            Assert.That(SaveManager.TryValidate(data, out _), Is.False, "A last standing needs everyone else out of the race.");
            data.withdrawnPlayers = new List<string> { roster[0].Id, "someone-else" };
            Assert.That(SaveManager.TryValidate(data, out _), Is.False);
        }

        // ---------- match flow (GameManager) ----------

        [Test]
        public void WithdrawingFromThePauseResumesAndEndsTheMatchWhenOneIsLeft()
        {
            GameManager game = StartedGame(2);
            string[] ids = game.Players.Players.Select(player => player.Id).ToArray();
            Assert.That(game.Turns.TryBeginChallenge(), Is.True);
            Assert.That(game.TryPause(), Is.True);
            Assert.That(game.CanWithdrawActivePlayer, Is.True);
            Assert.That(game.TryWithdrawActivePlayer(out WithdrawalOutcome outcome) && outcome.EndsMatch, Is.True);
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
            Assert.That(game.LastStandingPlayer.Id, Is.EqualTo(ids[1]));
            Assert.That(game.Ranking.Select(player => player.Id), Is.EqualTo(new[] { ids[1] }));
            Assert.That(game.WithdrawnPlayers.Select(player => player.Id), Is.EqualTo(new[] { ids[0] }));
            Assert.That(game.TryWithdrawActivePlayer(out _), Is.False, "Nothing to withdraw from a finished match.");
        }

        [Test]
        public void TheWithdrawnPlayersChallengeIsDroppedAndTheOthersGoOn()
        {
            GameManager game = StartedGame(3);
            string[] ids = game.Players.Players.Select(player => player.Id).ToArray();
            var record = new SavedChallenge { player = ids[0], house = 1, pairs = 4 };
            for (int pair = 0; pair < 4; pair++)
                for (int copy = 1; copy <= 2; copy++)
                    record.slots.Add(new SavedChallengeSlot { kind = "Normal", card = "image" + pair + "#" + copy, done = pair == 0 });
            record.slots.Add(new SavedChallengeSlot { kind = "Empty" });
            record.slots.Add(new SavedChallengeSlot { kind = "Empty" });
            Assert.That(game.StoreChallengeState(record), Is.True);
            Assert.That(game.Turns.TryBeginChallenge(1), Is.True);
            Assert.That(game.TryWithdrawActivePlayer(out WithdrawalOutcome outcome) && !outcome.EndsMatch, Is.True);
            Assert.That(game.TryGetChallengeState(ids[0], out _), Is.False);
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Playing));
            Assert.That(game.Turns.ActivePlayer.Id, Is.EqualTo(ids[1]));
            Assert.That(game.IsWithdrawn(ids[0]), Is.True);
            Assert.That(game.TryRestoreStandings(new string[0], new[] { ids[0] }, null), Is.True, "Restoring the same standings is fine.");
            Assert.That(game.TryRestoreStandings(new string[0], new[] { "someone-else" }, null), Is.False);
        }

        // ---------- helpers ----------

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
            GameManager game = Track(new GameObject("Withdrawal game")).AddComponent<GameManager>();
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
