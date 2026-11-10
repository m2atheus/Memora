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

        [UnityTest]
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
                    if (confirm.gameObject.activeInHierarchy) confirm.onClick.Invoke();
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
                for (int i = 2; i < 6; i++) Button("MorePlayersButton").onClick.Invoke();
                string[] all = selection.ReadSelections().ToArray();
                for (int i = 6; i > 2; i--) Button("FewerPlayersButton").onClick.Invoke();
                Assert.That(selection.ReadSelections(), Is.EqualTo(new[] { "purple", "orange" }));
                Assert.That(selection.Selection.OwnerOf(all[5]), Is.EqualTo(-1));
                if (count == 1) Button("FewerPlayersButton").onClick.Invoke();
                for (int i = 2; i < count; i++) Button("MorePlayersButton").onClick.Invoke();
                Assert.That(setup.PlayerCount, Is.EqualTo(count));
                Assert.That(selection.ReadSelections().Distinct().Count(), Is.EqualTo(count));
                var inputs = Root().GetComponentsInChildren<TMP_InputField>(true).OrderBy(item => item.name).ToArray();
                Assert.That(inputs.Count(item => item.transform.parent.gameObject.activeInHierarchy), Is.EqualTo(count), "Only the needed name fields are shown.");
                for (int i = 0; i < count; i++) inputs[i].text = names[i];
                yield return null;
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
                Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(8), "House 1 starts with initial difficulty (4 pairs).");
                Assert.That(controller.Challenge.SpecialSlot, Is.EqualTo(-1), "Houses 1 and 2 never hide special cards.");
                AssertEducationalPairs(controller.Challenge, true);
                BoardGameplayPreview.CaptureCurrent("memory-" + count);
                if (count == 2)
                {
                    MemoryChallenge challenge = controller.Challenge;
                    int other = Enumerable.Range(1, challenge.Session.Cards.Count - 1).First(i => challenge.Session.Cards[i].Data.AssociationId != challenge.Session.Cards[0].Data.AssociationId);
                    ClickCard(challenge, 0);
                    yield return WaitUntil(() => !challenge.IsResolving, "first reveal");
                    AssertCardNameReadable(challenge, 0);
                    ClickCard(challenge, other);
                    Assert.That(challenge.Session.HasPendingMismatch, Is.True);
                    Button("ChallengePauseButton").onClick.Invoke();
                    Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Paused));
                    Assert.That(challenge.TrySelect(0), Is.False);
                    BoardGameplayPreview.CaptureCurrent("pause");
                    yield return new WaitForSecondsRealtime(.35f);
                    Assert.That(challenge.Session.HasPendingMismatch, Is.True, "Pause freezes the mismatch timer.");
                    Button("ResumeButton").onClick.Invoke();
                    yield return WaitUntil(() => !challenge.Session.HasPendingMismatch && !challenge.IsResolving, "mismatch hide");
                    Assert.That(challenge.Session.Cards[0].IsFaceUp, Is.False);
                    Assert.That(session.Game.Turns.ActiveIndex, Is.Zero, "A mismatch never passes the turn.");
                }

                // First turn: only the first player's piece advances, and only after its animation.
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
                if (count > 1) Assert.That(controller.UI.TurnBannerText, Does.Contain("Agora é a vez de " + names[1]));
                else Assert.That(controller.UI.TurnBannerText, Does.Not.Contain("vez de"), "Solo never talks about passing the turn.");
                BoardGameplayPreview.CaptureCurrent("turn-banner-" + count);
                yield return Ready(controller);
                int[] afterFirst = Enumerable.Range(0, count).Select(i => i == 0 ? 2 : 1).ToArray();
                Assert.That(session.Game.Journey.Houses, Is.EqualTo(afterFirst), "Only the active player advanced.");
                Assert.That(controller.BoardView.Pieces.Select(p => controller.BoardView.PieceHouse(p.Player.Id)), Is.EqualTo(afterFirst));
                Assert.That(session.Game.Players.CurrentPlayerIndex, Is.EqualTo(count == 1 ? 0 : 1));
                CheckTurnHud(controller, count == 1 ? 0 : 1, names[count == 1 ? 0 : 1], count == 1 ? 2 : 1);
                Assert.That(session.Saves.Load().Data.players.Select(p => p.house), Is.EqualTo(afterFirst));

                if (count == 1)
                {
                    yield return SaveAndExit();
                    yield return ContinueWith(new[] { 14 }, 0);
                    controller = Controller();
                    yield return Ready(controller);
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(16), "House 14 uses advanced difficulty (8 pairs).");
                    AssertEducationalPairs(controller.Challenge, false);
                    AssertCardsInsidePanel(controller);
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => controller.UI.CompletionVisible, "solo finish");
                    Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 15 }));
                    Assert.That(session.Saves.Load().Data.checkpoint, Is.EqualTo("board-finished"));
                    BoardGameplayPreview.CaptureCurrent("completed-1");
                    Button("FinishReturnButton").onClick.Invoke();
                }
                else if (count == 2)
                {
                    // Second player's turn, then the order wraps back to the first player; both share house 2.
                    yield return Solve(controller.Challenge);
                    yield return ReadyFor(controller, 0);
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 2, 2 }));
                    Assert.That(controller.BoardView.Pieces.Select(p => p.NormalizedPosition).Distinct().Count(), Is.EqualTo(2), "Pieces sharing a house keep the group layout.");
                    // One player arrives first and is skipped while the other finishes the course.
                    yield return SaveAndExit();
                    yield return ContinueWith(new[] { 14, 13 }, 0);
                    controller = Controller();
                    yield return Ready(controller);
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => controller.UI.TurnBannerVisible, "arrival banner");
                    Assert.That(controller.UI.TurnBannerText, Does.Contain(names[0] + " chegou ao fim!"));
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
                    Assert.That(session.Game.Turns.ActiveIndex, Is.EqualTo(1));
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
                    yield return Solve(controller.Challenge);
                    yield return ReadyFor(controller, 1);
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(16), "House 11: advanced.");
                    AssertEducationalPairs(controller.Challenge, false);
                    Assert.That(controller.BoardView.Pieces[1].IsHighlighted, Is.True);
                    yield return Solve(controller.Challenge);
                    yield return ReadyFor(controller, 3);
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 5, 12, 15, 8 }), "The arrived third player is skipped.");
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(12), "House 8: intermediate.");
                    AssertEducationalPairs(controller.Challenge, false);
                    AssertCardsInsidePanel(controller);
                    yield return SaveAndExit();
                    yield return SpecialCardsFlow(names);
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
                    BoardGameplayPreview.CaptureCurrent("memory-6-hard");
                    yield return Solve(controller.Challenge);
                    yield return WaitUntil(() => controller.UI.CompletionVisible, "six-player finish");
                    Assert.That(session.Game.Journey.IsFinished, Is.True);
                    Assert.That(controller.BoardView.Pieces.Select(p => p.NormalizedPosition).Distinct().Count(), Is.EqualTo(6));
                    BoardGameplayPreview.CaptureCurrent("completed-6");
                    Button("FinishReturnButton").onClick.Invoke();
                }
                yield return WaitForScene("MainMenu");
                Assert.That(Resources.FindObjectsOfTypeAll<MenuSession>().Count(item => item.gameObject.scene.IsValid()), Is.EqualTo(1));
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
            yield return ContinueWith(new[] { 4, 11, 15, 8 }, 0, new SavedSpecialCard[]
            {
                new SavedSpecialCard { house = 4, type = "ForwardOneHouse" },
                new SavedSpecialCard { house = 8, type = "SkipTurn" },
                new SavedSpecialCard { house = 11, type = "BackOneHouse" }
            });
            BoardGameplayController controller = Controller();
            yield return Ready(controller);
            Assert.That(session.Game.SpecialCards.Count, Is.EqualTo(3), "Continue restores the saved cards instead of drawing new ones.");

            // Forward: a normal card is face up first; the special card does not count as the second pick.
            MemoryChallenge challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.ForwardOneHouse));
            Assert.That(challenge.SlotCount, Is.EqualTo(9), "4 pairs + 1 special card.");
            Assert.That(challenge.PairCount, Is.EqualTo(4), "The special card is not part of the pairs.");
            AssertCardsInsidePanel(controller);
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
            Assert.That(session.Saves.Load().Data.specialCards.Single(card => card.house == 4).consumed, Is.True, "Consumed and saved at once.");
            yield return Solve(challenge);
            yield return ReadyFor(controller, 1);
            Assert.That(session.Game.Journey.HouseOf(0), Is.EqualTo(6), "Bonus house and challenge advance, each counted once.");

            // Back: player 2 at house 11 returns to 10 and finishes the same challenge.
            challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.BackOneHouse));
            Assert.That(challenge.SlotCount, Is.EqualTo(17), "8 pairs + 1 special card.");
            AssertCardsInsidePanel(controller);
            BoardGameplayPreview.CaptureCurrent("special-17-cards");
            ClickSlot(challenge, challenge.SpecialSlot);
            yield return WaitUntil(() => controller.IsTransitioning, "back effect start");
            yield return WaitUntil(() => controller.UI.ChallengeVisible && !controller.IsTransitioning, "back effect");
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 6, 10, 15, 8 }));
            yield return Solve(challenge);
            yield return ReadyFor(controller, 3);
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 6, 11, 15, 8 }), "The arrived player is skipped as usual.");

            // Pass the turn: no movement, the next unfinished player starts a fresh challenge.
            challenge = controller.Challenge;
            Assert.That(challenge.SpecialType, Is.EqualTo(SpecialCardType.SkipTurn));
            ClickSlot(challenge, challenge.SpecialSlot);
            yield return WaitUntil(() => controller.UI.TurnBannerVisible, "pass-turn banner");
            Assert.That(controller.UI.TurnBannerText, Does.Contain("Ops! Sua vez passou!").And.Contain("Agora é a vez de " + names[0]));
            BoardGameplayPreview.CaptureCurrent("special-skip");
            yield return ReadyFor(controller, 0);
            Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 6, 11, 15, 8 }), "Passing the turn never moves a piece.");
            Assert.That(controller.Challenge.SpecialSlot, Is.EqualTo(-1), "House 6 hosts a normal challenge.");
            Assert.That(controller.Challenge.MatchedPairs, Is.Zero, "A new challenge, not the discarded one.");
            Assert.That(session.Saves.Load().Data.specialCards.All(card => card.consumed), Is.True);

            // Back at house 8 later, the consumed card never reappears.
            yield return SaveAndExit();
            yield return ContinueWith(new[] { 6, 11, 15, 8 }, 3);
            controller = Controller();
            yield return Ready(controller);
            Assert.That(controller.Challenge.SpecialSlot, Is.EqualTo(-1), "A consumed card is gone for everyone, even after continuing.");
            yield return SaveAndExit();
        }
        private static void ClickSlot(MemoryChallenge challenge, int slot)
        {
            Canvas.ForceUpdateCanvases();
            MemoryCardUI card = challenge.GetComponentsInChildren<MemoryCardUI>().First(item => item.Index == slot);
            Button button = card.GetComponentInChildren<Button>();
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }
        private IEnumerator ContinueWith(int[] houses, int active, SavedSpecialCard[] specials = null)
        {
            SaveData data = session.Saves.Load().Data;
            if (specials != null) { data.specialCardsPlanned = true; data.specialCards = specials.ToList(); }
            for (int i = 0; i < houses.Length; i++) data.players[i].house = houses[i];
            data.activePlayerIndex = active;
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
            Assert.That(cards.All(card => card.IllustratedFace == expected), Is.True, expected ? "Houses 1-5 use the educational cards." : "Houses 6-15 keep their cards.");
            if (!expected) return;
            var pairs = cards.GroupBy(card => card.AssociationId).ToArray();
            Assert.That(pairs.All(pair => pair.Count() == 2 && pair.Select(card => card.Image).Distinct().Count() == 1), Is.True, "Each pair is two copies of one image.");
            Assert.That(pairs.Select(pair => pair.First().Image).Distinct().Count(), Is.EqualTo(pairs.Length), "No image repeated across pairs.");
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
            label.ForceMeshUpdate();
            Assert.That(label.gameObject.activeInHierarchy, Is.True, "The name is shown on the revealed card.");
            Assert.That(label.text, Is.EqualTo(challenge.Session.Cards[sessionIndex].Data.DisplayName));
            Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(16f), "Readable size.");
            Assert.That(label.textBounds.size.x, Is.LessThanOrEqualTo(label.rectTransform.rect.width + .5f), "The name fits its pill.");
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
            Assert.That(hits.Count, Is.GreaterThan(0), "A card must receive pointer hits.");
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
            Assert.That(panel.width / content.width, Is.InRange(.74f, .89f), "The challenge uses most of the width.");
            Assert.That(panel.height / content.height, Is.InRange(.72f, .89f), "The challenge uses most of the height.");
        }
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
