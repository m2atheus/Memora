using System;
using System.Collections;
using System.IO;
using System.Linq;
using Memora.Controllers;
using Memora.Core;
using Memora.Editor;
using Memora.Gameplay;
using Memora.Models;
using Memora.UI;
using Memora.Views;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Tests
{
    public sealed class BoardGameplayIntegrationTests
    {
        private string directory;
        private MenuSession session;

        // The whole journey in real time (banners, arrivals, piece hops of solo, 2 and 4 players): about 5 minutes,
        // longer than the default 180 s limit.
        [UnityTest, Timeout(600000)]
        public IEnumerator RealSetupIndividualTurnsSoloAndCooperativeFinish()
        {
            Assert.That(File.Exists("Assets/Scenes/BoardGameplay.unity"), Is.True, "Build the board scene first.");
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            foreach (MenuSession existing in Resources.FindObjectsOfTypeAll<MenuSession>())
                if (existing.gameObject.scene.IsValid()) Object.Destroy(existing.gameObject);
            yield return null;
            directory = Path.Combine(Path.GetTempPath(), "MemoraBoardTests-" + Guid.NewGuid().ToString("N"));
            SceneManager.sceneLoaded += InjectSession;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScene("MainMenu");
            string[] names = { "Ana", "João", "Lia", "Caio", "Bia", "Rui" };
            foreach (int count in new[] { 1, 2, 4, 6 })
            {
                Button("NewGameButton").onClick.Invoke();
                if (SceneManager.GetActiveScene().name == "MainMenu")
                {
                    Button confirm = Button("ConfirmButton");
                    if (confirm.gameObject.activeInHierarchy)
                    {
                        yield return new WaitForSecondsRealtime(.35f); // Let the modal finish fading in.
                        AssertConfirmationTitleClear();
                        if (count == 2) BoardGameplayPreview.CaptureCurrent("confirm-new-game");
                        confirm.onClick.Invoke();
                    }
                }
                yield return WaitForScene("GameSetup");
                GameSetupView setup = Root().GetComponent<GameSetupView>();
                PlayerSelectionUI selection = Root().GetComponent<PlayerSelectionUI>();
                Button("ChoosePiece1").onClick.Invoke();
                Assert.That(selection.IsPickerOpen, Is.True);
                Assert.That(Button("CharacterChoice_red").interactable, Is.False);
                Assert.That(selection.Choose("red"), Is.False, "An occupied piece must be rejected even programmatically.");
                Assert.That(selection.Choose("purple"), Is.True);
                Button("ChoosePiece2").onClick.Invoke(); Assert.That(selection.Choose("orange"), Is.True);
                AssertCountMessage("2 jogadores no mesmo dispositivo.");
                for (int i = 2; i < 6; i++) { Button("PlayerCountOption_" + (i + 1)).onClick.Invoke(); AssertCountMessage((i + 1) + " jogadores no mesmo dispositivo."); }
                string[] all = selection.ReadSelections().ToArray();
                Button("PlayerCountOption_2").onClick.Invoke();
                Assert.That(selection.ReadSelections(), Is.EqualTo(new[] { "purple", "orange" }));
                Assert.That(selection.Selection.OwnerOf(all[5]), Is.EqualTo(-1));
                if (count == 1) { Button("PlayerCountOption_1").onClick.Invoke(); AssertCountMessage("Você vai jogar sozinho."); }
                if (count > 2) Button("PlayerCountOption_" + count).onClick.Invoke();
                Assert.That(setup.PlayerCount, Is.EqualTo(count));
                Assert.That(selection.ReadSelections().Distinct().Count(), Is.EqualTo(count));
                var inputs = Root().GetComponentsInChildren<TMP_InputField>(true).OrderBy(item => item.name).ToArray();
                Assert.That(inputs.Count(item => item.transform.parent.gameObject.activeInHierarchy), Is.EqualTo(count), "Only the needed name fields are shown.");
                for (int i = 0; i < count; i++) inputs[i].text = names[i];
                // Difficulty, shared by the whole team: Médio by default; the runs cover all three choices.
                GameDifficulty difficulty = count == 2 ? GameDifficulty.Easy : count == 6 ? GameDifficulty.Hard : GameDifficulty.Medium;
                Assert.That(setup.Difficulty, Is.EqualTo(GameDifficulty.Medium), "Médio is the default for a new match.");
                Assert.That(setup.DifficultyOptionCount, Is.EqualTo(3), "Fácil, Médio and Difícil are offered.");
                Button("DifficultyOption_" + difficulty).onClick.Invoke();
                Assert.That(setup.Difficulty, Is.EqualTo(difficulty));
                yield return new WaitForSecondsRealtime(.6f); // selection and card motions settle
                AssertDifficultySelector(difficulty, count);
                BoardGameplayPreview.CaptureCurrent("setup-" + count);
                Button("ChoosePiece1").onClick.Invoke();
                if (count == 1)
                {
                    Assert.That(Button("CharacterChoice_red").interactable, Is.True, "A solo player may choose any piece.");
                    Assert.That(selection.Choose("green"), Is.True);
                    Button("ChoosePiece1").onClick.Invoke();
                }
                BoardGameplayPreview.CaptureCurrent("picker-" + count);
                Button("ClosePickerButton").onClick.Invoke();
                string[] chosen = selection.ReadSelections().ToArray();
                Button("StartButton").onClick.Invoke();
                yield return WaitForScene("BoardGameplay");
                BoardGameplayController controller = Controller();
                Assert.That(session.Game.Difficulty, Is.EqualTo(difficulty), "The chosen difficulty reaches the match.");
                Assert.That(session.Saves.Load().Data.difficulty, Is.EqualTo(difficulty.ToString()), "And is saved with it.");
                Assert.That(session.Game.Players.Players.Select(p => p.DisplayName), Is.EqualTo(names.Take(count)));
                Assert.That(session.Game.Players.Players.Select(p => p.CharacterId), Is.EqualTo(chosen));
                Assert.That(controller.BoardView.Pieces.Count, Is.EqualTo(count), "One piece per participant, including solo.");
                Assert.That(controller.BoardView.Pieces.Select(p => p.Player.Id), Is.EqualTo(session.Game.Players.Players.Select(p => p.Id)));
                Assert.That(controller.BoardView.Pieces.Select(p => p.NormalizedPosition).Distinct().Count(), Is.EqualTo(count));
                Assert.That(session.Game.Journey.Houses, Is.EqualTo(Enumerable.Repeat(1, count)));
                foreach (PlayerData player in session.Game.Players.Players)
                {
                    Assert.That(session.Game.Board.TryGetPiecePosition(player.Id, out BoardPosition position), Is.True);
                    Assert.That(position.X, Is.Zero);
                }
                BoardGameplayPreview.CaptureCurrent("board-" + count);
                yield return Ready(controller);
                CheckTurnHud(controller, 0, names[0], 1);
                int firstPairs = difficulty == GameDifficulty.Hard ? 8 : 4;
                Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(firstPairs * 2), "House 1: 4 pairs (Fácil/Médio) or 8 pairs (Difícil).");
                Assert.That(controller.Challenge.SpecialSlot, Is.EqualTo(-1), "House 1 (the start) never hides a special card.");
                Assert.That(controller.Challenge.SlotCount, Is.EqualTo(firstPairs * 2 + 2), "10 cards (Fácil/Médio) or 18 cards (Difícil).");
                Assert.That(controller.Challenge.EmptySlots.Count, Is.EqualTo(2), "A common challenge: the pairs + 2 empty cards.");
                AssertEducationalPairs(controller.Challenge, true);
                AssertCardsInsidePanel(controller);
                if (difficulty == GameDifficulty.Hard) AssertGrid(controller.Challenge, 6, 3, .9f);
                else AssertGrid(controller.Challenge, 5, 2);
                BoardGameplayPreview.CaptureCurrent("memory-" + count);
                string[] ids = session.Game.Players.Players.Select(player => player.Id).ToArray();
                if (count == 2)
                {
                    // Individual time: only the active player's own clock runs while their challenge is open, the other
                    // player's waits for their turn, and the pause menu stops it.
                    yield return new WaitForSecondsRealtime(.3f);
                    if (Application.isFocused) Assert.That(session.Game.Times.SecondsOf(ids[0]), Is.GreaterThan(0d), "The active player's clock runs.");
                    Assert.That(session.Game.Times.SecondsOf(ids[1]), Is.Zero, "The other player's clock waits for their turn.");
                    Button("PauseButton").onClick.Invoke();
                    double paused = session.Game.Times.SecondsOf(ids[0]);
                    yield return new WaitForSecondsRealtime(.3f);
                    Assert.That(session.Game.Times.SecondsOf(ids[0]), Is.EqualTo(paused), "Paused: the clock stops.");
                    Button("ResumeButton").onClick.Invoke();
                    yield return Ready(controller);
                }
                if (count == 1)
                {
                    // Solo: an empty card and a wrong pair never hand the turn to anyone; the player keeps trying.
                    yield return EmptyCardsFlow(controller);
                    MemoryChallenge challenge = controller.Challenge;
                    yield return Miss(challenge);
                    yield return WaitUntil(() => !challenge.Session.HasPendingMismatch && !challenge.IsResolving, "solo miss hidden");
                    Assert.That(session.Game.Turns.ActiveIndex, Is.Zero);
                    Assert.That(controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.UI.TurnBannerVisible, Is.True, "Solo: try again right away.");
                    Assert.That(challenge.MatchedPairs, Is.EqualTo(1), "A miss keeps the pairs already found.");
                    Assert.That(challenge.TrySelect(challenge.SlotOf(challenge.Session.Cards.Select((card, i) => new { card, i }).First(item => !item.card.IsMatched).i)), Is.True, "The challenge goes on, not restarted.");
                    yield return WaitUntil(() => !challenge.IsResolving, "solo retry flip");
                    challenge.CancelPendingSelection();
                    yield return WaitUntil(() => !challenge.IsResolving, "solo retry reset");
                }
                else if (count == 2)
                    yield return TwoPlayerTurnsFlow(controller, names, ids);

                // First completion: only the active piece advances, only after its animation, and the same player
                // keeps the turn. Only the 4 pairs are needed: in solo the empty cards were revealed, elsewhere never.
                Assert.That(controller.Challenge.RevealedEmptyCount, Is.EqualTo(count == 1 ? 2 : 0));
                yield return Solve(controller.Challenge);
                yield return WaitUntil(() => !controller.UI.ChallengeVisible, "challenge completion");
                Assert.That(controller.BoardView.IsMoving, Is.True);
                Assert.That(controller.Challenge.TrySelect(0), Is.False, "No card interaction while the piece moves.");
                Vector2 movementStart = controller.BoardView.Pieces[0].NormalizedPosition;
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(Vector2.Distance(controller.BoardView.Pieces[0].NormalizedPosition, movementStart), Is.GreaterThan(.001f));
                Assert.That(session.Game.Journey.HouseOf(0), Is.EqualTo(1), "Logical progress commits after the movement finishes.");
                Button("PauseButton").onClick.Invoke();
                Vector2 pausedPosition = controller.BoardView.Pieces[0].NormalizedPosition;
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(controller.BoardView.Pieces[0].NormalizedPosition, Is.EqualTo(pausedPosition), "Movement must freeze while paused.");
                Button("ResumeButton").onClick.Invoke();
                yield return WaitUntil(() => controller.UI.TurnBannerVisible || controller.UI.ChallengeVisible, "turn transition");
                Assert.That(controller.UI.TurnBannerText, Does.Contain("Desafio concluído!"));
                if (count > 1) Assert.That(controller.UI.TurnBannerText, Does.Contain(names[0] + ", continue jogando na casa 2"), "Success keeps the turn.");
                else Assert.That(controller.UI.TurnBannerText, Does.Contain("casa 2").And.Not.Contain("vez de"), "Solo never talks about passing the turn.");
                BoardGameplayPreview.CaptureCurrent("turn-banner-" + count);
                yield return Ready(controller);
                int[] afterFirst = Enumerable.Range(0, count).Select(i => i == 0 ? 2 : 1).ToArray();
                Assert.That(session.Game.Journey.Houses, Is.EqualTo(afterFirst), "Only the active player advanced.");
                Assert.That(controller.BoardView.Pieces.Select(p => controller.BoardView.PieceHouse(p.Player.Id)), Is.EqualTo(afterFirst));
                Assert.That(session.Game.Players.CurrentPlayerIndex, Is.Zero, "The player who completed the challenge keeps playing.");
                Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(2), "With the new house's challenge.");
                Assert.That(controller.Challenge.MatchedPairs, Is.Zero);
                CheckTurnHud(controller, 0, names[0], 2);
                Assert.That(session.Saves.Load().Data.players.Select(p => p.house), Is.EqualTo(afterFirst));

                if (count == 1)
                {
                    yield return SaveAndExit();
                    yield return SoloBackFlow();
                    // House 14 hides a "Volte uma casa!" that is never revealed: finding the 8 pairs is enough, the card
                    // has no effect and the player arrives normally.
                    yield return ContinueWith(new[] { 14 }, 0, new[] { (0, 14, "BackOneHouse") });
                    controller = Controller();
                    yield return Ready(controller);
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(16), "House 14 in Médio: 8 pairs.");
                    Assert.That(controller.Challenge.SpecialType, Is.EqualTo(SpecialCardType.BackOneHouse));
                    Assert.That(controller.Challenge.SlotCount, Is.EqualTo(18), "The card takes one of the two extra slots: 8 pairs + 1 empty + 1 special.");
                    Assert.That(controller.Challenge.EmptySlots.Count, Is.EqualTo(1));
                    AssertEducationalPairs(controller.Challenge, false);
                    AssertQuizPairs(controller.Challenge, session.Game.Players.Players[0].Id);
                    AssertCardsInsidePanel(controller);
                    MemoryCardUI hidden = controller.Challenge.GetComponentsInChildren<MemoryCardUI>().First(card => card.Index == controller.Challenge.SpecialSlot);
                    yield return Solve(controller.Challenge);
                    Assert.That(hidden.IsFaceUp || controller.Challenge.SpecialRevealed, Is.False, "The special card is never revealed automatically.");
                    yield return WaitUntil(() => controller.UI.CompletionVisible, "solo finish");
                    Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 15 }), "Completed with the special card still hidden, and no step back.");
                    Assert.That(session.Saves.Load().Data.checkpoint, Is.EqualTo("board-finished"));
                    Assert.That(session.Saves.Load().Data.specialCards.Single(card => card.house == 14).state, Is.EqualTo("Expired"), "Closed without activation, and saved.");
                    Assert.That(controller.UI.CompletionTitleText, Is.EqualTo("Fim de partida!"));
                    Assert.That(controller.UI.CompletionMessageText, Does.Contain("Parabéns, <b>" + names[0] + "</b>! Você completou o percurso!"), "Solo: the player is congratulated by name.");
                    Assert.That(controller.UI.CompletionRanking, Is.EqualTo(new[] { names[0] }), "Solo: the player alone, highlighted.");
                    Assert.That(controller.UI.ArrivalVisible, Is.False, "Solo ends at once: no intermediate arrival card.");
                    Assert.That(controller.UI.CompletionTimeText, Does.StartWith("Tempo de conclusão: "), "Solo: the completion time on the winner card.");
                    Assert.That(controller.UI.TimeRankingAvailable, Is.False, "Solo: no time ranking tab.");
                    if (Application.isFocused)
                    {
                        Assert.That(session.Records.Top(RankingMode.Solo, GameDifficulty.Medium).Select(entry => entry.playerName), Is.EqualTo(new[] { names[0] }), "Recorded in Solo / Médio.");
                        Assert.That(controller.UI.NewRecordVisible && controller.UI.NewRecordOwner == names[0], Is.True, "The first time of the leaderboard: \"Novo recorde!\".");
                    }
                    Assert.That(Button("PlayAgainButton").gameObject.activeInHierarchy && Button("FinishReturnButton").gameObject.activeInHierarchy, Is.True);
                    BoardGameplayPreview.CaptureCurrent("completed-1");
                    Button("FinishReturnButton").onClick.Invoke();
                }
                else if (count == 2)
                {
                    // A miss at house 2 hands the turn back to the second player, who resumes their own house-1
                    // challenge exactly as they left it (the empty card they found is still shown).
                    yield return Miss(controller.Challenge);
                    yield return ReadyFor(controller, 1);
                    MemoryChallenge challenge = controller.Challenge;
                    Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(1), "Players on different houses, each with their own challenge.");
                    Assert.That(GridSignature(challenge), Is.EqualTo(secondPlayerGrid), "Same cards in the same places.");
                    Assert.That(challenge.RevealedEmptyCount, Is.EqualTo(1), "The used empty card is still shown as used.");
                    Assert.That(challenge.TrySelect(challenge.EmptySlots.First(challenge.IsEmptyRevealed)), Is.False, "A used empty card never acts again.");
                    // Completing their challenge moves only their piece; both now share house 2 and the second player
                    // keeps the turn with a new challenge there.
                    yield return Solve(challenge);
                    yield return WaitUntil(() => session.Game.Journey.HouseOf(1) == 2 && controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.Challenge.IsResolving, "second player at house 2");
                    Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(1));
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 2, 2 }));
                    Assert.That(controller.BoardView.Pieces.Select(p => p.NormalizedPosition).Distinct().Count(), Is.EqualTo(2), "Pieces sharing a house keep the group layout.");

                    // Save and continue in the middle of a challenge: the same player, grid and pairs come back, and
                    // the other player's unfinished challenge is kept too.
                    yield return SolvePairs(controller.Challenge, 1);
                    string[] beforeExit = GridSignature(controller.Challenge);
                    yield return SaveAndExit();
                    Assert.That(session.Saves.Load().Data.challenges.Select(record => record.player), Is.EquivalentTo(ids), "Both unfinished challenges are saved.");
                    Button("ContinueButton").onClick.Invoke();
                    yield return WaitForScene("BoardGameplay");
                    controller = Controller();
                    yield return Ready(controller);
                    Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(1));
                    Assert.That(GridSignature(controller.Challenge), Is.EqualTo(beforeExit), "Not redealt after continuing.");
                    Assert.That(controller.Challenge.MatchedPairs, Is.EqualTo(1));
                    Assert.That(session.Game.TryGetChallengeState(ids[0], out SavedChallenge firstPlayer) && firstPlayer.house == 2, Is.True);

                    // One player arrives first and is skipped while the other finishes the course.
                    yield return SaveAndExit();
                    yield return ContinueWith(new[] { 14, 13 }, 0);
                    controller = Controller();
                    yield return Ready(controller);
                    Assert.That(session.Game.Difficulty, Is.EqualTo(GameDifficulty.Easy), "Continue keeps the saved difficulty.");
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(8), "Fácil: 4 pairs even at house 14.");
                    Assert.That(controller.Challenge.SlotCount, Is.EqualTo(10), "Fácil: 10 cards in every phase.");
                    AssertGrid(controller.Challenge, 5, 2);
                    yield return Solve(controller.Challenge);
                    // The first to arrive gets 1st place and a short arrival card; the match goes on for the other player.
                    yield return WaitUntil(() => controller.UI.ArrivalVisible, "arrival card");
                    Assert.That(controller.UI.ArrivalPlacement, Is.EqualTo(1));
                    Assert.That(controller.UI.ArrivalText, Does.Contain("Parabéns, " + names[0]).And.Contain(GameplayUI.PlacementText(1)));
                    Assert.That(controller.UI.CompletionVisible, Is.False, "No final screen while someone is still on the way.");
                    Assert.That(session.Game.PlacementOf(ids[0]), Is.EqualTo(1));
                    Assert.That(session.Saves.Load().Data.arrivalOrder, Is.EqualTo(new[] { ids[0] }), "The placement is saved at once.");
                    BoardGameplayPreview.CaptureCurrent("arrival-1st");
                    yield return ReadyFor(controller, 1);
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 15, 13 }));
                    Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Playing), "The team finishes only when everyone arrives.");
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => session.Game.Journey.HouseOf(1) == 14 && controller.UI.ChallengeVisible && !controller.IsTransitioning, "arrived player skipped");
                    Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(1));
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => controller.UI.CompletionVisible, "cooperative finish");
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 15, 15 }));
                    Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
                    Assert.That(session.Saves.Load().Data.checkpoint, Is.EqualTo("board-finished"));
                    Assert.That(controller.UI.CompletionTitleText, Is.EqualTo("Fim de partida!"));
                    Assert.That(controller.UI.CompletionRanking, Is.EqualTo(new[] { names[0], names[1] }), "Final ranking in arrival order.");
                    Assert.That(controller.UI.CompletionPlacements, Is.EqualTo(new[] { 1, 2 }));
                    Assert.That(session.Saves.Load().Data.arrivalOrder, Is.EqualTo(new[] { ids[0], ids[1] }));
                    // Each finisher's own time (shown only now), the "Ranking de tempo" tab, and one record per result.
                    Assert.That(controller.UI.CompletionTimeText, Does.StartWith("Tempo de conclusão: "), "The winner's completion time.");
                    Assert.That(controller.UI.CompletionRowStatuses.Single(), Does.Match(@"^\d{2}min \d{2}s$"), "The other finisher's own time.");
                    Assert.That(session.Saves.Load().Data.playerTimes.All(time => time.completed && time.stopped), Is.True, "Final times are saved.");
                    if (Application.isFocused)
                    {
                        Assert.That(controller.UI.TimeRankingAvailable, Is.True);
                        Assert.That(controller.UI.ShowTimeRanking(true), Is.True);
                        Assert.That(controller.UI.CompletionTimeRanking, Is.EquivalentTo(new[] { names[0], names[1] }));
                        Assert.That(controller.UI.CompletionRanking, Is.EqualTo(new[] { names[0], names[1] }), "The main view keeps the arrival order.");
                        BoardGameplayPreview.CaptureCurrent("completed-2-times");
                        Assert.That(controller.UI.ShowTimeRanking(false), Is.True);
                        Assert.That(session.Records.Top(RankingMode.Multiplayer, GameDifficulty.Easy).Select(entry => entry.playerName), Is.EquivalentTo(new[] { names[0], names[1] }));
                        Assert.That(session.Saves.Load().Data.playerTimes.All(time => time.recorded), Is.True, "The save knows they were recorded.");
                        Assert.That(session.TrySaveProgress(out string again), Is.True, again);
                        Assert.That(session.RecordFinishedTimes(), Is.Zero);
                        Assert.That(session.Records.Top(RankingMode.Multiplayer, GameDifficulty.Easy).Count, Is.EqualTo(2), "Never recorded twice.");
                    }
                    BoardGameplayPreview.CaptureCurrent("completed-2");
                    Button("FinishReturnButton").onClick.Invoke();
                }
                else if (count == 4)
                {
                    string[] identities = session.Game.Players.Players.Select(player => player.Id).ToArray();
                    yield return SaveAndExit();
                    Button("ContinueButton").onClick.Invoke();
                    yield return WaitForScene("BoardGameplay"); controller = Controller();
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(afterFirst), "Continue restores every individual house.");
                    Assert.That(session.Game.Turns.ActiveIndex, Is.Zero);
                    Assert.That(session.Game.Players.Players.Select(player => player.Id), Is.EqualTo(identities));
                    Assert.That(session.Game.Players.Players.Select(player => player.CharacterId), Is.EqualTo(chosen));
                    yield return Ready(controller);
                    // Each player receives the difficulty of their own house.
                    yield return SaveAndExit();
                    yield return ContinueWith(new[] { 4, 11, 15, 8 }, 0);
                    controller = Controller();
                    yield return Ready(controller);
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(8), "House 4: initial.");
                    AssertEducationalPairs(controller.Challenge, true);
                    Assert.That(controller.BoardView.Pieces[0].IsHighlighted, Is.True);
                    Assert.That(controller.BoardView.Pieces.Skip(1).Any(piece => piece.IsHighlighted), Is.False);
                    // Completing keeps the turn (house 5), a miss passes it.
                    string[] house4Images = controller.Challenge.ConnectionPairIds.ToArray();
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => session.Game.Journey.HouseOf(0) == 5 && controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.Challenge.IsResolving, "player 1 at house 5");
                    Assert.That(session.Game.Turns.ActiveIndex, Is.Zero);
                    // Houses 1-5: the same player never gets an image again (their own history, kept with the save).
                    AssertEducationalPairs(controller.Challenge, true);
                    Assert.That(controller.Challenge.ConnectionPairIds.Intersect(house4Images), Is.Empty, "No image of house 4 comes back at house 5.");
                    Assert.That(session.Game.ConnectionHistoryOf(session.Game.Players.Players[0].Id), Is.SupersetOf(house4Images).And.SupersetOf(controller.Challenge.ConnectionPairIds),
                        "Both deals are in the player's own history.");
                    yield return Miss(controller.Challenge);
                    yield return ReadyFor(controller, 1);
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(16), "House 11: advanced.");
                    AssertEducationalPairs(controller.Challenge, false);
                    AssertQuizPairs(controller.Challenge, session.Game.Turns.ActivePlayer.Id);
                    Assert.That(controller.BoardView.Pieces[1].IsHighlighted, Is.True);
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => session.Game.Journey.HouseOf(1) == 12 && controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.Challenge.IsResolving, "player 2 at house 12");
                    yield return Miss(controller.Challenge);
                    yield return ReadyFor(controller, 3);
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 5, 12, 15, 8 }), "The arrived third player is skipped.");
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(12), "House 8: intermediate.");
                    AssertConnectionPairs(controller.Challenge);
                    AssertCardsInsidePanel(controller);
                    yield return EmptyCardEndsTheTurnAcrossSaveFlow(controller, identities);
                    yield return SaveAndExit();
                    yield return SpecialCardsFlow(names);
                    yield return WithdrawalFlow(names);
                }
                else
                {
                    // Five players already arrived; the last one joins them and the six pieces share house 15.
                    yield return SaveAndExit();
                    yield return ContinueWith(new[] { 15, 15, 14, 15, 15, 15 }, 2);
                    controller = Controller();
                    BoardGameplayPreview.CaptureCurrent("board-6-house15");
                    yield return Ready(controller);
                    Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(2));
                    // Difícil, phase 3 ("Perguntas e Respostas"): 11 questions + their 11 answers + 2 extra cards = 24.
                    Assert.That(session.Game.Difficulty, Is.EqualTo(GameDifficulty.Hard));
                    Assert.That(controller.Challenge.PairCount, Is.EqualTo(11));
                    Assert.That(controller.Challenge.SlotCount, Is.EqualTo(24));
                    Assert.That(controller.Challenge.Session.Cards.GroupBy(card => card.Data.AssociationId).All(pair => pair.Count() == 2), Is.True, "Every normal card has exactly one partner.");
                    AssertQuizPairs(controller.Challenge, session.Game.Turns.ActivePlayer.Id);
                    AssertCardsInsidePanel(controller);
                    AssertGrid(controller.Challenge, 8, 3, .9f);
                    ClickCard(controller.Challenge, 0);
                    yield return WaitUntil(() => !controller.Challenge.IsResolving, "24-card flip");
                    AssertCardNameReadable(controller.Challenge, 0);
                    // Reading aid: the revealed card's own text, larger, in the strip ("Pergunta"/"Resposta"); nothing else.
                    CardData revealed = controller.Challenge.Session.Cards[0].Data;
                    Assert.That(controller.UI.QuizReadingVisible, Is.True, "The revealed card can be read larger.");
                    Assert.That(controller.UI.ConnectionInsightTitle, Is.EqualTo(revealed.Role == CardRole.Question ? "Pergunta" : "Resposta"));
                    Assert.That(controller.UI.ConnectionInsightFullText, Is.EqualTo(QuizCardBank.ForDisplay(revealed.DisplayName)), "Only that card's own text.");
                    BoardGameplayPreview.CaptureCurrent("memory-6-hard");
                    controller.Challenge.CancelPendingSelection();
                    yield return WaitUntil(() => !controller.Challenge.IsResolving, "24-card reset");
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => controller.UI.CompletionVisible, "six-player finish");
                    Assert.That(session.Game.Journey.IsFinished, Is.True);
                    Assert.That(controller.BoardView.Pieces.Select(p => p.NormalizedPosition).Distinct().Count(), Is.EqualTo(6));
                    // Players 1, 2, 4, 5 and 6 were already on the arrival in a save without an order: roster order; the
                    // third player arrives last.
                    Assert.That(controller.UI.CompletionRanking, Is.EqualTo(new[] { names[0], names[1], names[3], names[4], names[5], names[2] }));
                    Assert.That(controller.UI.CompletionPlacements, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
                    BoardGameplayPreview.CaptureCurrent("completed-6");
                    Button("FinishReturnButton").onClick.Invoke();
                }
                yield return WaitForScene("MainMenu");
                Assert.That(Resources.FindObjectsOfTypeAll<MenuSession>().Count(item => item.gameObject.scene.IsValid()), Is.EqualTo(1));
                if (count == 2 && Application.isFocused)
                {
                    // "Recordes" on the main menu: the local best times, separate by mode and difficulty.
                    MainMenuView menu = Root().GetComponent<MainMenuView>();
                    Button("RecordsButton").onClick.Invoke();
                    Assert.That(menu.RecordsVisible, Is.True);
                    menu.Records.Select(RankingMode.Solo, GameDifficulty.Medium);
                    Assert.That(menu.Records.ShownNames, Is.EqualTo(new[] { names[0] }), "The solo match of this run (Médio).");
                    menu.Records.Select(RankingMode.Multiplayer, GameDifficulty.Easy);
                    Assert.That(menu.Records.ShownNames, Is.EquivalentTo(new[] { names[0], names[1] }), "The two-player match of this run (Fácil).");
                    Assert.That(menu.Records.ShownTimes.All(time => System.Text.RegularExpressions.Regex.IsMatch(time, @"^\d{2}min \d{2}s$")), Is.True);
                    menu.Records.Select(RankingMode.Multiplayer, GameDifficulty.Hard);
                    Assert.That(menu.Records.EmptyVisible && menu.Records.ShownNames.Count == 0, Is.True, "An empty leaderboard shows a friendly message.");
                    menu.Records.Select(RankingMode.Multiplayer, GameDifficulty.Easy);
                    yield return new WaitForSecondsRealtime(.35f);
                    BoardGameplayPreview.CaptureCurrent("records");
                    menu.Records.BackButton.onClick.Invoke();
                    Assert.That(menu.RecordsVisible, Is.False, "\"Voltar\" closes it.");
                    yield return new WaitForSecondsRealtime(.3f);
                }
            }
            yield return new ExitPlayMode();
        }

        private void CheckTurnHud(BoardGameplayController controller, int active, string name, int house)
        {
            Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(active));
            Assert.That(controller.UI.ActivePlayerText, Is.EqualTo(name));
            Assert.That(controller.UI.HouseText, Is.EqualTo($"Casa atual: {house} de 15"));
            bool multi = session.Game.Players.Players.Count > 1;
            for (int i = 0; i < controller.BoardView.Pieces.Count; i++)
                Assert.That(controller.BoardView.Pieces[i].IsHighlighted, Is.EqualTo(multi && i == active), "Only the active piece is marked.");
            AssertHudLayout(controller);
        }
        private IEnumerator SaveAndExit()
        {
            Button("PauseButton").onClick.Invoke();
            Button("SaveExitButton").onClick.Invoke();
            yield return WaitForScene("MainMenu");
        }
        /// <summary>
        /// Four players at houses 4, 11, 15 and 8 with a known distribution: forward at 4, back at 11, pass-turn at 8.
        /// Each card is shown once, applied once, consumed for everyone and saved immediately.
        /// </summary>
        private IEnumerator SpecialCardsFlow(string[] names)
        {
            // Each card belongs to one player. Player 2 also has a card on house 4 (where player 1 starts) and player 1
            // one on house 11 (where player 2 starts): nobody else's card is ever shown or consumed.
            yield return ContinueWith(new[] { 4, 11, 15, 8 }, 0, new[]
            {
                (0, 4, "ForwardOneHouse"), (0, 6, "Shuffle"), (0, 11, "SkipTurn"),
                (1, 4, "Shuffle"), (1, 11, "BackOneHouse"),
                (3, 8, "SkipTurn")
            });
            BoardGameplayController controller = Controller();
            yield return Ready(controller);
            Assert.That(session.Game.SpecialCards.Count, Is.EqualTo(6), "Continue restores the saved cards instead of drawing new ones.");
            string[] ids = session.Game.Players.Players.Select(player => player.Id).ToArray();

            // Forward: a normal card is face up first; the special card does not count as the second pick.
            MemoryChallenge challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.ForwardOneHouse));
            Assert.That(challenge.SlotCount, Is.EqualTo(10), "4 pairs + 1 empty card + 1 special card.");
            Assert.That(challenge.EmptySlots.Count, Is.EqualTo(1), "The special card replaces one of the two empty cards.");
            Assert.That(challenge.PairCount, Is.EqualTo(4), "The special card is not part of the pairs.");
            AssertCardsInsidePanel(controller);
            AssertGrid(challenge, 5, 2);
            BoardGameplayPreview.CaptureCurrent("special-hidden");
            ClickCard(challenge, 0);
            yield return WaitUntil(() => !challenge.IsResolving, "normal card flip");
            ClickSlot(challenge, challenge.SpecialSlot);
            Assert.That(challenge.TrySelect(challenge.SlotOf(1)), Is.False, "No clicks while the effect runs.");
            Assert.That(challenge.TrySelect(challenge.SpecialSlot), Is.False, "The special card activates once.");
            yield return WaitUntil(() => controller.IsTransitioning, "forward effect start");
            BoardGameplayPreview.CaptureCurrent("special-forward");
            yield return WaitUntil(() => controller.UI.ChallengeVisible && !controller.IsTransitioning, "forward effect");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 5, 11, 15, 8 }), "Only the active piece moved forward.");
            Assert.That(controller.BoardView.PieceHouse(session.Game.Players.Players[0].Id), Is.EqualTo(5));
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "Forward keeps the turn.");
            Assert.That(challenge.Session.Cards[0].IsFaceUp && !challenge.Session.Cards[0].IsMatched, Is.True, "The first card is still selected, not locked.");
            Assert.That(SavedState(ids, 0, 4), Is.EqualTo("Activated"), "Consumed and saved at once.");
            Assert.That(SavedState(ids, 1, 4), Is.EqualTo("Pending"), "Player 2's card on the same house stays available.");
            yield return Solve(challenge);
            yield return WaitUntil(() => session.Game.Journey.HouseOf(0) == 6 && controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.Challenge.IsResolving, "player 1 at house 6");
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "Completing keeps the turn.");
            Assert.That(session.Game.Journey.HouseOf(0), Is.EqualTo(6), "Bonus house and challenge advance, each counted once.");

            // Shuffle at house 6, in the same turn: only the cards still in play change places, the challenge goes on.
            yield return ShuffleFlow(controller);
            yield return WaitUntil(() => session.Game.Journey.HouseOf(0) == 7 && controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.Challenge.IsResolving, "player 1 at house 7");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 7, 11, 15, 8 }), "The shuffled challenge still advances when solved.");
            // House 7, same player: none of the house-6 pairs comes back to them.
            Assert.That(controller.Challenge.ConnectionPairIds.Intersect(shuffleHouseConnections), Is.Empty, "A pair is never dealt twice to the same player.");
            Assert.That(session.Game.ConnectionHistoryOf(ids[0]), Is.SupersetOf(shuffleHouseConnections).And.SupersetOf(controller.Challenge.ConnectionPairIds),
                "Houses 6 and 7 are both in the player's history.");
            // A miss finally hands the turn over.
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 1);

            // Back: player 2 at house 11 already found a pair, reveals "Volte uma casa!", goes back to 10, the challenge
            // ends without any advance and the turn passes (player 3 already arrived, so player 4 plays).
            challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.BackOneHouse));
            Assert.That(challenge.SlotCount, Is.EqualTo(18), "Médio, phase 3: 8 pairs + 1 empty card + 1 special card.");
            Assert.That(challenge.EmptySlots.Count, Is.EqualTo(1), "Every phase reserves 2 extra slots; the special card takes one.");
            AssertCardsInsidePanel(controller);
            BoardGameplayPreview.CaptureCurrent("special-18-cards");
            yield return SolvePairs(challenge, 1);
            int scoreBeforeBack = session.Game.Scores.Score;
            ClickSlot(challenge, challenge.SpecialSlot);
            Assert.That(challenge.TrySelect(challenge.SpecialSlot), Is.False, "The special card activates once.");
            yield return WaitUntil(() => controller.IsTransitioning, "back effect start");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 7, 10, 15, 8 }), "Committed at once: only the active piece goes back.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(3), "The turn is already passed (and saved) before the animation.");
            Assert.That(SavedState(ids, 1, 11), Is.EqualTo("Activated"));
            Assert.That(SavedState(ids, 0, 11), Is.EqualTo("Pending"), "Player 1's own card on house 11 is untouched.");
            Assert.That(session.Saves.Load().Data.players.Select(player => player.house), Is.EqualTo(new[] { 7, 10, 15, 8 }));
            Assert.That(session.Saves.Load().Data.challenges.Any(record => record.player == ids[1]), Is.False, "'Volte uma casa' ends the challenge itself.");
            int unmatched = challenge.Session.Cards.Select((card, index) => new { card, index }).First(item => !item.card.IsMatched).index;
            Assert.That(challenge.TrySelect(challenge.SlotOf(unmatched)), Is.False, "The ended challenge takes no more clicks.");
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "penalty banner");
            Assert.That(controller.UI.TurnBannerText, Does.Contain(names[1] + " voltou uma casa!").And.Contain("Agora é a vez de " + names[3]));
            BoardGameplayPreview.CaptureCurrent("special-back");
            yield return ReadyFor(controller, 3);
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 7, 10, 15, 8 }), "No advance for the ended challenge.");
            Assert.That(controller.BoardView.PieceHouse(session.Game.Players.Players[1].Id), Is.EqualTo(10));
            Assert.That(session.Game.Scores.Score, Is.EqualTo(scoreBeforeBack), "No points for the ended challenge.");

            // Pass the turn: no movement; the pair already found is kept for this player's next turn.
            challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.SkipTurn));
            Assert.That(challenge.SlotCount, Is.EqualTo(14), "Médio, phase 2: 6 pairs + 1 empty card + 1 special card.");
            yield return SolvePairs(challenge, 1);
            string[] beforeSkip = GridSignature(challenge);
            ClickSlot(challenge, challenge.SpecialSlot);
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "pass-turn banner");
            Assert.That(controller.UI.TurnBannerText, Does.Contain("Ops! Sua vez passou!").And.Contain("Agora é a vez de " + names[0]));
            BoardGameplayPreview.CaptureCurrent("special-skip");
            yield return ReadyFor(controller, 0);
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 7, 10, 15, 8 }), "Passing the turn never moves a piece.");
            Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(7), "Player 1 resumes their own house-7 challenge.");

            // Around the table again: player 2 has a new challenge at house 10 (the old one ended with the penalty),
            // player 4 resumes theirs with the found pair and the used card, which never acts again.
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 1);
            Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(10));
            Assert.That(controller.Challenge.MatchedPairs, Is.Zero);
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 3);
            challenge = controller.Challenge;
            Assert.That(challenge.MatchedPairs, Is.EqualTo(1), "The pair found before 'Passar a vez' is still found.");
            Assert.That(challenge.SpecialRevealed && challenge.SpecialType == SpecialCardType.SkipTurn, Is.True, "The used card is shown as used.");
            Assert.That(GridSignature(challenge), Is.EqualTo(beforeSkip.Select(item => item == "Special" ? "Special*" : item).ToArray()), "Same grid as before passing the turn.");
            Assert.That(challenge.TrySelect(challenge.SpecialSlot), Is.False, "It is never activated again.");
            Assert.That(controller.IsTransitioning, Is.False);
            Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(3));
            // Every card was resolved for its own player only.
            Assert.That(new[] { SavedState(ids, 0, 4), SavedState(ids, 0, 6), SavedState(ids, 0, 11), SavedState(ids, 1, 4), SavedState(ids, 1, 11), SavedState(ids, 3, 8) },
                Is.EqualTo(new[] { "Activated", "Activated", "Pending", "Pending", "Activated", "Activated" }));

            // Back at house 8 later, the consumed card never reappears; the individual states survive the continue.
            yield return SaveAndExit();
            yield return ContinueWith(new[] { 6, 11, 15, 8 }, 3);
            controller = Controller();
            yield return Ready(controller);
            Assert.That(controller.Challenge.SpecialSlot, Is.EqualTo(-1), "A consumed card never reappears, even after continuing.");
            Assert.That(session.Game.SpecialCards.StateOf(ids[1], 4), Is.EqualTo(SpecialCardState.Pending), "Restored per player, not redrawn.");
            Assert.That(session.Game.SpecialCards.StateOf(ids[0], 6), Is.EqualTo(SpecialCardState.Activated));
            Assert.That(session.Game.SpecialCards.Count, Is.EqualTo(6));
            yield return SaveAndExit();
        }

        /// <summary>
        /// Four players, player 4 at house 8 (player 3 already arrived). After a pair, an empty card is the first card
        /// of the attempt: it ends the turn at once, with no movement and no points, and that is already saved, even
        /// when the match is left while "Nada por aqui!" is still shown. After continuing, the next players play and
        /// player 4 gets their own challenge back: the pair found, the same places, the empty card used (it never ends
        /// another turn).
        /// </summary>
        private IEnumerator EmptyCardEndsTheTurnAcrossSaveFlow(BoardGameplayController controller, string[] ids)
        {
            MemoryChallenge challenge = controller.Challenge;
            yield return SolvePairs(challenge, 1);
            Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(3), "A pair keeps the turn.");
            Assert.That(challenge.Session.HasPendingSelection, Is.False, "The empty card is the first card of this attempt.");
            int empty = challenge.EmptySlots.First();
            int[] housesBefore = session.Game.Journey.Houses.ToArray();
            int scoreBefore = session.Game.Scores.Score;
            ClickSlot(challenge, empty);
            Assert.That(challenge.IsEmptyRevealed(empty), Is.True);
            Assert.That(controller.IsTransitioning && challenge.IsLocked, Is.True, "Input is blocked during the transition.");
            int unmatched = challenge.Session.Cards.Select((card, index) => new { card, index }).First(item => !item.card.IsMatched).index;
            Assert.That(challenge.TrySelect(challenge.SlotOf(unmatched)), Is.False, "No other card can be picked meanwhile.");
            Assert.That(challenge.TrySelect(empty), Is.False, "The empty card acts only once.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "Player 3 already arrived: player 1 is next.");
            string[] beforeExit = GridSignature(challenge);

            // Leave while the message is shown: the end of the turn and the used card are already in the save.
            Button("ChallengePauseButton").onClick.Invoke();
            Button("SaveExitButton").onClick.Invoke();
            yield return WaitForScene("MainMenu");
            SaveData saved = session.Saves.Load().Data;
            Assert.That(saved.activePlayerIndex, Is.Zero, "The turn is not given back by leaving.");
            Assert.That(saved.players.Select(player => player.house), Is.EqualTo(housesBefore), "An empty card never moves a piece.");
            Assert.That(saved.cooperativeScore, Is.EqualTo(scoreBefore), "An empty card is not a pair.");
            SavedChallenge record = saved.challenges.Single(item => item.player == ids[3]);
            Assert.That(record.slots[empty].done, Is.True, "Saved as used.");
            Assert.That(ChallengeRecords.MatchedPairs(record), Is.EqualTo(1), "The pair found is saved.");

            Button("ContinueButton").onClick.Invoke();
            yield return WaitForScene("BoardGameplay");
            controller = Controller();
            yield return ReadyFor(controller, 0);
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 1);
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 3);
            challenge = controller.Challenge;
            Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(8), "Player 4's own challenge, not another player's.");
            Assert.That(GridSignature(challenge), Is.EqualTo(beforeExit), "Same cards in the same places, not reshuffled.");
            Assert.That(challenge.MatchedPairs, Is.EqualTo(1), "The pair found before the empty card is kept.");
            Assert.That(challenge.IsEmptyRevealed(empty), Is.True, "The empty card stays used.");
            Assert.That(challenge.TrySelect(empty), Is.False, "A used empty card never ends another turn.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(3));
            Assert.That(controller.IsTransitioning, Is.False);
        }

        /// <summary>
        /// Four players on houses 5-8. The pause card takes the active piece's colour. "Desistir" asks first ("Cancelar"
        /// changes nothing). Player 1 withdraws: the pause closes, three players go on, the faded piece never plays
        /// again. Player 2 withdraws in the middle of a challenge (a pair found): their challenge is dropped. When
        /// player 3 withdraws, player 4 is the only one left and wins at once; the final panel lists the others as
        /// "Desistiu".
        /// </summary>
        private IEnumerator WithdrawalFlow(string[] names)
        {
            yield return ContinueWith(new[] { 5, 6, 7, 8 }, 0);
            BoardGameplayController controller = Controller();
            yield return Ready(controller);
            string[] ids = session.Game.Players.Players.Select(player => player.Id).ToArray();

            Button("PauseButton").onClick.Invoke();
            Assert.That(controller.UI.PauseVisible, Is.True);
            Assert.That(controller.UI.PauseFrameColor, Is.EqualTo(GameplayUI.PauseFrameTone(session.Game.Players.Players[0].Color)), "The frame takes the active piece's colour.");
            Assert.That(controller.UI.PausePlayerText, Does.Contain("Vez de " + names[0]).And.Contain("Casa 5 de 15"), "The capsule shows who plays and where.");
            Assert.That(Button("WithdrawButton").gameObject.activeInHierarchy && Button("WithdrawButton").interactable, Is.True);
            BoardGameplayPreview.CaptureCurrent("pause-player-1");
            Button("WithdrawButton").onClick.Invoke();
            Assert.That(controller.UI.WithdrawConfirmVisible, Is.True, "Never without a confirmation.");
            Assert.That(controller.UI.WithdrawConfirmText, Does.Contain("Tem certeza que deseja desistir da partida?"));
            Assert.That(session.Game.Journey.Withdrawn, Is.Empty, "Nothing changes before confirming.");
            BoardGameplayPreview.CaptureCurrent("withdraw-confirm");
            Button("CancelWithdrawButton").onClick.Invoke();
            Assert.That(controller.UI.WithdrawConfirmVisible, Is.False);
            Assert.That(controller.UI.PauseVisible && session.Game.StateMachine.CurrentState == GameState.Paused, Is.True, "Cancel keeps the pause.");
            Assert.That(session.Game.Journey.Withdrawn, Is.Empty);

            // Player 1 withdraws: three players go on.
            Button("WithdrawButton").onClick.Invoke();
            Assert.That(controller.UI.WithdrawConfirmText, Does.Contain("os outros jogadores continuarão normalmente"));
            Button("ConfirmWithdrawButton").onClick.Invoke();
            Assert.That(session.Game.Journey.IsWithdrawn(0), Is.True);
            Assert.That(controller.UI.PauseVisible, Is.False, "The pause closes.");
            Assert.That(session.Game.IsPlaying, Is.True);
            Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(1));
            Assert.That(session.Saves.Load().Data.withdrawnPlayers, Is.EqualTo(new[] { ids[0] }), "Saved at once.");
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "withdraw banner");
            Assert.That(controller.UI.TurnBannerText, Does.Contain(names[0] + " desistiu").And.Contain("Agora é a vez de " + names[1]));
            yield return ReadyFor(controller, 1);
            Assert.That(controller.BoardView.Pieces[0].IsWithdrawn, Is.True, "The piece is marked as out.");
            Assert.That(controller.UI.TeamProgressText, Does.Contain("0/3 chegaram"), "HUD: a withdrawal is not an arrival and leaves the total.");
            Assert.That(controller.UI.HudPlayerColor, Is.EqualTo(session.Game.Players.Players[1].Color), "HUD: the player pill takes the new active piece's colour.");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 5, 6, 7, 8 }), "Nobody moves.");

            // Player 2 withdraws mid-challenge, after a pair.
            yield return SolvePairs(controller.Challenge, 1);
            Button("PauseButton").onClick.Invoke();
            Assert.That(controller.UI.PauseFrameColor, Is.EqualTo(GameplayUI.PauseFrameTone(session.Game.Players.Players[1].Color)));
            Button("WithdrawButton").onClick.Invoke();
            Button("ConfirmWithdrawButton").onClick.Invoke();
            yield return ReadyFor(controller, 2);
            Assert.That(session.Game.TryGetChallengeState(ids[1], out _), Is.False, "The withdrawn player's challenge is dropped.");
            Assert.That(controller.Challenge.MatchedPairs, Is.Zero, "Player 3 gets their own challenge.");

            // Withdrawn players never get the turn again.
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 3);
            yield return Miss(controller.Challenge);
            yield return ReadyFor(controller, 2);

            // Player 3 withdraws: player 4 is the only one left and wins.
            Button("PauseButton").onClick.Invoke();
            Button("WithdrawButton").onClick.Invoke();
            Assert.That(controller.UI.WithdrawConfirmText, Does.Contain(names[3]).And.Contain("vence a partida"));
            Button("ConfirmWithdrawButton").onClick.Invoke();
            Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished), "The match ends at once.");
            yield return WaitUntil(() => controller.UI.CompletionVisible, "last standing wins");
            Assert.That(session.Game.LastStandingPlayer.Id, Is.EqualTo(ids[3]));
            Assert.That(session.Game.PlacementOf(ids[3]), Is.EqualTo(1));
            Assert.That(controller.UI.CompletionRanking, Is.EqualTo(new[] { names[3], names[0], names[1], names[2] }), "Winner first, then who withdrew.");
            Assert.That(controller.UI.CompletionPlacements, Is.EqualTo(new[] { 1, 0, 0, 0 }), "0 = Desistiu.");
            Assert.That(controller.UI.CompletionMessageText, Is.EqualTo("Parabéns, <b>" + names[3] + "</b>! Você venceu a partida!"));
            Assert.That(controller.UI.CompletionCaptionText, Does.Contain("Vitória por desistência").And.Not.Contain("último"),
                "A win by withdrawal, never \"last\".");
            SaveData saved = session.Saves.Load().Data;
            Assert.That(saved.checkpoint, Is.EqualTo("board-finished"));
            Assert.That(saved.lastStanding, Is.EqualTo(ids[3]));
            Assert.That(saved.withdrawnPlayers, Is.EqualTo(new[] { ids[0], ids[1], ids[2] }));
            BoardGameplayPreview.CaptureCurrent("completed-last-standing");
            Button("FinishReturnButton").onClick.Invoke();
        }

        /// <summary>Pairs of the house-6 challenge of the special-cards flow (checked again at house 7).</summary>
        private string[] shuffleHouseConnections = new string[0];

        private string SavedState(string[] ids, int player, int house)
            => session.Saves.Load().Data.specialCards.Single(card => card.player == ids[player] && card.house == house).state;
        /// <summary>
        /// "Embaralhamento!" at house 6 (6 pairs + 1 empty card + the special card): one pair is already found and a single card is
        /// waiting. The waiting card turns face down, only the unmatched cards move (with an animation, input blocked),
        /// every association survives, the found pair stays where it was, and the same challenge is then solved.
        /// </summary>
        private IEnumerator ShuffleFlow(BoardGameplayController controller)
        {
            MemoryChallenge challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.Shuffle));
            Assert.That(challenge.SlotCount, Is.EqualTo(14), "6 pairs + 1 empty card + 1 special card: the shuffle card never adds a card.");
            // House 6 opens "Memória das Conexões": different cards, the explanation of each connection found.
            AssertConnectionPairs(challenge);
            Assert.That(controller.UI.ChallengeFeedbackText, Is.EqualTo(ChallengeMechanics.ConnectionsIntro));
            // The pairs of this challenge are in the player's own history from the moment they were dealt (and saved).
            string owner = session.Game.Turns.ActivePlayer.Id;
            shuffleHouseConnections = challenge.ConnectionPairIds.ToArray();
            Assert.That(shuffleHouseConnections.Length, Is.EqualTo(6));
            Assert.That(session.Game.ConnectionHistoryOf(owner), Is.SupersetOf(shuffleHouseConnections));
            Assert.That(session.Saves.Load().Data.connectionHistory.Single(entry => entry.player == owner).pairs, Is.SupersetOf(shuffleHouseConnections));
            yield return SolvePairs(challenge, 1);
            CardData found = challenge.Session.Cards.First(card => card.IsMatched).Data;
            Assert.That(challenge.ConnectionBank.TryGetPair(found.AssociationId, out ConnectionCardBank.Pair foundPair), Is.True);
            Assert.That(controller.UI.ConnectionInsightVisible, Is.True, "The explanation appears after the connection is found.");
            Assert.That(controller.UI.ConnectionInsightTitle, Is.EqualTo(foundPair.Title));
            Assert.That(controller.UI.ConnectionInsightText, Is.EqualTo(foundPair.explanation), "The explanation of that very pair.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "A connection found keeps the turn.");
            BoardGameplayPreview.CaptureCurrent("connections-insight");
            int waiting = challenge.Session.Cards.Select((card, index) => new { card, index }).First(item => !item.card.IsMatched).index;
            ClickCard(challenge, waiting);
            yield return WaitUntil(() => !challenge.IsResolving, "waiting card flip");

            MemoryCardUI[] views = challenge.GetComponentsInChildren<MemoryCardUI>();
            int specialSlot = challenge.SpecialSlot;
            MemoryCardUI specialView = views.First(view => view.Index == specialSlot);
            var matchedSlots = Enumerable.Range(0, challenge.Session.Cards.Count).Where(i => challenge.Session.Cards[i].IsMatched)
                .ToDictionary(i => i, i => challenge.SlotOf(i));
            var before = Enumerable.Range(0, challenge.Session.Cards.Count).ToDictionary(i => i, i => challenge.SlotOf(i));
            string[] lookBefore = Enumerable.Range(0, challenge.SlotCount).Select(slot => Look(challenge, slot)).ToArray();
            int[] siblingBefore = Enumerable.Range(0, challenge.SlotCount).Select(slot => views.First(view => view.Index == slot).transform.GetSiblingIndex()).ToArray();
            int[] housesBefore = session.Game.Journey.Houses.ToArray();

            ClickSlot(challenge, specialSlot);
            yield return WaitUntil(() => challenge.IsShuffling, "shuffle start");
            Assert.That(controller.UI.ChallengeFeedbackText, Is.EqualTo(SpecialCardPresentation.ShuffleMessage));
            Assert.That(challenge.Session.Cards[waiting].IsFaceUp, Is.False, "The waiting card is turned back before anything moves.");
            Assert.That(challenge.Session.HasPendingSelection, Is.False, "Nothing waits for a card that moves.");
            Assert.That(challenge.TrySelect(challenge.SlotOf(waiting)), Is.False, "No clicks while the cards move.");
            Assert.That(session.Saves.Load().Data.specialCards.Single(card => card.house == 6).state, Is.EqualTo("Activated"), "Consumed and saved at once.");
            yield return new WaitForSecondsRealtime(.55f);
            BoardGameplayPreview.CaptureCurrent("special-shuffle-moving");
            Assert.That(challenge.IsShuffling, Is.True, "A visible animation, not an instant swap.");
            yield return WaitUntil(() => !challenge.IsShuffling && !challenge.IsLocked && !controller.IsTransitioning, "shuffle end");
            BoardGameplayPreview.CaptureCurrent("special-shuffle-done");

            // Logical state: same cards, same pairs, found pair untouched, everything else really moved.
            Assert.That(challenge.SlotCount, Is.EqualTo(14));
            Assert.That(challenge.PairCount, Is.EqualTo(6), "Same number of pairs to win.");
            Assert.That(challenge.MatchedPairs, Is.EqualTo(1), "Found pairs stay found.");
            foreach (var pair in matchedSlots) Assert.That(challenge.SlotOf(pair.Key), Is.EqualTo(pair.Value), "Found pairs never move.");
            Assert.That(challenge.SpecialSlot, Is.EqualTo(specialSlot), "The used special card stays where it was.");
            Assert.That(views.First(view => view.Index == specialSlot), Is.SameAs(specialView));
            int[] slots = Enumerable.Range(0, challenge.Session.Cards.Count).Select(challenge.SlotOf).ToArray();
            Assert.That(slots.Distinct().Count(), Is.EqualTo(slots.Length), "One slot per card: no duplicates, none lost.");
            Assert.That(slots.All(slot => challenge.SessionIndexOf(slot) >= 0 && challenge.KindOf(slot) == MemoryCardKind.Normal), Is.True);
            Assert.That(Enumerable.Range(0, challenge.Session.Cards.Count).Where(i => !challenge.Session.Cards[i].IsMatched)
                .All(i => challenge.SlotOf(i) != before[i]), Is.True, "Every card still in play changed place.");
            string[] lookAfter = Enumerable.Range(0, challenge.SlotCount).Select(slot => Look(challenge, slot)).ToArray();
            Assert.That(lookAfter, Is.Not.EqualTo(lookBefore), "The arrangement really changed.");
            Assert.That(lookAfter.OrderBy(item => item), Is.EqualTo(lookBefore.OrderBy(item => item)), "Same cards, only in other places.");
            Assert.That(challenge.LastShuffleCount, Is.EqualTo(11), "The 10 unmatched cards and the hidden empty card moved.");
            // Views: each card shows its own data, reports its new slot, and rests exactly in its grid cell.
            views = challenge.GetComponentsInChildren<MemoryCardUI>();
            Assert.That(views.Select(view => view.Index).Distinct().Count(), Is.EqualTo(challenge.SlotCount), "No duplicated card on screen.");
            foreach (MemoryCardUI view in views)
            {
                var rect = (RectTransform)view.transform;
                Assert.That(Vector2.Distance(rect.anchoredPosition, challenge.Layout.Position(view.Index)), Is.LessThan(.5f), "Back at rest in its cell.");
                Assert.That(rect.localScale.x, Is.EqualTo(challenge.Layout.Scale).Within(.001f), "Back to its normal size.");
                int index = challenge.SessionIndexOf(view.Index);
                if (index >= 0) Assert.That(view.FaceText, Is.EqualTo(challenge.Session.Cards[index].Data.DisplayName));
            }
            Assert.That(Enumerable.Range(0, challenge.SlotCount).Select(slot => views.First(view => view.Index == slot).transform.GetSiblingIndex()),
                Is.EqualTo(siblingBefore), "Each slot keeps its place in the hierarchy once the cards have landed.");
            AssertCardsInsidePanel(controller);
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(housesBefore), "Nobody moves.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "The turn stays.");
            Assert.That(session.Game.Turns.Phase, Is.EqualTo(TurnPhase.Challenge), "Same challenge, not restarted.");
            yield return Solve(challenge);
        }

        /// <summary>What a slot shows: a pair's association, an empty card or a special card.</summary>
        private static string Look(MemoryChallenge challenge, int slot)
        {
            int index = challenge.SessionIndexOf(slot);
            return index >= 0 ? challenge.Session.Cards[index].Data.AssociationId : challenge.KindOf(slot).ToString();
        }

        /// <summary>Solo: "Volte uma casa!" at house 7 sends the piece to 6 and opens a new challenge there.</summary>
        private IEnumerator SoloBackFlow()
        {
            yield return ContinueWith(new[] { 7 }, 0, new[] { (0, 7, "BackOneHouse") });
            BoardGameplayController controller = Controller();
            yield return Ready(controller);
            MemoryChallenge challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.BackOneHouse));
            string[] house7 = challenge.ConnectionPairIds.ToArray();
            yield return SolvePairs(challenge, 2);
            int score = session.Game.Scores.Score;
            ClickSlot(challenge, challenge.SpecialSlot);
            yield return WaitUntil(() => controller.IsTransitioning, "solo back start");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 6 }));
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "solo penalty banner");
            Assert.That(controller.UI.TurnBannerText, Does.Contain("Novo desafio na casa 6"));
            Assert.That(controller.BoardView.IsMoving, Is.False, "The next challenge waits for the piece to stop.");
            yield return Ready(controller);
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero);
            Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(6), "A new challenge at the destination house.");
            Assert.That(controller.Challenge.MatchedPairs, Is.Zero, "A fresh challenge, not the ended one.");
            Assert.That(controller.Challenge.SpecialSlot, Is.EqualTo(-1), "The used card does not chain into another one.");
            // The step back opens a new connections challenge: none of the ended challenge's pairs is dealt again.
            Assert.That(house7.Length, Is.GreaterThan(0));
            Assert.That(controller.Challenge.ConnectionPairIds.Intersect(house7), Is.Empty, "No pair of the ended challenge comes back.");
            Assert.That(session.Game.ConnectionHistoryOf(session.Game.Players.Players[0].Id), Is.SupersetOf(house7).And.SupersetOf(controller.Challenge.ConnectionPairIds));
            Assert.That(session.Game.Scores.Score, Is.EqualTo(score), "No points for the ended challenge.");
            Assert.That(controller.BoardView.PieceHouse(session.Game.Players.Players[0].Id), Is.EqualTo(6));
            Assert.That(session.Saves.Load().Data.players.Single().house, Is.EqualTo(6));
            yield return SaveAndExit();
        }

        /// <summary>Finds <paramref name="count"/> pairs of the running challenge.</summary>
        private IEnumerator SolvePairs(MemoryChallenge challenge, int count)
        {
            var groups = challenge.Session.Cards.Select((card, index) => new { card, index })
                .Where(item => !item.card.IsMatched).GroupBy(item => item.card.Data.AssociationId).Take(count)
                .Select(group => group.Select(item => item.index).ToArray()).ToArray();
            foreach (int[] pair in groups)
            {
                yield return WaitUntil(() => !challenge.IsResolving, "ready for pair");
                ClickCard(challenge, pair[0]);
                yield return WaitUntil(() => !challenge.IsResolving, "card flip");
                ClickCard(challenge, pair[1]);
            }
            yield return WaitUntil(() => !challenge.IsResolving, "pairs found");
        }

        /// <summary>Second player's grid when their turn ended on an empty card (checked when it comes back).</summary>
        private string[] secondPlayerGrid;

        /// <summary>
        /// House 1, two players. Two pairs in a row keep the turn; a wrong pair is shown (pause freezes it), turned
        /// back, and only then the turn passes with "Quase! Agora é a vez de ..."; the second player's empty card
        /// (after a normal card, which is turned back first) passes the turn again; the first player gets their own
        /// grid back exactly as they left it.
        /// </summary>
        private IEnumerator TwoPlayerTurnsFlow(BoardGameplayController controller, string[] names, string[] ids)
        {
            MemoryChallenge challenge = controller.Challenge;
            yield return SolvePairs(challenge, 1);
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "A pair found keeps the turn.");
            Assert.That(controller.UI.ChallengeVisible && !controller.IsTransitioning, Is.True);
            yield return SolvePairs(challenge, 1);
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "Two pairs in a row keep the turn.");
            Assert.That(challenge.MatchedPairs, Is.EqualTo(2));
            Assert.That(ChallengeRecords.MatchedPairs(session.Saves.Load().Data.challenges.Single(record => record.player == ids[0])), Is.EqualTo(2), "Every pair found is saved at once.");

            int[] open = challenge.Session.Cards.Select((card, index) => new { card, index }).Where(item => !item.card.IsMatched).Select(item => item.index).ToArray();
            int first = open[0];
            int other = open.First(i => challenge.Session.Cards[i].Data.AssociationId != challenge.Session.Cards[first].Data.AssociationId);
            ClickCard(challenge, first);
            yield return WaitUntil(() => !challenge.IsResolving, "first reveal");
            AssertCardNameReadable(challenge, first);
            ClickCard(challenge, other);
            Assert.That(challenge.Session.HasPendingMismatch, Is.True);
            Button("ChallengePauseButton").onClick.Invoke();
            Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Paused));
            Assert.That(challenge.TrySelect(challenge.SlotOf(open.Last())), Is.False);
            BoardGameplayPreview.CaptureCurrent("pause");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(challenge.Session.HasPendingMismatch, Is.True, "Pause freezes the mismatch timer.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "The turn only passes once the cards are face down again.");
            Button("ResumeButton").onClick.Invoke();
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "miss banner");
            Assert.That(challenge.Session.Cards[first].IsFaceUp || challenge.Session.Cards[other].IsFaceUp, Is.False, "The wrong pair was turned back first.");
            Assert.That(controller.UI.TurnBannerText, Does.Contain("Quase!").And.Contain("Agora é a vez de " + names[1]));
            BoardGameplayPreview.CaptureCurrent("miss-banner");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 1, 1 }), "A miss never moves a piece.");
            string[] firstPlayerGrid = GridSignature(challenge);
            Assert.That(ChallengeRecords.MatchedPairs(session.Saves.Load().Data.challenges.Single(record => record.player == ids[0])), Is.EqualTo(2), "The found pairs are kept (and saved).");
            yield return ReadyFor(controller, 1);
            challenge = controller.Challenge;
            Assert.That(challenge.MatchedPairs, Is.Zero, "The second player gets their own challenge.");

            // An empty card ends the attempt: the normal card waiting for its partner is turned back first.
            ClickCard(challenge, 0);
            yield return WaitUntil(() => !challenge.IsResolving, "normal card before the empty card");
            int empty = challenge.EmptySlots.First();
            ClickSlot(challenge, empty);
            Assert.That(controller.UI.ChallengeFeedbackText, Does.StartWith("Nada por aqui!"));
            Assert.That(challenge.TrySelect(challenge.SlotOf(1)), Is.False, "No more clicks once the attempt ended.");
            Assert.That(challenge.TrySelect(empty), Is.False, "The empty card acts only once.");
            // Committed at once (the animation only follows): the turn already belongs to the next player, and the save
            // already holds the used empty card in this player's challenge.
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "The turn passed as soon as the empty card was revealed.");
            SaveData atReveal = session.Saves.Load().Data;
            Assert.That(atReveal.activePlayerIndex, Is.Zero, "And it was saved.");
            Assert.That(atReveal.challenges.Single(record => record.player == ids[1]).slots[empty].done, Is.True, "The used empty card is saved as used.");
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "empty card banner");
            Assert.That(controller.UI.TurnBannerText, Does.Contain("Nada por aqui!").And.Contain("Agora é a vez de " + names[0]));
            Assert.That(challenge.Session.Cards[0].IsFaceUp, Is.False, "The waiting card was turned back before the turn ended.");
            Assert.That(challenge.IsEmptyRevealed(empty), Is.True);
            secondPlayerGrid = GridSignature(challenge);
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 1, 1 }), "No penalty: nobody moves.");

            yield return ReadyFor(controller, 0);
            challenge = controller.Challenge;
            Assert.That(GridSignature(challenge), Is.EqualTo(firstPlayerGrid), "The first player resumes the same grid with the same pairs found.");
            Assert.That(challenge.MatchedPairs, Is.EqualTo(2));
            Assert.That(session.Game.Turns.ChallengeHouse, Is.EqualTo(1));
            AssertCardsInsidePanel(controller);
            BoardGameplayPreview.CaptureCurrent("resumed-challenge");
        }

        /// <summary>Exactly what the grid holds: each slot's card (or kind) and whether it is found/used.</summary>
        private static string[] GridSignature(MemoryChallenge challenge)
            => Enumerable.Range(0, challenge.SlotCount).Select(slot =>
            {
                int index = challenge.SessionIndexOf(slot);
                if (index >= 0) return challenge.Session.Cards[index].Data.Id + (challenge.Session.Cards[index].IsMatched ? "*" : string.Empty);
                bool used = challenge.KindOf(slot) == MemoryCardKind.Empty ? challenge.IsEmptyRevealed(slot) : challenge.SpecialRevealed;
                return challenge.KindOf(slot) + (used ? "*" : string.Empty);
            }).ToArray();

        /// <summary>Picks two cards of different pairs (a wrong attempt).</summary>
        private IEnumerator Miss(MemoryChallenge challenge)
        {
            yield return WaitUntil(() => !challenge.IsResolving, "ready to miss");
            var open = challenge.Session.Cards.Select((card, index) => new { card, index }).Where(item => !item.card.IsMatched).ToArray();
            int first = open[0].index;
            int other = open.First(item => item.card.Data.AssociationId != open[0].card.Data.AssociationId).index;
            ClickCard(challenge, first);
            yield return WaitUntil(() => !challenge.IsResolving, "miss: first card");
            ClickCard(challenge, other);
            Assert.That(challenge.Session.HasPendingMismatch, Is.True, "A wrong pair.");
        }

        /// <summary>
        /// Empty cards at house 1: revealed after a normal card they are not an attempt (no mismatch, the normal card
        /// stays selected), two of them never form a pair, nothing moves and the turn stays. They remain shown as
        /// empty and cannot be activated again; the selected card still finds its partner.
        /// </summary>
        private IEnumerator EmptyCardsFlow(BoardGameplayController controller)
        {
            MemoryChallenge challenge = controller.Challenge;
            int[] empties = challenge.EmptySlots.ToArray();
            int[] housesBefore = session.Game.Journey.Houses.ToArray();
            int scoreBefore = session.Game.Scores.Score;
            Assert.That(empties.Length, Is.EqualTo(2));
            Assert.That(empties.All(slot => challenge.KindOf(slot) == MemoryCardKind.Empty && challenge.SessionIndexOf(slot) == -1), Is.True, "Empty cards never reach MemorySession.");
            int partner = Enumerable.Range(1, challenge.Session.Cards.Count - 1).First(i => challenge.Session.Cards[i].Data.AssociationId == challenge.Session.Cards[0].Data.AssociationId);

            ClickCard(challenge, 0);
            yield return WaitUntil(() => !challenge.IsResolving, "normal card before an empty card");
            ClickSlot(challenge, empties[0]);
            Assert.That(challenge.IsEmptyRevealed(empties[0]), Is.True);
            Assert.That(controller.UI.ChallengeFeedbackText, Is.EqualTo(MemoryChallenge.EmptyCardFeedback));
            yield return WaitUntil(() => !challenge.IsResolving, "empty card flip");
            BoardGameplayPreview.CaptureCurrent("empty-card");
            Assert.That(challenge.Session.HasPendingMismatch, Is.False, "An empty card is not a wrong pair.");
            Assert.That(challenge.Session.Cards[0].IsFaceUp && !challenge.Session.Cards[0].IsMatched, Is.True, "The normal card stays selected.");
            Assert.That(challenge.MatchedPairs, Is.Zero, "An empty card is not a pair.");
            Assert.That(challenge.TrySelect(empties[0]), Is.False, "An empty card is revealed only once.");

            ClickSlot(challenge, empties[1]);
            yield return WaitUntil(() => !challenge.IsResolving, "second empty card");
            Assert.That(challenge.RevealedEmptyCount, Is.EqualTo(2));
            Assert.That(challenge.MatchedPairs, Is.Zero, "Two empty cards never pair with each other.");
            Assert.That(challenge.Session.HasPendingMismatch, Is.False);
            Assert.That(challenge.IsLocked || controller.IsTransitioning, Is.False, "No effect and no movement.");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(housesBefore), "No piece moves.");
            Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "No penalty: the turn stays.");
            Assert.That(session.Game.Scores.Score, Is.EqualTo(scoreBefore));

            MemoryCardUI[] views = challenge.GetComponentsInChildren<MemoryCardUI>();
            foreach (int slot in empties)
            {
                MemoryCardUI view = views.First(item => item.Index == slot);
                Assert.That(view.IsEmpty && view.IsFaceUp, Is.True, "A revealed empty card stays shown as empty.");
                // The "Carta Vazia" art is the whole face: no "Nada aqui" caption (nor any other text) over it.
                Assert.That(view.ShowsEmptyArt, Is.True, "The empty card shows the \"Carta Vazia\" art.");
                Assert.That(view.FaceText, Is.EqualTo(MemoryCardUI.EmptyArtCaption));
                Assert.That(view.GetComponentsInChildren<TMP_Text>().Any(item => item.name == "Caption"), Is.False, "No old caption over the art.");
                Assert.That(view.GetComponentsInChildren<TMP_Text>().Any(item => item.name == "CardName"), Is.False, "No association name on an empty card.");
            }

            ClickCard(challenge, partner);
            yield return WaitUntil(() => !challenge.IsResolving, "pair after the empty cards");
            Assert.That(challenge.MatchedPairs, Is.EqualTo(1), "The selected card still finds its partner.");
        }

        /// <summary>
        /// "Começar de novo?": the yellow header sparkles sit beside the title, never on its letters, and stay inside
        /// the frame; the title stays centred and on one line.
        /// </summary>
        private static void AssertConfirmationTitleClear()
        {
            TMP_Text title = Root().GetComponentsInChildren<TMP_Text>(true).First(label => label.text == "Começar de novo?");
            Canvas.ForceUpdateCanvases();
            title.ForceMeshUpdate();
            Assert.That(title.textInfo.lineCount, Is.EqualTo(1), "The title stays on one line.");
            Bounds bounds = title.textBounds;
            Vector3 min = title.transform.TransformPoint(bounds.min), max = title.transform.TransformPoint(bounds.max);
            var text = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            Rect card = ScreenRect((RectTransform)title.transform.parent);
            Assert.That(Mathf.Abs(text.center.x - card.center.x), Is.LessThan(4f), "The title stays centred.");
            foreach (string name in new[] { "SparkleLeft", "SparkleRight" })
            {
                var sparkle = title.transform.parent.Find(name) as RectTransform;
                Assert.That(sparkle, Is.Not.Null, name + " exists.");
                Rect rect = ScreenRect(sparkle);
                Assert.That(rect.Overlaps(text), Is.False, name + " must not cover the letters.");
                float gap = name == "SparkleLeft" ? text.xMin - rect.xMax : rect.xMin - text.xMax;
                Assert.That(gap, Is.GreaterThanOrEqualTo(2f), name + " keeps a clear margin from the title.");
                Assert.That(card.Contains(rect.min) && card.Contains(rect.max), Is.True, name + " stays inside the frame.");
            }
        }

        /// <summary>
        /// "Preparar partida" count line: the sentence about who plays sits on one line inside its pill, centred, with
        /// padding on both sides and at a readable size.
        /// </summary>
        private static void AssertCountMessage(string expected)
        {
            TMP_Text label = Root().GetComponentsInChildren<TMP_Text>(true).First(item => item.name == "PlayerCount");
            Assert.That(label.text, Is.EqualTo(expected));
            Canvas.ForceUpdateCanvases();
            label.ForceMeshUpdate();
            Rect pill = ScreenRect(Find("CountInfo"));
            float unit = pill.height / 48f; // canvas units -> screen pixels (the pill is 48 units tall)
            Bounds bounds = label.textBounds;
            Vector3 min = label.transform.TransformPoint(bounds.min), max = label.transform.TransformPoint(bounds.max);
            Assert.That(label.textInfo.lineCount, Is.EqualTo(1), expected + " stays on one line.");
            Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(18f), expected + " keeps a readable size.");
            Assert.That(min.x - pill.xMin, Is.GreaterThanOrEqualTo(16f * unit), expected + ": padding on the left.");
            Assert.That(pill.xMax - max.x, Is.GreaterThanOrEqualTo(16f * unit), expected + ": padding on the right.");
            Assert.That(Mathf.Abs((min.x + max.x) * .5f - pill.center.x), Is.LessThan(3f * unit), expected + " stays centred.");
        }

        private static void AssertGrid(MemoryChallenge challenge, int columns, int rows, float minScale = 1f)
        {
            Assert.That(challenge.Layout.Columns, Is.EqualTo(columns));
            Assert.That(challenge.Layout.Rows, Is.EqualTo(rows));
            Assert.That(challenge.Layout.Scale, Is.GreaterThanOrEqualTo(minScale), "Cards stay readable (at least " + minScale * 100f + "% of their authored size).");
        }

        /// <summary>
        /// "Preparar partida": the three difficulty cards sit inside the "Dificuldade" section, below "Quantos vão
        /// jogar?", one under the other without overlapping; each title and description stays on one line inside its
        /// card; only the chosen one shows the check; and the panel (with 1 to 6 player cards) stays on screen.
        /// </summary>
        private static void AssertDifficultySelector(GameDifficulty selected, int count)
        {
            Canvas.ForceUpdateCanvases();
            Rect column = ScreenRect(Find("DifficultyColumn"));
            Rect counter = ScreenRect(Find("QuantityColumn"));
            Rect previous = default;
            foreach (GameDifficulty value in GameDifficulties.Selectable)
            {
                var card = (RectTransform)Button("DifficultyOption_" + value).transform;
                Rect rect = ScreenRect(card);
                Assert.That(column.Contains(rect.min) && column.Contains(rect.max), Is.True, value + " stays inside the difficulty section.");
                Assert.That(rect.yMax, Is.LessThanOrEqualTo(counter.yMin + .5f), value + " sits below the player count.");
                if (previous != default) Assert.That(rect.Overlaps(previous), Is.False, "Options never overlap.");
                previous = rect;
                foreach (TMP_Text label in card.GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.textInfo.lineCount, Is.EqualTo(1), label.text + " stays on one line.");
                    Bounds bounds = label.textBounds;
                    Vector3 min = label.transform.TransformPoint(bounds.min), max = label.transform.TransformPoint(bounds.max);
                    Assert.That(min.x >= rect.xMin && max.x <= rect.xMax, Is.True, label.text + " fits its card.");
                    Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(17f), label.text + " keeps a readable size.");
                }
                Assert.That(card.Find("Visual/Check").gameObject.activeSelf, Is.EqualTo(value == selected), "Only the chosen option is marked.");
            }
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            Rect panel = ScreenRect(Find("SetupPanel"));
            // Half a pixel of tolerance: Rect.Contains excludes the max edge, and the panel may rest exactly on it.
            Assert.That(Inside(screen, panel), Is.True, "The setup panel fits the screen with " + count + " players.");
            Rect start = ScreenRect((RectTransform)Button("StartButton").transform);
            Assert.That(Inside(screen, start), Is.True, "Iniciar stays reachable.");
        }

        private static void ClickSlot(MemoryChallenge challenge, int slot)
        {
            Canvas.ForceUpdateCanvases();
            MemoryCardUI card = challenge.GetComponentsInChildren<MemoryCardUI>().First(item => item.Index == slot);
            Button button = card.GetComponentInChildren<Button>();
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }
        /// <summary>
        /// Rewrites the save with the given houses and, optionally, an exact individual distribution:
        /// (roster index of the owner, house, effect name), all pending.
        /// </summary>
        private IEnumerator ContinueWith(int[] houses, int active, (int player, int house, string type)[] specials = null)
        {
            SaveData data = session.Saves.Load().Data;
            // The houses are rewritten, so unfinished challenges of the old houses no longer apply.
            data.challenges = new System.Collections.Generic.List<SavedChallenge>();
            if (specials != null)
            {
                data.specialCardsPlanned = true;
                data.specialCards = specials.Select(card => new SavedSpecialCard
                {
                    player = data.players[card.player].id, house = card.house, type = card.type, state = "Pending"
                }).ToList();
            }
            for (int i = 0; i < houses.Length; i++) data.players[i].house = houses[i];
            data.activePlayerIndex = active;
            // Houses rewritten: the arrival order is derived again (arrived players in roster order), nobody withdrew.
            data.arrivalOrder = new System.Collections.Generic.List<string>();
            data.withdrawnPlayers = new System.Collections.Generic.List<string>();
            data.lastStanding = string.Empty;
            data.RefreshBoardSummary();
            Assert.That(session.Saves.TrySave(data, true, out string error), Is.True, error);
            Button("ContinueButton").onClick.Invoke();
            yield return WaitForScene("BoardGameplay");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(houses));
        }
        private IEnumerator Solve(MemoryChallenge challenge)
        {
            var groups = challenge.Session.Cards.Select((card, index) => new { card, index })
                .Where(item => !item.card.IsMatched).GroupBy(item => item.card.Data.AssociationId).Select(group => group.Select(item => item.index).ToArray()).ToArray();
            foreach (int[] pair in groups)
            {
                yield return WaitUntil(() => !challenge.IsResolving, "ready for pair");
                ClickCard(challenge, pair[0]);
                yield return WaitUntil(() => !challenge.IsResolving, "card flip");
                ClickCard(challenge, pair[1]);
            }
        }
        /// <summary>
        /// Houses 1-5: identical pairs of educational images (two copies of the same picture, distinct images per
        /// pair). Other houses: the previous card pool, untouched.
        /// </summary>
        private static void AssertEducationalPairs(MemoryChallenge challenge, bool expected)
        {
            var cards = challenge.Session.Cards.Select(card => card.Data).ToArray();
            // Educational cards: an original illustration (framed by the card) or a complete card picture.
            Assert.That(cards.All(card => (card.IllustratedFace || (card.FullCardArt && !ConnectionCardBank.IsConnectionCard(card))) == expected), Is.True,
                expected ? "Houses 1-5 use the educational cards." : "Houses 6-15 keep their cards.");
            if (!expected) return;
            var pairs = cards.GroupBy(card => card.AssociationId).ToArray();
            Assert.That(pairs.All(pair => pair.Count() == 2 && pair.Select(card => card.Image).Distinct().Count() == 1), Is.True, "Each pair is two copies of one image.");
            Assert.That(pairs.Select(pair => pair.First().Image).Distinct().Count(), Is.EqualTo(pairs.Length), "No image repeated across pairs.");
            Assert.That(challenge.IsEducationalChallenge && challenge.TracksPairHistory, Is.True, "Houses 1-5 feed the player's history.");
            Assert.That(challenge.ConnectionPairIds.Count, Is.EqualTo(pairs.Length));
            Assert.That(challenge.ConnectionPairIds.All(id => id.StartsWith(EducationalCardBank.HistoryPrefix, System.StringComparison.Ordinal)), Is.True);
        }

        /// <summary>
        /// Houses 11-15: "Perguntas e Respostas". Each association is one question card and one answer card (never two
        /// questions), every association is a playable one of the bank, and all of them are in the player's history.
        /// </summary>
        private void AssertQuizPairs(MemoryChallenge challenge, string playerId)
        {
            Assert.That(challenge.IsQuizChallenge, Is.True, "Houses 11-15 use the question and answer cards.");
            var cards = challenge.Session.Cards.Select(card => card.Data).ToArray();
            Assert.That(cards.All(QuizCardBank.IsQuizCard), Is.True);
            var pairs = cards.GroupBy(card => card.AssociationId).ToArray();
            Assert.That(pairs.All(pair => pair.Count() == 2 && pair.Count(card => card.Role == CardRole.Question) == 1
                && pair.Count(card => card.Role == CardRole.Answer) == 1), Is.True, "A question and its answer.");
            Assert.That(pairs.All(pair => challenge.QuizBank.TryGetPair(pair.Key, out _)), Is.True, "Only playable associations.");
            Assert.That(session.Game.ConnectionHistoryOf(playerId), Is.SupersetOf(challenge.ConnectionPairIds), "Recorded in the player's own history.");
        }

        /// <summary>
        /// Houses 6-10: "Memória das Conexões". Two different cards per pair (different ids and pictures), joined by
        /// the bank's explicit connection; the picture is the whole face, so no caption is drawn over it.
        /// </summary>
        private static void AssertConnectionPairs(MemoryChallenge challenge)
        {
            Assert.That(challenge.IsConnectionChallenge, Is.True, "Houses 6-10 use the connection cards.");
            var cards = challenge.Session.Cards.Select(card => card.Data).ToArray();
            Assert.That(cards.All(card => card.FullCardArt && !card.IllustratedFace && ConnectionCardBank.IsConnectionCard(card)), Is.True);
            var pairs = cards.GroupBy(card => card.AssociationId).ToArray();
            Assert.That(pairs.All(pair => pair.Count() == 2 && pair.Select(card => card.Image).Distinct().Count() == 2), Is.True, "Each pair is two different cards.");
            Assert.That(pairs.All(pair => challenge.ConnectionBank.TryGetPair(pair.Key, out _)), Is.True, "Every pair is a defined connection.");
            MemoryCardUI[] views = challenge.GetComponentsInChildren<MemoryCardUI>();
            foreach (MemoryCardUI view in views.Where(view => challenge.SessionIndexOf(view.Index) >= 0 && view.IsFaceUp))
            {
                Assert.That(view.ShowsFullArt, Is.True, "A revealed connection card shows its own art.");
                Assert.That(view.GetComponentsInChildren<TMP_Text>(false).Any(label => label.name == "CardName"), Is.False, "No second caption over the art.");
            }
        }

        /// <summary>
        /// A revealed card shows its name: active label, the card's text, a readable size, inside its pill, and
        /// drawn from its own font atlas (the smudged names came from a material bound to another font's atlas).
        /// </summary>
        private static void AssertCardNameReadable(MemoryChallenge challenge, int sessionIndex)
        {
            int slot = challenge.SlotOf(sessionIndex);
            MemoryCardUI card = challenge.GetComponentsInChildren<MemoryCardUI>().First(item => item.Index == slot);
            TMP_Text label = card.GetComponentsInChildren<TMP_Text>(true).First(item => item.name == "CardName");
            CardData shown = challenge.Session.Cards[sessionIndex].Data;
            if (shown.Role != CardRole.None)
            {
                // A question or an answer: its own text under its illustration, readable, no other caption.
                TMP_Text text = card.GetComponentsInChildren<TMP_Text>(true).First(item => item.name == "QuizText");
                text.ForceMeshUpdate();
                Assert.That(card.ShowsQuizFace && text.gameObject.activeInHierarchy, Is.True, "The question/answer face is shown.");
                Assert.That(text.text, Is.EqualTo(QuizCardBank.ForDisplay(shown.DisplayName)));
                Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(14f), "Readable size.");
                Assert.That(text.isTextOverflowing, Is.False, "Never cut.");
                Assert.That(label.gameObject.activeInHierarchy, Is.False, "No second caption.");
                return;
            }
            if (shown.FullCardArt)
            {
                // A complete card picture carries its own name: shown as it is, never with a second caption over it.
                Assert.That(card.ShowsFullArt, Is.True, "The card's own art is shown.");
                Assert.That(label.gameObject.activeInHierarchy, Is.False, "No second caption.");
                Assert.That(card.FaceText, Is.EqualTo(challenge.Session.Cards[sessionIndex].Data.DisplayName));
                return;
            }
            label.ForceMeshUpdate();
            Assert.That(label.gameObject.activeInHierarchy, Is.True, "The name is shown on the revealed card.");
            Assert.That(label.text, Is.EqualTo(challenge.Session.Cards[sessionIndex].Data.DisplayName));
            Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(16f), "Readable size.");
            // Glyph bounds may overhang the label's layout box by a unit (TMP lays out by advance), so the check is
            // against the white pill the child actually sees, with clear air on both sides.
            var pill = (RectTransform)label.transform.parent;
            Bounds bounds = label.textBounds;
            float left = pill.InverseTransformPoint(label.transform.TransformPoint(bounds.min)).x;
            float right = pill.InverseTransformPoint(label.transform.TransformPoint(bounds.max)).x;
            Assert.That(left - pill.rect.xMin, Is.GreaterThanOrEqualTo(4f), "The name fits its pill (left).");
            Assert.That(pill.rect.xMax - right, Is.GreaterThanOrEqualTo(4f), "The name fits its pill (right).");
            Texture used = label.canvasRenderer.GetMaterial().GetTexture(ShaderUtilities.ID_MainTex);
            Assert.That(used, Is.EqualTo(label.font.atlasTexture), "The name is drawn from its own font atlas.");
            Assert.That(card.GetComponentsInChildren<TMP_Text>().Count(item => item.name == "Caption"), Is.Zero, "No second label on top of the name.");
        }

        /// <summary>Every visible card lies inside the challenge panel and no two cards overlap.</summary>
        private static void AssertCardsInsidePanel(BoardGameplayController controller)
        {
            Canvas.ForceUpdateCanvases();
            MemoryChallenge challenge = controller.Challenge;
            var panel = (RectTransform)challenge.transform.Find("Panel");
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            var panelRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            var rects = challenge.GetComponentsInChildren<MemoryCardUI>().Select(card =>
            {
                ((RectTransform)card.transform).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }).ToArray();
            Assert.That(rects.Length, Is.EqualTo(challenge.SlotCount));
            AssertHudLayout(controller);
            foreach (Rect rect in rects)
                Assert.That(panelRect.Contains(rect.min) && panelRect.Contains(rect.max), Is.True, "Cards must stay inside the panel.");
            for (int i = 0; i < rects.Length; i++)
                for (int j = i + 1; j < rects.Length; j++)
                    Assert.That(rects[i].Overlaps(rects[j]), Is.False, "Cards must not overlap.");
        }
        /// <summary>Clicks the card showing MemorySession card <paramref name="index"/> (grid slots also hold the special card).</summary>
        private static void ClickCard(MemoryChallenge challenge, int index)
        {
            Canvas.ForceUpdateCanvases();
            int slot = challenge.SlotOf(index);
            MemoryCardUI card = challenge.GetComponentsInChildren<MemoryCardUI>().First(item => item.Index == slot);
            Button button = card.GetComponentInChildren<Button>();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position),
                button = PointerEventData.InputButton.Left
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), "A card must receive pointer hits. slot=" + slot + " of " + challenge.SlotCount
                + " (" + challenge.Composition + "), pointer=" + pointer.position + ", screen=" + Screen.width + "x" + Screen.height
                + ", cardActive=" + card.gameObject.activeInHierarchy + ", cardScale=" + card.transform.lossyScale
                + ", locked=" + challenge.IsLocked + ", resolving=" + challenge.IsResolving);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(button.gameObject), "No overlay or decoration may block the card.");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(challenge.Session.Cards[index].IsFaceUp, Is.True, "The UI click must reach MemorySession.");
        }
        // "Ready" also waits for the card deal animation: cards are not clickable while they pop in.
        private IEnumerator Ready(BoardGameplayController controller)
            => WaitUntil(() => controller.UI.ChallengeVisible && !controller.IsTransitioning && controller.Challenge.Session != null && !controller.Challenge.IsResolving, "round ready");
        private IEnumerator ReadyFor(BoardGameplayController controller, int player)
            => WaitUntil(() => session.Game.Turns.ActiveIndex == player && controller.UI.ChallengeVisible && !controller.IsTransitioning && !controller.Challenge.IsResolving, "turn of player " + player);

        /// <summary>
        /// HUD row: bar and pause button side by side, inside the screen, same height; an open challenge panel
        /// stays entirely below the HUD and inside the screen.
        /// </summary>
        private static void AssertHudLayout(BoardGameplayController controller)
        {
            Canvas.ForceUpdateCanvases();
            Rect bar = ScreenRect(Find("InfoBar")), pause = ScreenRect(Find("PauseButton"));
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            Assert.That(bar.Overlaps(pause), Is.False, "HUD bar and pause button must not overlap.");
            foreach (Rect rect in new[] { bar, pause })
                Assert.That(screen.Contains(rect.min) && screen.Contains(rect.max), Is.True, "HUD must stay on screen.");
            Assert.That(pause.height, Is.EqualTo(bar.height).Within(1f), "HUD elements share one height.");
            foreach (string segment in new[] { "PlayerSegment", "HouseSegment", "TeamSegment" })
                Assert.That(bar.Contains(ScreenRect(Find(segment)).center), Is.True, segment + " belongs to the bar.");
            if (!controller.UI.ChallengeVisible) return;
            Rect panel = ScreenRect((RectTransform)controller.Challenge.transform.Find("Panel"));
            Assert.That(panel.yMax, Is.LessThanOrEqualTo(Mathf.Min(bar.yMin, pause.yMin) + .5f), "The challenge panel stays below the HUD.");
            Assert.That(screen.Contains(panel.min) && screen.Contains(panel.max), Is.True, "The challenge panel stays on screen.");
            Rect content = ScreenRect(Find("Content"));
            // Bounds of the layout itself (75% to 91% of the content: the widest only for the 24-card grids).
            Assert.That(panel.width / content.width, Is.InRange(ChallengePanelLayout.MinSize.x / ChallengePanelLayout.ContentWidth - .01f,
                ChallengePanelLayout.MaxSize.x / ChallengePanelLayout.ContentWidth + .005f), "The challenge uses most of the width.");
            Assert.That(panel.height / content.height, Is.InRange(.72f, .89f), "The challenge uses most of the height.");
        }
        private static bool Inside(Rect outer, Rect inner)
            => inner.xMin >= outer.xMin - .5f && inner.yMin >= outer.yMin - .5f && inner.xMax <= outer.xMax + .5f && inner.yMax <= outer.yMax + .5f;
        private static RectTransform Find(string name) => Root().GetComponentsInChildren<RectTransform>(true).First(item => item.name == name);
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
        private IEnumerator WaitForScene(string scene)
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == scene && session != null && !session.Loader.IsLoading, "scene " + scene);
            yield return null;
        }
        private IEnumerator WaitUntil(Func<bool> condition, string description)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition())
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    BoardGameplayPreview.CaptureCurrent("timeout");
                    var controller = Root().GetComponent<BoardGameplayController>();
                    Assert.Fail("Timeout: " + description + "; scene=" + SceneManager.GetActiveScene().name
                        + "; state=" + session.Game.StateMachine.CurrentState + "; houses=" + string.Join(",", session.Game.Journey.Houses)
                        + "; active=" + session.Game.Turns.ActiveIndex + "; phase=" + session.Game.Turns.Phase
                        + "; editorPaused=" + EditorApplication.isPaused + "; loading=" + session.Loader.IsLoading
                        + "; transitioning=" + controller?.IsTransitioning + "; moving=" + controller?.BoardView.IsMoving
                        + "; challenge=" + controller?.UI.ChallengeVisible + "; matched=" + controller?.Challenge.MatchedPairs);
                }
                yield return null;
            }
        }
        private void InjectSession(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu" || session != null) return;
            MenuSceneEntry entry = scene.GetRootGameObjects().Select(root => root.GetComponent<MenuSceneEntry>()).First(item => item != null);
            var serialized = new SerializedObject(entry);
            session = Object.Instantiate((MenuSession)serialized.FindProperty("sessionPrefab").objectReferenceValue);
            session.ConfigurePersistence(new SaveManager(directory)); session.BindScreen(entry);
            SceneManager.sceneLoaded -= InjectSession;
        }
        private static GameObject Root() => SceneManager.GetActiveScene().GetRootGameObjects().First(root => root.GetComponent<MenuSceneEntry>() != null);
        private static Button Button(string name) => Root().GetComponentsInChildren<Button>(true).First(button => button.name == name);
        private static BoardGameplayController Controller() => Root().GetComponent<BoardGameplayController>();
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            SceneManager.sceneLoaded -= InjectSession;
            if (Application.isPlaying) yield return new ExitPlayMode();
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory)) Directory.Delete(directory, true);
            session = null;
        }
    }
}
