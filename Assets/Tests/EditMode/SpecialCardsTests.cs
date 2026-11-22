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

        private static string[] Ids(int count) => Enumerable.Range(1, count).Select(i => "player-" + i).ToArray();

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(6)]
        public void EveryPlayerGetsThreeSpecialHousesInEachPhase(int players)
        {
            bool solo = players == 1;
            string[] ids = Ids(players);
            var settings = new SpecialCardSettings();
            for (int seed = 0; seed < 600; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(settings, ids, solo, new System.Random(seed));
                Assert.That(plan.Count, Is.EqualTo(9 * players), "9 opportunities per player.");
                Assert.That(plan.Players, Is.EqualTo(ids), "One individual distribution per player, no shared list.");
                foreach (string id in ids)
                {
                    IReadOnlyList<SpecialCardEvent> own = plan.EventsOf(id);
                    int[] houses = own.Select(item => item.House).ToArray();
                    Assert.That(houses.Distinct().Count(), Is.EqualTo(9), "At most one card per house for a player.");
                    Assert.That(houses, Is.All.InRange(2, 14), "Houses 1 and 15 are protected.");
                    for (int phase = 0; phase < ChallengePhases.Count; phase++)
                    {
                        SpecialCardEvent[] inPhase = own.Where(item => ChallengePhases.IndexOf(item.House) == phase).ToArray();
                        Assert.That(inPhase.Length, Is.EqualTo(3), $"Exactly 3 special houses in phase {phase + 1} (seed {seed}).");
                        Assert.That(inPhase.GroupBy(item => item.Type).Max(group => group.Count()), Is.LessThanOrEqualTo(2), "Some variety inside a phase.");
                    }
                    Assert.That(own.All(item => item.State == SpecialCardState.Pending), Is.True);
                    Assert.That(own.All(item => SpecialCardSettings.AllTypes.Contains(item.Type)), Is.True);
                    if (solo) Assert.That(own.Any(item => item.Type == SpecialCardType.SkipTurn), Is.False, "Never 'Passar a vez' in solo.");
                }
                // Coincidences are allowed, identical distributions are avoided (there are 160 possible house sets).
                var sets = ids.Select(id => string.Join(",", plan.EventsOf(id).Select(item => item.House))).ToArray();
                Assert.That(sets.Distinct().Count(), Is.EqualTo(players), "No two players get exactly the same houses.");
            }
        }

        [Test]
        public void EveryEligibleHouseCanBeDrawnAndPlayersDifferFromEachOther()
        {
            var seenHouses = new HashSet<int>();
            int sharedHouse = 0, differentTypeOnSharedHouse = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(new SpecialCardSettings(), Ids(2), false, new System.Random(seed));
                foreach (SpecialCardEvent item in plan.Events) seenHouses.Add(item.House);
                foreach (SpecialCardEvent mine in plan.EventsOf("player-1"))
                {
                    SpecialCardEvent other = plan.EventsOf("player-2").FirstOrDefault(item => item.House == mine.House);
                    if (other.PlayerId == null) continue;
                    sharedHouse++;
                    if (other.Type != mine.Type) differentTypeOnSharedHouse++;
                }
            }
            Assert.That(seenHouses, Is.EquivalentTo(Enumerable.Range(2, 13)), "Any house from 2 to 14 may host a card; never 1 or 15.");
            Assert.That(sharedHouse, Is.GreaterThan(0), "Two players may have a card on the same house.");
            Assert.That(differentTypeOnSharedHouse, Is.GreaterThan(0), "The same house can hide different effects for different players.");
        }

        [Test]
        public void EveryNewMatchGetsADifferentDistribution()
        {
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 60; seed++)
            {
                var plan = new SpecialCardPlan();
                plan.Generate(new SpecialCardSettings(), Ids(2), false, new System.Random(seed));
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
            Assert.That(ChallengeComposition.ForHouse(8, 6, SpecialCardType.Shuffle, GameDifficulty.Medium).TotalCards, Is.EqualTo(14), "Médio, phase 2: 6 pairs + 1 empty + the card.");
            Assert.That(ChallengeComposition.ForHouse(8, 6, SpecialCardType.Shuffle, GameDifficulty.Classic).TotalCards, Is.EqualTo(13), "Older saves keep their progression.");
            Assert.That(ChallengeComposition.ForHouse(13, 11, SpecialCardType.Shuffle, GameDifficulty.Hard).TotalCards, Is.EqualTo(24), "Never a 25th card.");
            Assert.That(SpecialCardPlan.TryFromSaved(new List<SavedSpecialCard> { new SavedSpecialCard { player = "p1", house = 6, type = "Shuffle", state = "Activated", consumed = true } }, out List<SpecialCardEvent> saved), Is.True, "Saved and restored by name.");
            Assert.That(saved.Single(), Is.EqualTo(new SpecialCardEvent("p1", 6, SpecialCardType.Shuffle, SpecialCardState.Activated)));
            var plan = new SpecialCardPlan();
            Assert.That(plan.TryRestore(saved), Is.True);
            Assert.That(plan.TryGetPending("p1", 6, out _), Is.False, "A consumed shuffle never comes back after loading.");
        }

        [Test]
        public void SettingsAreConfigurable()
        {
            var settings = new SpecialCardSettings { housesPerPhase = 2, firstEligibleHouse = 5, lastEligibleHouse = 9, skipTurnWeight = 0f, backWeight = 0f, forwardWeight = 1f, shuffleWeight = 0f, maxSameType = 5 };
            var plan = new SpecialCardPlan();
            plan.Generate(settings, Ids(1), false, new System.Random(7));
            // Phase 1 offers only house 5 (one house always stays normal), phase 2 offers 6-9.
            Assert.That(plan.Count, Is.EqualTo(2));
            Assert.That(plan.Events.Select(item => item.House), Is.All.InRange(6, 9));
            Assert.That(plan.Events.All(item => item.Type == SpecialCardType.ForwardOneHouse), Is.True);
            settings.housesPerPhase = 50;
            plan.Generate(settings, Ids(1), false, new System.Random(7));
            Assert.That(plan.Count, Is.EqualTo(3), "Never a card on every eligible house of a phase.");
        }

        [Test]
        public void ACardIsConsumedOnlyForItsOwner()
        {
            var plan = new SpecialCardPlan();
            Assert.That(plan.TryRestore(new[]
            {
                new SpecialCardEvent("p1", 4, SpecialCardType.ForwardOneHouse), new SpecialCardEvent("p2", 4, SpecialCardType.Shuffle),
                new SpecialCardEvent("p1", 10, SpecialCardType.SkipTurn)
            }), Is.True, "Two players may own a card on the same house.");
            Assert.That(plan.TryGetPending("p1", 4, out SpecialCardType type) && type == SpecialCardType.ForwardOneHouse, Is.True);
            Assert.That(plan.TryGetPending("p2", 4, out type) && type == SpecialCardType.Shuffle, Is.True, "Same house, a different effect for another player.");
            Assert.That(plan.TryGetPending("p3", 4, out _), Is.False, "A player without a card there sees a normal challenge.");
            Assert.That(plan.TryConsume("p1", 4), Is.True);
            Assert.That(plan.TryConsume("p1", 4), Is.False, "No second activation.");
            Assert.That(plan.TryGetPending("p1", 4, out _), Is.False, "The house is a normal challenge for this player from now on.");
            Assert.That(plan.TryGetPending("p2", 4, out _), Is.True, "The other player's card on the same house is untouched.");
            Assert.That(plan.StateOf("p1", 4), Is.EqualTo(SpecialCardState.Activated));
            Assert.That(plan.TryGetPending("p1", 10, false, true, out _), Is.False, "'Passar a vez' is hidden when nobody can take the turn.");
            Assert.That(plan.TryGetPending("p1", 10, true, true, out _), Is.True);
            Assert.That(plan.RemainingCount, Is.EqualTo(2));
        }

        [Test]
        public void AHiddenCardLeftBehindExpiresWithoutEffect()
        {
            var plan = new SpecialCardPlan();
            plan.TryRestore(new[] { new SpecialCardEvent("p1", 5, SpecialCardType.BackOneHouse), new SpecialCardEvent("p2", 5, SpecialCardType.BackOneHouse) });
            Assert.That(plan.TryExpire("p1", 5), Is.True, "Pairs found without revealing it: the opportunity closes.");
            Assert.That(plan.StateOf("p1", 5), Is.EqualTo(SpecialCardState.Expired), "Told apart from an activated card.");
            Assert.That(plan.TryGetPending("p1", 5, out _), Is.False, "Never shown again at that house.");
            Assert.That(plan.TryConsume("p1", 5), Is.False, "An expired card can no longer be activated.");
            Assert.That(plan.TryGetPending("p2", 5, out _), Is.True, "Only that player's opportunity closed.");
            plan.TryConsume("p2", 5);
            Assert.That(plan.TryExpire("p2", 5), Is.False, "An activated card stays activated.");
            Assert.That(plan.StateOf("p2", 5), Is.EqualTo(SpecialCardState.Activated));

            plan.Generate(new SpecialCardSettings(), new[] { "a", "b" }, false, new System.Random(3));
            Assert.That(plan.ExpireBehind("a", 7), Is.EqualTo(plan.EventsOf("a").Count(item => item.House < 7)));
            Assert.That(plan.EventsOf("a").Where(item => item.House < 7).All(item => item.Expired), Is.True, "Houses already passed are closed.");
            Assert.That(plan.EventsOf("a").Where(item => item.House >= 7).All(item => item.State == SpecialCardState.Pending), Is.True);
            Assert.That(plan.EventsOf("b").All(item => item.State == SpecialCardState.Pending), Is.True, "Other players are untouched.");
        }

        [Test]
        public void InvalidDistributionsAreRejected()
        {
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent("p1", 15, SpecialCardType.BackOneHouse) }), Is.False, "Never on the arrival.");
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent("p1", 0, SpecialCardType.BackOneHouse) }), Is.False);
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent("p1", 5, SpecialCardType.BackOneHouse), new SpecialCardEvent("p1", 5, SpecialCardType.SkipTurn) }), Is.False, "One card per player and house.");
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent("p1", 5, SpecialCardType.BackOneHouse), new SpecialCardEvent("p2", 5, SpecialCardType.SkipTurn) }), Is.True);
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent("p1", 5, SpecialCardType.None) }), Is.False);
            Assert.That(SpecialCardPlan.IsValid(new[] { new SpecialCardEvent(null, 5, SpecialCardType.Shuffle) }), Is.False, "Every card belongs to a player.");
            Assert.That(SpecialCardPlan.TryFromSaved(new List<SavedSpecialCard> { new SavedSpecialCard { player = "p1", house = 5, type = "Teleport" } }, out _), Is.False);
            Assert.That(SpecialCardPlan.TryFromSaved(new List<SavedSpecialCard> { new SavedSpecialCard { player = "p1", house = 5, type = "Shuffle", state = "Lost" } }, out _), Is.False);
            var plan = new SpecialCardPlan();
            plan.TryRestore(new[] { new SpecialCardEvent("p1", 4, SpecialCardType.BackOneHouse) });
            Assert.That(plan.TryRestore(new[] { new SpecialCardEvent("p1", 15, SpecialCardType.BackOneHouse) }), Is.False);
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
            Assert.That(turns.ActiveIndex, Is.Zero, "Completing the challenge keeps the turn.");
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
            plan.TryRestore(new[] { new SpecialCardEvent("p1", 1, SpecialCardType.BackOneHouse) });
            Assert.That(plan.TryGetPending("p1", 1, true, false, out _), Is.False, "Not shown where going back is impossible.");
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
        public void GameManagerShowsAndConsumesOnlyTheActivePlayersOwnCard()
        {
            GameManager game = StartedGame(2);
            string first = game.Players.Players[0].Id, second = game.Players.Players[1].Id;
            Assert.That(game.SpecialCards.Count, Is.EqualTo(18), "Drawn per player when the match is prepared: 9 each.");
            Assert.That(game.SpecialCards.EventsOf(first).Count, Is.EqualTo(9));
            Assert.That(game.SpecialCards.EventsOf(second).Count, Is.EqualTo(9));
            // Both players have a card on house 7, with different effects.
            Assert.That(game.TryRestoreBoard(new[] { 7, 7 }, 0, new[]
            {
                new SpecialCardEvent(first, 7, SpecialCardType.ForwardOneHouse), new SpecialCardEvent(second, 7, SpecialCardType.Shuffle)
            }, out string error), Is.True, error);
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.None), "Nothing before the challenge opens.");
            Assert.That(game.TryActivateSpecialCard(out _), Is.False);
            game.Turns.TryBeginChallenge();
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.ForwardOneHouse), "The active player's own card.");
            Assert.That(game.TryActivateSpecialCard(out SpecialCardOutcome outcome), Is.True);
            Assert.That(outcome.ToHouse, Is.EqualTo(8));
            Assert.That(game.TryActivateSpecialCard(out _), Is.False, "No double activation.");
            Assert.That(game.SpecialCards.StateOf(first, 7), Is.EqualTo(SpecialCardState.Activated));
            Assert.That(game.SpecialCards.StateOf(second, 7), Is.EqualTo(SpecialCardState.Pending), "The other player's card on house 7 is untouched.");
            Assert.That(game.Turns.TryCompleteChallenge(out _) && game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Scores.Score, Is.EqualTo(60), "Points of the challenge actually played (6 pairs at house 7).");
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 9, 7 }));
            Assert.That(game.SpecialCards.StateOf(first, 7), Is.EqualTo(SpecialCardState.Activated), "Completing never turns an activated card into an expired one.");
            // The first player keeps the turn after completing; a miss then hands it to the second player.
            Assert.That(game.Turns.ActiveIndex, Is.Zero);
            Assert.That(game.Turns.TryBeginChallenge() && game.TryEndTurn(), Is.True);
            game.Turns.TryBeginChallenge();
            Assert.That(game.Turns.ActiveHouse, Is.EqualTo(7));
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.Shuffle), "The second player still finds their own card on house 7.");

            for (int match = 0; match < 40; match++)
            {
                GameManager solo = StartedGame(1);
                Assert.That(solo.SpecialCards.Count, Is.EqualTo(9));
                Assert.That(solo.SpecialCards.Events.Any(item => item.Type == SpecialCardType.SkipTurn), Is.False);
            }
        }

        [Test]
        public void CompletingThePairsWithTheCardHiddenAppliesNothingAndClosesTheOpportunity()
        {
            GameManager game = StartedGame(2);
            string first = game.Players.Players[0].Id, second = game.Players.Players[1].Id;
            Assert.That(game.TryRestoreBoard(new[] { 4, 4 }, 0, new[]
            {
                new SpecialCardEvent(first, 4, SpecialCardType.BackOneHouse), new SpecialCardEvent(second, 4, SpecialCardType.BackOneHouse)
            }, out string error), Is.True, error);
            game.Turns.TryBeginChallenge();
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.BackOneHouse), "The card hides among the pairs.");
            // The player finds every pair and never reveals it: the challenge completes normally.
            Assert.That(game.Turns.TryCompleteChallenge(out int destination) && destination == 5, Is.True, "No card needs to be revealed to finish.");
            Assert.That(game.TryCompleteBoardChallenge(), Is.True);
            Assert.That(game.Journey.Houses, Is.EqualTo(new[] { 5, 4 }), "The normal advance; the hidden 'Volte uma casa' had no effect.");
            Assert.That(game.Scores.Score, Is.EqualTo(40), "The normal reward for the 4 pairs.");
            Assert.That(game.SpecialCards.StateOf(first, 4), Is.EqualTo(SpecialCardState.Expired), "Closed without activation.");
            Assert.That(game.SpecialCards.StateOf(second, 4), Is.EqualTo(SpecialCardState.Pending), "Only that player's opportunity closed.");
            Assert.That(game.Turns.TryBeginChallenge() && game.TryEndTurn(), Is.True, "The first player keeps the turn until a miss.");
            game.Turns.TryBeginChallenge();
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.BackOneHouse), "The second player still has their card there.");

            // Back at house 4 later (e.g. after going back), the expired card does not come back.
            Assert.That(game.TryRestoreBoard(new[] { 4, 4 }, 0, game.SpecialCards.Events, out error), Is.True, error);
            game.Turns.TryBeginChallenge();
            Assert.That(game.PendingSpecialCard, Is.EqualTo(SpecialCardType.None));
        }

        [Test]
        public void IndividualSpecialCardsRoundTripThroughTheSaveAndAreNeverRedrawn()
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            var plan = new SpecialCardPlan();
            plan.TryRestore(new[]
            {
                new SpecialCardEvent(roster[0].Id, 4, SpecialCardType.SkipTurn), new SpecialCardEvent(roster[1].Id, 4, SpecialCardType.Shuffle, SpecialCardState.Activated),
                new SpecialCardEvent(roster[0].Id, 9, SpecialCardType.BackOneHouse, SpecialCardState.Expired)
            });
            SaveData data = SaveData.CreateBoardCheckpoint("memory", 0, 0, roster, new[] { 5, 3 }, 1, plan.ToSaved());
            Assert.That(SaveManager.TryValidate(data, out string error), Is.True, error);
            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.That(copy.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(copy.specialCardsPlanned, Is.True);
            Assert.That(copy.specialCards.Select(card => card.player), Is.EqualTo(new[] { roster[0].Id, roster[1].Id, roster[0].Id }), "Saved per player.");
            Assert.That(copy.specialCards.Select(card => card.state), Is.EqualTo(new[] { "Pending", "Activated", "Expired" }), "Activated and expired are told apart.");
            Assert.That(SpecialCardPlan.TryFromSaved(copy.specialCards, out List<SpecialCardEvent> restored), Is.True);
            Assert.That(restored, Is.EqualTo(plan.Events));
            copy.specialCards[0].house = 15;
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "A corrupt distribution is reported, not silently used.");
            copy.specialCards[0].house = 4;
            copy.specialCards[0].player = "someone-else";
            Assert.That(SaveManager.TryValidate(copy, out _), Is.False, "Cards must belong to players of the save.");

            GameManager game = StartedGame(2);
            Assert.That(game.TryRestoreBoard(new[] { 5, 3 }, 1, restored, out error), Is.False, "Cards of another roster are rejected.");
            var ours = restored.Select((item, i) => new SpecialCardEvent(game.Players.Players[i == 1 ? 1 : 0].Id, item.House, item.Type, item.State)).ToList();
            Assert.That(game.TryRestoreBoard(new[] { 5, 3 }, 1, ours, out error), Is.True, error);
            Assert.That(game.SpecialCards.Events, Is.EqualTo(ours), "Continue restores, never redraws.");
        }

        [TestCase(SaveData.IndividualHousesVersion)] [TestCase(SaveData.SharedSpecialCardsVersion)]
        public void OlderSavesReceiveIndividualCardsWithoutReopeningPastHouses(int version)
        {
            PlayerSetup.TryCreate(2, null, out var roster, out _);
            SaveData old = SaveData.CreateBoardCheckpoint("memory", 0, 30, roster, new[] { 6, 4 }, 0);
            old.version = version;
            string json;
            if (version == SaveData.IndividualHousesVersion)
            {
                old.specialCardsPlanned = false;
                old.specialCards = null;
                // A version-2 file has no special-card fields at all.
                json = JsonUtility.ToJson(old).Replace(",\"specialCardsPlanned\":false", string.Empty).Replace(",\"specialCards\":[]", string.Empty);
            }
            else
            {
                // A version-3 file has one shared list (no player, no state).
                old.specialCards = new List<SavedSpecialCard> { new SavedSpecialCard { house = 8, type = "SkipTurn" }, new SavedSpecialCard { house = 12, type = "BackOneHouse", consumed = true } };
                json = JsonUtility.ToJson(old);
            }
            SaveData loaded = JsonUtility.FromJson<SaveData>(json);
            Assert.That(SaveManager.TryValidate(loaded, out string error), Is.True, error);
            loaded.MigrateLegacy();
            Assert.That(loaded.version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(loaded.specialCardsPlanned, Is.False, "The individual distribution is drawn once on continue.");
            Assert.That(loaded.specialCards, Is.Empty, "The shared list is not carried over.");
            Assert.That(loaded.players.Select(player => player.house), Is.EqualTo(new[] { 6, 4 }), "Progress is kept.");
            Assert.That(loaded.cooperativeScore, Is.EqualTo(30));
            Assert.That(SaveManager.TryValidate(loaded, out error), Is.True, error);

            GameManager game = StartedGame(2);
            Assert.That(game.TryRestoreBoard(new[] { 6, 4 }, 0, null, out error), Is.True, error);
            string first = game.Players.Players[0].Id, second = game.Players.Players[1].Id;
            Assert.That(game.SpecialCards.EventsOf(first).Count, Is.EqualTo(9), "Old progress receives an individual distribution.");
            Assert.That(game.SpecialCards.EventsOf(first).Where(item => item.House < 6).All(item => item.Expired), Is.True, "Houses already passed are closed.");
            Assert.That(game.SpecialCards.EventsOf(first).Where(item => item.House >= 6).All(item => !item.Consumed), Is.True);
            Assert.That(game.SpecialCards.EventsOf(second).Where(item => item.House < 4).All(item => item.Expired), Is.True);
            Assert.That(game.SpecialCards.EventsOf(second).Where(item => item.House >= 4).All(item => !item.Consumed), Is.True);
        }

        // ---------- grid ----------

        [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(12)] [TestCase(13)] [TestCase(14)] [TestCase(16)] [TestCase(17)]
        [TestCase(18)] [TestCase(20)] [TestCase(24)]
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
            // The new difficulties: the arrangement that shows the cards biggest in the real panel area.
            if (count == 14) Assert.That((layout.Columns, layout.Rows), Is.EqualTo((7, 2)), "14 cards: 7 x 2 (bigger cards than 5 x 3).");
            if (count == 18) Assert.That((layout.Columns, layout.Rows), Is.EqualTo((6, 3)));
            if (count == 20) Assert.That((layout.Columns, layout.Rows), Is.EqualTo((7, 3)), "20 cards: 7 + 7 + 6 (bigger cards than 5 x 4).");
            if (count == 24) Assert.That((layout.Columns, layout.Rows), Is.EqualTo((8, 3)), "24 cards: 8 x 3 (bigger cards than 6 x 4).");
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

        [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(12)] [TestCase(13)] [TestCase(14)] [TestCase(16)] [TestCase(17)]
        [TestCase(18)] [TestCase(20)] [TestCase(24)]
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
            Assert.That(rect.width / ChallengePanelLayout.ContentWidth, Is.InRange(.74f, .91f), "The widest panel (24 cards) still leaves air on both sides.");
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
            Assert.That(BoardJourney.MaxPairCount, Is.EqualTo(11), "Difícil, phase 3.");
            CardData[] pool = AssetDatabase.FindAssets("t:CardData", new[] { "Assets/ScriptableObjects/Gameplay" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var pairs = pool.GroupBy(card => card.AssociationId).ToArray();
            // The phase 2-3 pool (9 pairs) covers Fácil, Médio and Difícil phase 2; Difícil phase 3 (11 pairs) is
            // dealt from the educational bank instead (see EducationalCardsTests).
            Assert.That(pairs.Length, Is.GreaterThanOrEqualTo(BoardJourney.PairCountFor(15, GameDifficulty.Medium)), "Enough different pairs for 8-pair challenges.");
            Assert.That(pairs.Length, Is.GreaterThanOrEqualTo(BoardJourney.PairCountFor(6, GameDifficulty.Hard)), "Enough for Difícil, phase 2 (9 pairs).");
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
