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
                Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(4), "House 1 starts with initial difficulty.");
                BoardGameplayPreview.CaptureCurrent("memory-" + count);
                if (count == 2)
                {
                    MemoryChallenge challenge = controller.Challenge;
                    int other = Enumerable.Range(1, challenge.Session.Cards.Count - 1).First(i => challenge.Session.Cards[i].Data.AssociationId != challenge.Session.Cards[0].Data.AssociationId);
                    ClickCard(challenge, 0);
                    yield return WaitUntil(() => !challenge.IsResolving, "first reveal");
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
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(8), "House 14 uses advanced difficulty.");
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
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(4), "House 4: initial.");
                    Assert.That(controller.BoardView.Pieces[0].IsHighlighted, Is.True);
                    Assert.That(controller.BoardView.Pieces.Skip(1).Any(piece => piece.IsHighlighted), Is.False);
                    yield return Solve(controller.Challenge);
                    yield return ReadyFor(controller, 1);
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(8), "House 11: advanced.");
                    Assert.That(controller.BoardView.Pieces[1].IsHighlighted, Is.True);
                    yield return Solve(controller.Challenge);
                    yield return ReadyFor(controller, 3);
                    Assert.That(session.Game.Journey.Houses, Is.EqualTo(new[] { 5, 12, 15, 8 }), "The arrived third player is skipped.");
                    Assert.That(controller.Challenge.Session.Cards.Count, Is.EqualTo(6), "House 8: intermediate.");
                    yield return SaveAndExit();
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
        }
        private IEnumerator SaveAndExit()
        {
            Button("PauseButton").onClick.Invoke();
            Button("SaveExitButton").onClick.Invoke();
            yield return WaitForScene("MainMenu");
        }
        private IEnumerator ContinueWith(int[] houses, int active)
        {
            SaveData data = session.Saves.Load().Data;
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
        private static void ClickCard(MemoryChallenge challenge, int index)
        {
            Canvas.ForceUpdateCanvases();
            MemoryCardUI card = challenge.GetComponentsInChildren<MemoryCardUI>().First(item => item.Index == index);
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
        private IEnumerator Ready(BoardGameplayController controller)
            => WaitUntil(() => controller.UI.ChallengeVisible && !controller.IsTransitioning && controller.Challenge.Session != null, "round ready");
        private IEnumerator ReadyFor(BoardGameplayController controller, int player)
            => WaitUntil(() => session.Game.Turns.ActiveIndex == player && controller.UI.ChallengeVisible && !controller.IsTransitioning, "turn of player " + player);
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
