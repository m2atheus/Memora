using System.Collections;
using Memora.Controllers;
using Memora.Core;
using Memora.Levels;
using Memora.Views;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Memora.Tests
{
    public sealed class GameFlowTests : TestAssets
    {
        [Test]
        public void CoordinatesPreparationPauseProgressionAndRestart()
        {
            GameManager manager = CreateGame(
                CreateLevel("logic", LevelKind.Logic),
                CreateLevel("reconstruction", LevelKind.Reconstruction));
            Assert.That(manager.TryStartPlaying(), Is.False);
            Assert.That(manager.TryPrepareGame(out string error), Is.True, error);
            Assert.That(manager.StateMachine.CurrentState, Is.EqualTo(GameState.Preparing));
            Assert.That(manager.TryStartPlaying(), Is.True);
            manager.Scores.AddPoints(10);
            Assert.That(manager.TryPause(), Is.True);
            Assert.That(manager.TryCompleteLevel(), Is.False);
            Assert.That(manager.TryResume(), Is.True);
            Assert.That(manager.TryCompleteLevel(), Is.True);
            Assert.That(manager.StateMachine.CurrentState, Is.EqualTo(GameState.Preparing));
            Assert.That(manager.Levels.CurrentIndex, Is.EqualTo(1));
            Assert.That(manager.Scores.Score, Is.EqualTo(10));
            manager.TryStartPlaying();
            Assert.That(manager.TryCompleteLevel(), Is.True);
            Assert.That(manager.StateMachine.CurrentState, Is.EqualTo(GameState.Finished));
            Assert.That(manager.TryPrepareGame(out error), Is.True, error);
            Assert.That(manager.Levels.CurrentIndex, Is.Zero);
            Assert.That(manager.Scores.Score, Is.Zero);
            Assert.That(manager.Players.CurrentPlayerIndex, Is.Zero);
        }

        [Test]
        public void InvalidSetupDoesNotPartiallyStartAMatch()
        {
            var gameObject = Track(new GameObject("Invalid game"));
            GameManager manager = gameObject.AddComponent<GameManager>();
            Assert.That(manager.TryPrepareGame(out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(manager.StateMachine.CurrentState, Is.EqualTo(GameState.MainMenu));
            Assert.That(manager.Levels.CurrentLevel, Is.Null);
            Assert.That(manager.SessionVersion, Is.Zero);
        }

        [Test]
        public void UsesLocallyRegisteredRosterAndRejectsPreparationFromObservers()
        {
            GameManager manager = CreateGame(CreateLevel("logic", LevelKind.Logic));
            manager.Players.TryRegister(new Memora.Models.PlayerData("custom-a", "Ana", Color.red));
            manager.Players.TryRegister(new Memora.Models.PlayerData("custom-b", "Bia", Color.blue));
            manager.Players.PlayersChanged += () =>
                Assert.That(manager.TryPrepareGame(out _), Is.False);
            Assert.That(manager.TryPrepareGame(out string error), Is.True, error);
            Assert.That(manager.Players.CurrentPlayer.Id, Is.EqualTo("custom-a"));
            Assert.That(manager.SessionVersion, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CardControllerBlocksPausedInputAndDoesNotDuplicateScoreAfterReenable()
        {
            // MonoBehaviour callbacks require Play Mode; keep the service tests in Edit Mode.
            yield return new EnterPlayMode();
            LevelDefinition memory = CreateLevel("memory", LevelKind.Memory,
                CreateCard("a", "fruit"), CreateCard("b", "fruit"));
            GameManager manager = CreateGame(memory);
            var views = new CardView[2];
            for (int i = 0; i < views.Length; i++)
                views[i] = Track(new GameObject($"Card {i}")).AddComponent<CardView>();

            CardController controller = manager.gameObject.AddComponent<CardController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("gameManager").objectReferenceValue = manager;
            SerializedProperty slots = serialized.FindProperty("cardViews");
            slots.arraySize = views.Length;
            for (int i = 0; i < views.Length; i++)
                slots.GetArrayElementAtIndex(i).objectReferenceValue = views[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            manager.gameObject.SetActive(true);

            Assert.That(controller.TrySelectCard(0), Is.False);
            Assert.That(manager.TryPrepareGame(out string error), Is.True, error);
            manager.TryStartPlaying();
            Assert.That(controller.TrySelectCard(0), Is.True);
            manager.TryPause();
            Assert.That(controller.TrySelectCard(1), Is.False);
            manager.TryResume();
            controller.enabled = false;
            Assert.That(controller.TrySelectCard(1), Is.False);
            controller.enabled = true;
            Assert.That(controller.TrySelectCard(1), Is.True);
            Assert.That(manager.Scores.Score, Is.EqualTo(memory.PointsPerMatch));
            Assert.That(controller.TrySelectCard(1), Is.False);

            manager.TryCompleteLevel();
            Assert.That(manager.TryPrepareGame(out error), Is.True, error);
            manager.TryStartPlaying();
            Assert.That(controller.Session.Cards[0].IsMatched, Is.False);
            controller.TrySelectCard(0);
            controller.TrySelectCard(1);
            Assert.That(manager.Scores.Score, Is.EqualTo(memory.PointsPerMatch));
            yield return new ExitPlayMode();
        }

        private GameManager CreateGame(params LevelDefinition[] levels)
        {
            GameObject gameObject = Track(new GameObject("Memora game"));
            gameObject.SetActive(false);
            GameManager manager = gameObject.AddComponent<GameManager>();
            var serialized = new SerializedObject(manager);
            SerializedProperty roster = serialized.FindProperty("initialPlayers");
            roster.arraySize = 2;
            for (int i = 0; i < roster.arraySize; i++)
            {
                SerializedProperty player = roster.GetArrayElementAtIndex(i);
                player.FindPropertyRelative("id").stringValue = $"p{i}";
                player.FindPropertyRelative("displayName").stringValue = $"Pessoa {i}";
                player.FindPropertyRelative("color").colorValue = Color.white;
            }
            SerializedProperty sequence = serialized.FindProperty("levelSequence");
            sequence.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++)
                sequence.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return manager;
        }
    }
}
