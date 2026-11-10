using Memora.Core;
using Memora.Levels;
using Memora.Multiplayer;
using Memora.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    public sealed class MenuSetupTests : TestAssets
    {
        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(6, true)]
        [TestCase(7, false)]
        public void SetupEnforcesPlayerLimits(int count, bool valid)
            => Assert.That(PlayerSetup.TryCreate(count, null, out _, out _), Is.EqualTo(valid));

        [Test]
        public void SetupTrimsNamesProvidesDefaultsAndCreatesDistinctPlayers()
        {
            Assert.That(PlayerSetup.TryCreate(2, new[] { "  Ana  ", " " }, out var players, out _), Is.True);
            Assert.That(players[0].DisplayName, Is.EqualTo("Ana"));
            Assert.That(players[1].DisplayName, Is.EqualTo("Jogador 2"));
            Assert.That(players[0].Id, Is.Not.EqualTo(players[1].Id));
            Assert.That(PlayerSetup.TryCreate(2, new[] { new string('a', 25), "Bia" }, out _, out _), Is.False);
        }

        [Test]
        public void PreparationCannotStartBeforeRosterIsConfiguredAndCanRestoreASafeLevel()
        {
            GameManager game = Track(new GameObject("Session")).AddComponent<GameManager>();
            var first = CreateLevel("logic", LevelKind.Logic);
            var second = CreateLevel("reconstruction", LevelKind.Reconstruction);
            var serialized = new SerializedObject(game);
            var sequence = serialized.FindProperty("levelSequence");
            sequence.arraySize = 2;
            sequence.GetArrayElementAtIndex(0).objectReferenceValue = first;
            sequence.GetArrayElementAtIndex(1).objectReferenceValue = second;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(game.TryBeginPreparation(), Is.True);
            Assert.That(game.StateMachine.CurrentState, Is.EqualTo(GameState.Preparing));
            Assert.That(game.TryStartPlaying(), Is.False);
            PlayerSetup.TryCreate(2, new[] { "Ana", "Bia" }, out var players, out _);
            Assert.That(game.TryPrepareGame(players, out string error), Is.True, error);
            Assert.That(game.TryStartPlaying(), Is.True);
            game.TryReturnToMenu();
            Assert.That(game.TryRestoreGame(players, "missing", 10, out _), Is.False);
            Assert.That(game.TryRestoreGame(players, "reconstruction", 80, out error), Is.True, error);
            Assert.That(game.Levels.CurrentIndex, Is.EqualTo(1));
            Assert.That(game.Scores.Score, Is.EqualTo(80));
            Assert.That(game.TryStartPlaying(), Is.True);
        }

        [TestCase(1920, 1080)]
        [TestCase(1280, 720)]
        [TestCase(1024, 768)]
        [TestCase(2560, 1080)]
        [TestCase(800, 600)]
        public void LayoutFitsInsideDifferentViewportSizes(int width, int height)
        {
            GameObject canvas = Track(new GameObject("Canvas", typeof(RectTransform)));
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = new Vector2(width, height);
            var contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(canvas.transform, false);
            var content = (RectTransform)contentObject.transform;
            content.sizeDelta = new Vector2(1640, 900);
            MenuLayoutFitter fitter = canvas.AddComponent<MenuLayoutFitter>();
            var serialized = new SerializedObject(fitter);
            serialized.FindProperty("content").objectReferenceValue = content;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            fitter.Refresh();
            Assert.That(content.rect.width * content.localScale.x, Is.LessThanOrEqualTo(width - 71.9f));
            Assert.That(content.rect.height * content.localScale.y, Is.LessThanOrEqualTo(height - 71.9f));
        }
    }
}
