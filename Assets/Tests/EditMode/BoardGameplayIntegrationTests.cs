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
        public IEnumerator RealSetupBoardMemoryPauseContinueAndCooperativeFinish()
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
            foreach (int count in new[] { 2, 4, 6 })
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
                for (int i = 2; i < count; i++) Button("MorePlayersButton").onClick.Invoke();
                Assert.That(setup.PlayerCount, Is.EqualTo(count));
                Assert.That(selection.ReadSelections().Distinct().Count(), Is.EqualTo(count));
                var inputs = Root().GetComponentsInChildren<TMP_InputField>(true).OrderBy(item => item.name).ToArray();
                string[] names = { "Ana", "João", "Lia", "Caio", "Bia", "Rui" };
                for (int i = 0; i < count; i++) inputs[i].text = names[i];
                yield return null;
                BoardGameplayPreview.CaptureCurrent("setup-" + count);
                if (count == 6) BoardGameplayPreview.CaptureCurrent("setup-6", 1024, 768);
                Button("ChoosePiece1").onClick.Invoke();
                BoardGameplayPreview.CaptureCurrent("picker-" + count);
                Button("ClosePickerButton").onClick.Invoke();
                string[] chosen = selection.ReadSelections().ToArray();
                Button("StartButton").onClick.Invoke();
                yield return WaitForScene("BoardGameplay");
                BoardGameplayController controller = Controller();
                Assert.That(session.Game.Players.Players.Select(p => p.DisplayName), Is.EqualTo(names.Take(count)));
                Assert.That(session.Game.Players.Players.Select(p => p.CharacterId), Is.EqualTo(chosen));
                Assert.That(controller.BoardView.Pieces.Count, Is.EqualTo(count));
                Assert.That(controller.BoardView.Pieces.Select(p => p.Player.Id), Is.EqualTo(session.Game.Players.Players.Select(p => p.Id)));
                Assert.That(controller.BoardView.Pieces.Select(p => p.NormalizedPosition).Distinct().Count(), Is.EqualTo(count));
                Assert.That(controller.BoardView.VisualHouse, Is.EqualTo(1));
                foreach (PlayerData player in session.Game.Players.Players)
                {
                    Assert.That(session.Game.Board.TryGetPiecePosition(player.Id, out BoardPosition position), Is.True);
                    Assert.That(position.X, Is.Zero);
                }
                BoardGameplayPreview.CaptureCurrent("board-" + count);
                if (count == 6) BoardGameplayPreview.CaptureCurrent("board-6", 1024, 768);
                yield return Ready(controller);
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
                }
                yield return Solve(controller.Challenge);
                yield return WaitUntil(() => !controller.UI.ChallengeVisible, "challenge completion");
                Assert.That(controller.BoardView.IsMoving, Is.True);
                Vector2 movementStart = controller.BoardView.Pieces[0].NormalizedPosition;
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(Vector2.Distance(controller.BoardView.Pieces[0].NormalizedPosition, movementStart), Is.GreaterThan(.001f));
                Assert.That(session.Game.Journey.CurrentHouse, Is.EqualTo(1), "Logical progress commits after the movement finishes.");
                Button("PauseButton").onClick.Invoke();
                Vector2 pausedPosition = controller.BoardView.Pieces[0].NormalizedPosition;
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That(controller.BoardView.Pieces[0].NormalizedPosition, Is.EqualTo(pausedPosition), "Movement must freeze while paused.");
                Button("ResumeButton").onClick.Invoke();
                yield return Ready(controller);
                Assert.That(session.Game.Journey.CurrentHouse, Is.EqualTo(2));
                Assert.That(session.Game.Players.CurrentPlayerIndex, Is.EqualTo(1));
                Assert.That(session.Saves.Load().Data.levelProgress, Is.EqualTo(1));

                if (count == 2)
                {
                    for (int house = 2; house <= 15; house++)
                    {
                        File.AppendAllText("TestResults/Gameplay/round-progress.txt", "Solving house " + house + "\n");
                        Assert.That(session.Game.Journey.CurrentHouse, Is.EqualTo(house));
                        yield return Solve(controller.Challenge);
                        if (house < 15) yield return ReadyAt(controller, house + 1);
                        else yield return WaitUntil(() => controller.UI.CompletionVisible, "cooperative finish");
                    }
                    Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
                    Assert.That(session.Saves.Load().Data.checkpoint, Is.EqualTo("board-finished"));
                    BoardGameplayPreview.CaptureCurrent("completed-2");
                    Button("FinishReturnButton").onClick.Invoke();
                }
                else
                {
                    string[] identities = session.Game.Players.Players.Select(player => player.Id).ToArray();
                    Button("ChallengePauseButton").onClick.Invoke(); Button("SaveExitButton").onClick.Invoke();
                    yield return WaitForScene("MainMenu");
                    Button("ContinueButton").onClick.Invoke();
                    yield return WaitForScene("BoardGameplay"); controller = Controller();
                    Assert.That(session.Game.Journey.CurrentHouse, Is.EqualTo(2));
                    Assert.That(session.Game.Players.Players.Select(player => player.Id), Is.EqualTo(identities));
                    Assert.That(session.Game.Players.Players.Select(player => player.CharacterId), Is.EqualTo(chosen));
                    yield return Ready(controller);
                    Button("ChallengePauseButton").onClick.Invoke(); Button("SaveExitButton").onClick.Invoke();
                    yield return WaitForScene("MainMenu");
                    if (count == 6)
                    {
                        SaveData lastHouse = session.Saves.Load().Data;
                        lastHouse.levelProgress = 14; lastHouse.boardCompletedChallenges = 14; lastHouse.activePlayerIndex = 2; lastHouse.cooperativeScore = 410;
                        Assert.That(session.Saves.TrySave(lastHouse, true, out string error), Is.True, error);
                        Button("ContinueButton").onClick.Invoke(); yield return WaitForScene("BoardGameplay"); controller = Controller();
                        BoardGameplayPreview.CaptureCurrent("board-6-house15");
                        yield return Ready(controller); BoardGameplayPreview.CaptureCurrent("memory-6-hard");
                        BoardGameplayPreview.CaptureCurrent("memory-6-hard", 1024, 768);
                        yield return Solve(controller.Challenge);
                        yield return WaitUntil(() => controller.UI.CompletionVisible, "six-player finish");
                        Assert.That(session.Game.Journey.CompletedChallenges, Is.EqualTo(15));
                        BoardGameplayPreview.CaptureCurrent("completed-6");
                        BoardGameplayPreview.CaptureCurrent("completed-6", 1024, 768);
                        Button("FinishReturnButton").onClick.Invoke();
                    }
                }
                yield return WaitForScene("MainMenu");
                Assert.That(Resources.FindObjectsOfTypeAll<MenuSession>().Count(item => item.gameObject.scene.IsValid()), Is.EqualTo(1));
            }
            yield return new ExitPlayMode();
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
                if (session.Game.Journey.CurrentHouse == 15)
                {
                    yield return new WaitForSecondsRealtime(.23f);
                    BoardGameplayPreview.CaptureCurrent("memory-revealed");
                }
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
        private IEnumerator ReadyAt(BoardGameplayController controller, int house)
            => WaitUntil(() => session.Game.Journey.CurrentHouse == house && controller.UI.ChallengeVisible && !controller.IsTransitioning, "next house " + house);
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
                        + "; state=" + session.Game.StateMachine.CurrentState + "; house=" + session.Game.Journey.CurrentHouse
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
