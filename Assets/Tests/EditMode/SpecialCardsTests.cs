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
    public sealed class SpecialCardsTests : TestAssets
    {
        // ---------- distribution ----------

        [TestCase(false)] [TestCase(true)]
        public void DistributionRespectsCountHousesGapAndRepetition(bool solo)
        {
            var settings = new SpecialCardSettings();
            for (int seed = 0; seed < 2000; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(settings, solo, new System.Random(seed));
                int[] houses = plan.Events.Select(item => item.House).ToArray();
                Assert.That(plan.Count, Is.InRange(3, 4), "3 to 4 special houses per match.");
                Assert.That(houses, Is.All.InRange(3, 14), "Houses 1, 2 and 15 are protected.");
                Assert.That(houses.Distinct().Count(), Is.EqualTo(houses.Length), "At most one card per house.");
                for (int i = 1; i < houses.Length; i++)
                    Assert.That(houses[i] - houses[i - 1], Is.GreaterThanOrEqualTo(2), "No special cards on consecutive houses.");
                Assert.That(plan.Events.All(item => !item.Consumed), Is.True);
                Assert.That(plan.Events.All(item => SpecialCardSettings.AllTypes.Contains(item.Type)), Is.True);
                if (solo) Assert.That(plan.Events.Any(item => item.Type == SpecialCardType.SkipTurn), Is.False, "Never 'Passar a vez' in solo.");
                Assert.That(plan.Events.GroupBy(item => item.Type).Max(group => group.Count()), Is.LessThanOrEqualTo(2), "No type repeated too often.");
                // Spread over the board: every phase gets a card, none gets more than two.
                int[] perPhase = Enumerable.Range(0, ChallengePhases.Count).Select(phase => houses.Count(house => ChallengePhases.IndexOf(house) == phase)).ToArray();
                Assert.That(perPhase, Is.All.InRange(1, 2), "Special houses are balanced across the three phases (seed " + seed + ").");
            }
        }

        [Test]
        public void EveryPhaseCanHostSpecialCardsAndEveryEligibleHouseIsReached()
        {
            var seenHouses = new HashSet<int>();
            var doubledPhase = new HashSet<int>();
            for (int seed = 0; seed < 3000; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(new SpecialCardSettings(), false, new System.Random(seed));
                foreach (SpecialCardEvent item in plan.Events) seenHouses.Add(item.House);
                for (int phase = 0; phase < ChallengePhases.Count; phase++)
                    if (plan.Events.Count(item => ChallengePhases.IndexOf(item.House) == phase) == 2) doubledPhase.Add(phase);
            }
            Assert.That(seenHouses, Is.EquivalentTo(Enumerable.Range(3, 12)), "Any house from 3 to 14 may host a card; never 1, 2 or 15.");
            Assert.That(doubledPhase, Is.EquivalentTo(new[] { 0, 1, 2 }), "The phase receiving the fourth card varies.");
        }

        [Test]
        public void TheFreeDrawIsStillAvailableWhenBalancingIsTurnedOff()
        {
            var settings = new SpecialCardSettings { balanceAcrossPhases = false };
            for (int seed = 0; seed < 300; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(settings, false, new System.Random(seed));
                Assert.That(plan.Count, Is.InRange(3, 4));
                Assert.That(plan.Events.Select(item => item.House), Is.All.InRange(3, 14));
            }
        }

        [Test]
        public void EveryNewMatchGetsADifferentDistribution()
        {
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 60; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(new SpecialCardSettings(), false, new System.Random(seed));
                seen.Add(string.Join(",", plan.Events));
            }
            Assert.That(seen.Count, Is.GreaterThan(50), "Distributions vary from match to match.");
        }

        [Test]
        public void WeightedDrawMatchesConfiguredProbabilities()
        {
            var settings = new SpecialCardSettings();
            var random = new System.Random(1234);
            const int draws = 200000;
            var multi = new Dictionary<SpecialCardType, int>();
            var solo = new Dictionary<SpecialCardType, int>();
            for (int i = 0; i < draws; i++)
            {
                SpecialCardType a = settings.PickType(random, false);
                SpecialCardType b = settings.PickType(random, true);
                multi[a] = multi.TryGetValue(a, out int countA) ? countA + 1 : 1;
                solo[b] = solo.TryGetValue(b, out int countB) ? countB + 1 : 1;
            }
            foreach (SpecialCardType type in SpecialCardSettings.AllTypes)
                Assert.That(multi[type] / (double)draws, Is.EqualTo(.25).Within(.01), type + " in multiplayer.");
            Assert.That(solo.ContainsKey(SpecialCardType.SkipTurn), Is.False, "Never 'Passar a vez' in solo.");
            Assert.That(solo[SpecialCardType.BackOneHouse] / (double)draws, Is.EqualTo(.34).Within(.01));
            Assert.That(solo[SpecialCardType.ForwardOneHouse] / (double)draws, Is.EqualTo(.33).Within(.01));
            Assert.That(solo[SpecialCardType.Shuffle] / (double)draws, Is.EqualTo(.33).Within(.01), "'Embaralhamento' also exists in solo.");

            // Custom weights still follow their configured probabilities, and zero removes an effect.
            var custom = new SpecialCardSettings { skipTurnWeight = 30f, backWeight = 30f, forwardWeight = 40f, shuffleWeight = 0f };
            int forward = Enumerable.Range(0, draws).Count(_ => custom.PickType(random, false) == SpecialCardType.ForwardOneHouse);
            Assert.That(forward / (double)draws, Is.EqualTo(.40).Within(.01));
            Assert.That(Enumerable.Range(0, 2000).Any(_ => custom.PickType(random, false) == SpecialCardType.Shuffle), Is.False);
        }

        [Test]
        public void ShuffleTakesTheSlotOfASpecialCardNeverAnEleventhCard()
        {
            ChallengeComposition first = ChallengeComposition.ForHouse(4, 4, SpecialCardType.Shuffle);
            Assert.That((first.NormalCount, first.EmptyCount, first.SpecialCount, first.TotalCards), Is.EqualTo((8, 1, 1, 10)));
            Assert.That(ChallengeComposition.ForHouse(8, 6, SpecialCardType.Shuffle).TotalCards, Is.EqualTo(13), "Later phases keep their progression.");
            Assert.That(SpecialCardPlan.TryFromSaved(new List<SavedSpecialCard> { new SavedSpecialCard { house = 6, type = "Shuffle", consumed = true } }, out List<SpecialCardEvent> saved), Is.True, "Saved and restored by name.");
            Assert.That(saved.Single(), Is.EqualTo(new SpecialCardEvent(6, SpecialCardType.Shuffle, true)));
            var plan = new SpecialCardPlan();
            Assert.That(plan.TryRestore(saved), Is.True);
            Assert.That(plan.TryGetPending(6, true, out _), Is.False, "A consumed shuffle never comes back after loading.");
        }

        [Test]
        public void SettingsAreConfigurable()
        {
            var settings = new SpecialCardSettings { minSpecialHouses = 2, maxSpecialHouses = 2, firstEligibleHouse = 5, lastEligibleHouse = 9, skipTurnWeight = 0f, backWeight = 0f, forwardWeight = 1f, shuffleWeight = 0f, maxSameType = 5 };
            var plan = new SpecialCardPlan();
            plan.Generate(settings, false, new System.Random(7));
            Assert.That(plan.Count, Is.EqualTo(2));
            Assert.That(plan.Events.Select(item => item.House), Is.All.InRange(5, 9));
            Assert.That(plan.Events.All(item => item.Type == SpecialCardType.ForwardOneHouse), Is.True);
            settings.maxSpecialHouses = 50; settings.minSpecialHouses = 50;
            plan.Generate(settings, false, new System.Random(7));
            Assert.That(plan.Count, Is.LessThan(5), "Never a card on every eligible house.");
        }

        [Test]
        public void ACardIsConsumedOnceForEveryone()
        {
            var plan = new SpecialCardPlan();
            Assert.That(plan.TryRestore(new[] { new SpecialCardEvent(7, SpecialCardType.ForwardOneHouse), new SpecialCardEvent(10, SpecialCardType.SkipTurn) }), Is.True);
            Assert.That(plan.TryGetPending(7, true, out SpecialCardType type) && type == SpecialCardType.ForwardOneHouse, Is.True);
            Assert.That(plan.TryConsume(7), Is.True);
            Assert.That(plan.TryConsume(7), Is.False, "No second activation.");
            Assert.That(plan.TryGetPending(7, true, out _), Is.False, "The house is a normal challenge from now on.");
            Assert.That(plan.TryGetPending(10, false, out _), Is.False, "'Passar a vez' is hidden when nobody can take the turn.");
            Assert.That(plan.TryGetPending(10, true, out _), Is.True);
            Assert.That(plan.RemainingCount, Is.EqualTo(1));
        }

        [Test]
        public void InvalidDistributionsAreRejected()
        {
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent(15, SpecialCardType.BackOneHouse) }), Is.False, "Never on the arrival.");
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent(0, SpecialCardType.BackOneHouse) }), Is.False);
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent(5, SpecialCardType.BackOneHouse), new SpecialCardEvent(5, SpecialCardType.SkipTurn) }), Is.False);
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent(5, SpecialCardType.None) }), Is.False);
            Assert.That(SpecialCardPlan.TryFromSaved(new List<SavedSpecialCard> { new SavedSpecialCard { house = 5, type = "Teleport" } }, out _), Is.False);
            var plan = new SpecialCardPlan();
            plan.TryRestore(new[] { new SpecialCardEvent(4, SpecialCardType.BackOneHouse) });
            Assert.That(plan.TryRestore(new[] { new SpecialCardEvent(15, SpecialCardType.BackOneHouse) }), Is.False);
            Assert.That(plan.Count, Is.EqualTo(1), "A rejected restore leaves the plan untouched.");
        }

        // ---------- effects on turns ----------

        [Test]
        public void ForwardMovesOnlyTheActivePlayerAndKeepsTheChallengeAndItsReward()
        {
            TurnController turns = Turns(3, out _, out BoardJourney journey);
            journey.Restore(new[] { 5, 5, 2 });
            turns.Reset();
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.ForwardOneHouse, out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.FromHouse, Is.EqualTo(5)); Assert.That(outcome.ToHouse, Is.EqualTo(6));
            Assert.That(outcome.EndsChallenge, Is.False);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 6, 5, 2 }), "Other pieces never move.");
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Challenge), "The challenge goes on.");
            Assert.That(turns.ChallengePairCount, Is.EqualTo(4), "The running challenge keeps its pairs.");
            Assert.That(turns.TryCompleteChallenge(out int destination), Is.True);
            Assert.That(destination, Is.EqualTo(7), "The bonus does not replace the challenge advance.");
            Assert.That(turns.TryCommitAdvance(), Is.True);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 7, 5, 2 }), "Each movement counted exactly once.");
            Assert.That(turns.ActiveIndex, Is.EqualTo(1));
        }

        [Test]
        public void BackEndsTheChallengeWithoutAdvanceAndPassesTheTurn()
        {
            // The example of the specification: players at houses 5, 4 and 6; the first one finds "Volte uma casa!".
            TurnController turns = Turns(3, out _, out BoardJourney journey);
            journey.Restore(new[] { 5, 4, 6 });
            turns.Reset();
            Assert.That(turns.TryBeginChallenge(), Is.True);
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.BackOneHouse, out SpecialCardOutcome outcome), Is.True);
            Assert.That((outcome.FromHouse, outcome.ToHouse), Is.EqualTo((5, 4)));
            Assert.That(outcome.EndsChallenge && !outcome.Arrived, Is.True, "The challenge ends at once.");
            Assert.That(journey.Houses, Is.EqualTo(new[] { 4, 4, 6 }), "Only the active piece goes back.");
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
            Assert.That(outcome.NextPlayerIndex, Is.EqualTo(1));
            Assert.That(turns.ActiveIndex, Is.EqualTo(1), "The turn passes to the second player.");
            Assert.That(turns.TryCompleteChallenge(out _), Is.False, "No advance for the ended challenge.");
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.BackOneHouse, out _), Is.False, "No effect outside a challenge.");
            Assert.That(turns.TryBeginChallenge(), Is.True, "Exactly one new challenge, for the next player.");
            Assert.That(turns.ChallengeHouse, Is.EqualTo(4));
            Assert.That(turns.TryBeginChallenge(), Is.False);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 4, 4, 6 }));
        }

        [Test]
        public void SoloBackOpensANewChallengeAtTheDestinationHouse()
        {
            TurnController turns = Turns(1, out _, out BoardJourney journey);
            journey.Restore(new[] { 7 });
            turns.Reset();
            turns.TryBeginChallenge();
            Assert.That(turns.ChallengePairCount, Is.EqualTo(6));
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.BackOneHouse, out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.EndsChallenge, Is.True);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 6 }));
            Assert.That(turns.ActiveIndex, Is.Zero, "Solo never waits for another player.");
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
            Assert.That(turns.TryBeginChallenge(), Is.True, "Only the challenge cycle restarts, never the match.");
            Assert.That(turns.ChallengeHouse, Is.EqualTo(6), "The new challenge belongs to house 6.");
            Assert.That(turns.TryCompleteChallenge(out int destination) && destination == 7, Is.True, "Solving it advances normally again.");

            // Lower limit: never below house 1, and a "Volte uma casa" card is not offered there.
            journey.Restore(new[] { 1 });
            turns.Reset();
            turns.TryBeginChallenge();
            Assert.That(turns.CanRetreat, Is.False);
            Assert.That(journey.TryRetreat(0), Is.False, "No house below 1.");
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.BackOneHouse, out _), Is.False);
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Challenge), "A rejected card changes nothing.");
            var plan = new SpecialCardPlan();
            plan.TryRestore(new[] { new SpecialCardEvent(1, SpecialCardType.BackOneHouse) });
            Assert.That(plan.TryGetPending(1, true, false, out _), Is.False, "Not shown where going back is impossible.");
            Assert.That(plan.RemainingCount, Is.EqualTo(1), "Not consumed either.");
        }

        [Test]
        public void ShuffleKeepsTheTurnThePiecesAndTheChallenge()
        {
            TurnController turns = Turns(2, out _, out BoardJourney journey);
            journey.Restore(new[] { 4, 9 });
            turns.Reset();
            turns.TryBeginChallenge();
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.Shuffle, out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.EndsChallenge || outcome.MovesPiece || outcome.Arrived, Is.False);
            Assert.That(outcome.NextPlayerIndex, Is.Zero);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 4, 9 }));
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Challenge), "The same challenge goes on.");
            Assert.That(turns.ChallengePairCount, Is.EqualTo(4), "Same number of pairs to win.");
            Assert.That(turns.TryCompleteChallenge(out int destination) && destination == 5, Is.True);

            TurnController solo = Turns(1, out _, out _);
            solo.TryBeginChallenge();
            Assert.That(solo.TryApplySpecialCard(SpecialCardType.Shuffle, out _), Is.True, "Shuffle also works in solo.");
            Assert.That(solo.Phase, Is.EqualTo(TurnPhase.Challenge));
        }

        // ---------- shuffle permutation ----------

        [TestCase(2)] [TestCase(3)] [TestCase(5)] [TestCase(8)] [TestCase(13)] [TestCase(17)]
        public void ShuffleMovesEveryCardOnceAndChangesTheArrangement(int count)
        {
            var random = new System.Random(count);
            for (int run = 0; run < 300; run++)
            {
                // Pairs plus a couple of empty cards, like a challenge half solved.
                var signatures = Enumerable.Range(0, count).Select(i => i >= count - 2 && count > 3 ? "empty" : "pair:" + i / 2).ToList();
                int[] target = CardShuffle.Plan(signatures, random);
                Assert.That(target.OrderBy(i => i), Is.EqualTo(Enumerable.Range(0, count)), "A permutation: no card lost or duplicated.");
                Assert.That(Enumerable.Range(0, count).All(i => target[i] != i), Is.True, "Every card changes place.");
                if (signatures.Distinct().Count() > 1)
                    Assert.That(CardShuffle.ChangesArrangement(signatures, target), Is.True, "The new layout looks different.");
            }
        }

        [Test]
        public void ShuffleHandlesTinyAndUniformGroups()
        {
            Assert.That(CardShuffle.Plan(new string[0], new System.Random(1)), Is.Empty);
            Assert.That(CardShuffle.Plan(new[] { "pair:a" }, new System.Random(1)), Is.EqualTo(new[] { 0 }));
            Assert.That(CardShuffle.Plan(new[] { "pair:a", "pair:a" }, new System.Random(1)), Is.EqualTo(new[] { 1, 0 }), "The last pair still visibly swaps.");
            Assert.That(CardShuffle.Plan(new[] { "pair:a", "pair:a", "empty" }, new System.Random(3)).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void ForwardIntoTheArrivalEndsTheChallengeLikeANormalArrival()
        {
            TurnController turns = Turns(2, out _, out BoardJourney journey);
            journey.Restore(new[] { 14, 9 });
            turns.Reset();
            turns.TryBeginChallenge();
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.ForwardOneHouse, out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.Arrived && outcome.EndsChallenge, Is.True);
            Assert.That(journey.Houses, Is.EqualTo(new[] { 15, 9 }), "Never past house 15.");
            Assert.That(turns.ActiveIndex, Is.EqualTo(1));
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
            Assert.That(turns.TryCompleteChallenge(out _), Is.False, "No extra advance for the ended challenge.");
        }

        [Test]
        public void PassTurnSkipsArrivedPlayersMovesNobodyAndRespectsTheOrder()
        {
            TurnController turns = Turns(4, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 6, 15, 4, 9 });
            players.TrySetTurn(0);
            turns.Reset();
            turns.TryBeginChallenge();
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.SkipTurn, out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.EndsChallenge && !outcome.MovesPiece, Is.True);
            Assert.That(outcome.NextPlayerIndex, Is.EqualTo(2), "Player 2 already arrived and is skipped.");
            Assert.That(journey.Houses, Is.EqualTo(new[] { 6, 15, 4, 9 }), "Nobody moves.");
            Assert.That(turns.Phase, Is.EqualTo(TurnPhase.Idle));
            Assert.That(turns.TryApplySpecialCard(SpecialCardType.SkipTurn, out _), Is.False, "No effect outside a challenge.");
            Assert.That(turns.TryBeginChallenge(), Is.True, "Exactly one new challenge, for the next player.");
            Assert.That(turns.TryBeginChallenge(), Is.False);
        }

        [Test]
        public void PassTurnIsRejectedWhenNobodyElseCanPlay()
        {
            TurnController solo = Turns(1, out _, out _);
            solo.TryBeginChallenge();
            Assert.That(solo.CanSkipTurn, Is.False);
            Assert.That(solo.TryApplySpecialCard(SpecialCardType.SkipTurn, out _), Is.False);
            Assert.That(solo.Phase, Is.EqualTo(TurnPhase.Challenge), "The solo challenge is untouched.");

            TurnController lastOne = Turns(3, out PlayerManager players, out BoardJourney journey);
            journey.Restore(new[] { 15, 8, 15 });
            players.TrySetTurn(1);
            lastOne.Reset();
            lastOne.TryBeginChallenge();
            Assert.That(lastOne.TryApplySpecialCard(SpecialCardType.SkipTurn, out _), Is.False);
        }

        // ---------- GameManager and persistence ----------

        [Test]
        public void GameManagerActivatesTheHouseCardOnceAndSoloNeverPassesTheTurn()
        {
            GameManager game = StartedGame(2);
            Assert.That(game.SpecialCards.Count, Is.InRange(3, 4), "Drawn when the match is prepared.");
            Assert.That(game.TryRestoreBoard(new[] { 7, 7 }, 0, new[] { new SpecialCardEvent(7, SpecialCardType.ForwardOneHouse) }, out string error), Is.True, error);
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.None), "Nothing before the challenge opens.");
            Assert.That(game.TryActivateSpecialCard(out _), Is.False);
            game.Turns.TryBeginChallenge();
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.ForwardOneHouse));
            Assert.That(game.TryActivateSpecialCard(out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.ToHouse, Is.EqualTo(8));
            Assert.That(game.TryActivateSpecialCard(out _), Is.False, "No double activation.");
            Assert.That(game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Scores.Score, Is.EqualTo(60), "Points of the challenge actually played (6 pairs at house 7).");
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 9, 7 }));
            game.Turns.TryBeginChallenge();
            Assert.That(game.Turns.ActiveHouse, Is.EqualTo(7));
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.None), "The other player finds a normal challenge.");

            for (int match = 0; match < 40; match++)
            {
                GameManager solo = StartedGame(1);
                Assert.That(solo.SpecialCards.Events.Any(item => item.Type == SpecialCardType.SkipTurn), Is.False);
            }
        }

        [Test]
        public void SpecialCardsRoundTripThroughTheSaveAndAreNeverRedrawn()
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            var plan = new SpecialCardPlan();
            plan.TryRestore(new[] { new SpecialCardEvent(4, SpecialCardType.SkipTurn), new SpecialCardEvent(9, SpecialCardType.BackOneHouse, true) });
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 0, roster, new[] { 5, 3 }, 1, plan.ToSaved());
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(copy.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(copy.specialCardsPlanned, Is.True);
            Assert.That(SpecialCardPlan.TryFromSaved(copy.specialCards, out List<SpecialCardEvent> restored), Is.True);
            Assert.That(restored, Is.EqualTo(plan.Events));
            copy.specialCards[0].house = 15;
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "A corrupt distribution is reported, not silently used.");

            GameManager game = StartedGame(2);
            Assert.That(game.TryRestoreBoard(new[] { 5, 3 }, 1, restored, out error), Is.True, error);
            Assert.That(game.SpecialCards.Events, Is.EqualTo(plan.Events), "Continue restores, never redraws.");
        }

        [Test]
        public void SavesFromBeforeSpecialCardsAreMigratedNotDiscarded()
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            SaveData v2 = SaveData.CreateBoardCheckpoint("memory", 0, 30, roster, new[] { 6, 4 }, 0);
            v2.version = SaveData.IndividualHousesVersion;
            v2.specialCardsPlanned = false;
            v2.specialCards = null;
            // A version-2 file has no special-card fields at all.
            string json = JsonUtility.ToJson(v2).Replace(",\"specialCardsPlanned\":false", string.Empty).Replace(",\"specialCards\":[]", string.Empty);
            SaveData loaded = JsonUtility.FromJson<SaveData>(json);
            Assert.That(SaveManager.TryValidate(loaded, out string error), Is.True, error);
            loaded.MigrateLegacy();
            Assert.That(loaded.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(loaded.specialCardsPlanned, Is.False, "The distribution is drawn once on continue.");
            Assert.That(loaded.players.Select(player => player.house), Is.EqualTo(new[] { 6, 4 }));
            Assert.That(SaveManager.TryValidate(loaded, out error), Is.True, error);

            GameManager game = StartedGame(2);
            Assert.That(game.TryRestoreBoard(new[] { 6, 4 }, 0, null, out error), Is.True, error);
            Assert.That(game.SpecialCards.Count, Is.InRange(3, 4), "Old progress receives a distribution instead of being dropped.");
        }

        // ---------- grid ----------

        [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(12)] [TestCase(13)] [TestCase(16)] [TestCase(17)]
        public void GridFitsTheAreaKeepsProportionsAndReadableCards(int count)
        {
            var cell = new Vector2(192f, 214f);
            Vector2 area = ChallengePanelLayout.MaxGridArea;
            MemoryGridLayout layout = MemoryGridLayout.Compute(count, cell, 20f, area, ChallengePanelLayout.MaxCardScale);
            Assert.That(layout.Columns * layout.Rows, Is.GreaterThanOrEqualTo(count));
            Assert.That(layout.Size.x, Is.LessThanOrEqualTo(area.x + .01f));
            Assert.That(layout.Size.y, Is.LessThanOrEqualTo(area.y + .01f));
            Assert.That(layout.Scale, Is.InRange(.9f, ChallengePanelLayout.MaxCardScale), "Cards between 90% and 120% of their authored size.");
            if (count <= 10) Assert.That(layout.Scale, Is.EqualTo(ChallengePanelLayout.MaxCardScale), "Few cards are shown big, not tiny in a large panel.");
            if (count == 10) Assert.That((layout.Columns, layout.Rows), Is.EqualTo((5, 2)), "The first phase's 10 cards: 5 columns x 2 rows.");
            Assert.That(layout.ScaledCell.x / layout.ScaledCell.y, Is.EqualTo(cell.x / cell.y).Within(.001f), "Card proportions are kept.");
            Assert.That(layout.Rows, Is.LessThanOrEqualTo(3));
            var rects = Enumerable.Range(0, count).Select(i => new Rect(layout.Position(i) - layout.ScaledCell * .5f, layout.ScaledCell)).ToArray();
            foreach (Rect rect in rects)
            {
                Assert.That(Mathf.Abs(rect.xMin) <= layout.Size.x * .5f + .01f && Mathf.Abs(rect.xMax) <= layout.Size.x * .5f + .01f, Is.True);
                Assert.That(Mathf.Abs(rect.yMin) <= layout.Size.y * .5f + .01f && Mathf.Abs(rect.yMax) <= layout.Size.y * .5f + .01f, Is.True);
            }
            for (int i = 0; i < rects.Length; i++)
                for (int j = i + 1; j < rects.Length; j++)
                    Assert.That(rects[i].Overlaps(rects[j]), Is.False);
            // Every row, including an incomplete last one, is centred.
            foreach (var row in rects.GroupBy(rect => Mathf.Round(rect.center.y)))
                Assert.That(row.Min(rect => rect.xMin) + row.Max(rect => rect.xMax), Is.EqualTo(0f).Within(.01f));
        }

        [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(12)] [TestCase(13)] [TestCase(16)] [TestCase(17)]
        public void ChallengePanelUsesMostOfTheScreenBelowTheHud(int count)
        {
            MemoryGridLayout grid = MemoryGridLayout.Compute(count, new Vector2(192f, 214f), 20f, ChallengePanelLayout.MaxGridArea, ChallengePanelLayout.MaxCardScale);
            ChallengePanelLayout panel = ChallengePanelLayout.For(grid.Size);
            Rect rect = panel.ContentRect;
            Assert.That(grid.Size.x, Is.LessThanOrEqualTo(panel.GridArea.x + .01f), "The grid fits between the side margins.");
            Assert.That(grid.Size.y, Is.LessThanOrEqualTo(panel.GridArea.y + .01f), "The grid fits between header and feedback.");
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(ChallengePanelLayout.HudBottom - ChallengePanelLayout.HudGap + .01f), "Never under the HUD.");
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(-ChallengePanelLayout.ContentHeight * .5f), "Never past the bottom edge.");
            Assert.That(Mathf.Abs(rect.xMin), Is.LessThanOrEqualTo(ChallengePanelLayout.ContentWidth * .5f));
            Assert.That(rect.width / ChallengePanelLayout.ContentWidth, Is.InRange(.74f, .88f));
            Assert.That(rect.height / ChallengePanelLayout.ContentHeight, Is.InRange(.72f, .88f));
            // The grid stays clear of the header (top) and of the feedback strip (bottom).
            float gridTop = panel.GridCenter.y + grid.Size.y * .5f, gridBottom = panel.GridCenter.y - grid.Size.y * .5f;
            Assert.That(gridTop, Is.LessThanOrEqualTo(panel.Top - ChallengePanelLayout.HeaderHeight + .01f));
            Assert.That(gridBottom, Is.GreaterThanOrEqualTo(-panel.Top + ChallengePanelLayout.FooterHeight - .01f));
            Assert.That(grid.Size.x * grid.Size.y / (rect.width * rect.height), Is.GreaterThan(.4f), "The cards are the main content of the panel.");
        }

        [Test]
        public void ChallengesDoubleTheCardsOfEveryTier()
        {
            Assert.That(BoardJourney.PairCountFor(1) * 2, Is.EqualTo(8));
            Assert.That(BoardJourney.PairCountFor(6) * 2, Is.EqualTo(12));
            Assert.That(BoardJourney.PairCountFor(11) * 2, Is.EqualTo(16));
            Assert.That(BoardJourney.MaxPairCount, Is.EqualTo(8));
            CardData[] pool = AssetDatabase.FindAssets("t:CardData", new[] { "Assets/ScriptableObjects/Gameplay" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var pairs = pool.GroupBy(card => card.AssociationId).ToArray();
            Assert.That(pairs.Length, Is.GreaterThanOrEqualTo(BoardJourney.MaxPairCount), "Enough different pairs for 8-pair challenges.");
            Assert.That(pairs.All(pair => pair.Count() == 2), Is.True, "Exactly two copies of each pair.");
        }

        // ---------- helpers ----------

        private GameManager StartedGame(int count)
        {
            GameManager game = Track(new GameObject("Special game")).AddComponent<GameManager>();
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
    }
}
