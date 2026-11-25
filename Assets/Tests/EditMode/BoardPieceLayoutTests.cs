using System;
using System.Collections;
using System.Linq;
using Memora.Controllers;
using Memora.Core;
using Memora.Editor;
using Memora.Gameplay;
using Memora.Models;
using Memora.Multiplayer;
using Memora.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Memora.Tests
{
    public sealed class BoardPieceLayoutTests
    {
        [TestCase(1, 1)] [TestCase(2, 1)] [TestCase(3, 2)] [TestCase(4, 2)] [TestCase(5, 2)] [TestCase(6, 2)]
        public void CompactFormationUsesExpectedNumberOfRows(int count, int rows)
        {
            var layout = new BoardPieceLayout();
            float width = layout.BaseWidth(count);
            Vector2[] slots = Enumerable.Range(0, count).Select(i => layout.Slot(i, count, width)).ToArray();
            float rowSplit = (layout.rearRowDepth + layout.frontRowDepth) * .5f;
            Assert.That(BoardPieceLayout.RowCount(count), Is.EqualTo(rows));
            Assert.That(slots.Select(slot => slot.y > rowSplit).Distinct().Count(), Is.EqualTo(rows));
            Assert.That(slots.Distinct().Count(), Is.EqualTo(count));
            Assert.That(slots.All(slot => Mathf.Abs(slot.x) + width * .5f <= layout.usableFill * .5f + 1e-4f), Is.True, "Bases stay inside the usable width.");
            Assert.That(slots.All(slot => Mathf.Abs(slot.y) <= .45f), Is.True);
            Assert.That(width, Is.InRange(.35f, .5f), "Even six pieces keep most of the solo size.");
            if (count > 1) Assert.That(width, Is.LessThanOrEqualTo(layout.BaseWidth(count - 1)));
            // Back row first in slot order, so it is placed (and rendered) behind the front row.
            for (int i = 1; i < count; i++)
                Assert.That(slots[i].y > rowSplit && slots[i - 1].y <= rowSplit, Is.False, "A rear slot never follows a front slot.");
        }

        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)]
        public void OversizedHouseScaleIsCappedToFitUsableWidth(int count)
        {
            var layout = new BoardPieceLayout();
            float width = layout.BaseWidth(count, 1.25f);
            float extent = Enumerable.Range(0, count).Max(i => Mathf.Abs(layout.Slot(i, count, width).x)) + width * .5f;
            Assert.That(extent, Is.LessThanOrEqualTo(layout.usableFill * .5f + 1e-4f));
        }

        [UnityTest]
        public IEnumerator RealSceneGroupsIndividualMovementReflowCurvesAndResolutions()
        {
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            foreach (MenuSession existing in Object.FindObjectsByType<MenuSession>(FindObjectsSortMode.None)) Object.Destroy(existing.gameObject);
            yield return null;
            SceneManager.sceneLoaded += DisableFlow;
            yield return SceneManager.LoadSceneAsync("BoardGameplay");
            SceneManager.sceneLoaded -= DisableFlow;
            yield return null;
            BoardPathView view = Object.FindFirstObjectByType<BoardPathView>();
            for (int count = 1; count <= 6; count++)
            {
                view.Initialize(Roster(count), 1); yield return null;
                Assert.That(view.Pieces.Count, Is.EqualTo(count));
                Assert.That(view.Pieces.Select(piece => piece.NormalizedPosition).Distinct().Count(), Is.EqualTo(count));
                Assert.That(view.Pieces.Select(piece => piece.NormalizedBaseWidth).Distinct().Count(), Is.EqualTo(1), "All bases in a group have the same visual width.");
                Assert.That(view.Pieces.All(piece => piece.Rect.rect.height > 90f), Is.True, "Even a six-piece group must be substantially larger than the old 58px height.");
                CheckDepth(view);
                BoardGameplayPreview.CaptureCurrent("layout-count" + count + "-house1");
            }
            foreach (int house in new[] { 1, 5, 6, 10, 11, 15 })
            {
                view.PlaceAll(house); yield return null;
                BoardGameplayPreview.CaptureCurrent("layout-six-house" + house);
                Vector2[] positions = view.Pieces.Select(piece => piece.NormalizedPosition).ToArray();
                float[] widths = view.Pieces.Select(piece => piece.NormalizedBaseWidth).ToArray();
                BoardGameplayPreview.CaptureCurrent("layout-six-house" + house, 1280, 720);
                Assert.That(view.Pieces.Select(piece => piece.NormalizedPosition), Is.EqualTo(positions));
                Assert.That(view.Pieces.Select(piece => piece.NormalizedBaseWidth), Is.EqualTo(widths));
                CheckDepth(view);
            }
            yield return new WaitForSecondsRealtime(.1f); // Let synchronous preview rendering finish before timing movement.
            yield return null;
            view.PlaceAll(5);
            bool playing = true;
            string player = view.Pieces[0].Player.Id;
            view.StartCoroutine(view.MovePieceTo(player, 6, () => playing));
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(view.IsMoving, Is.True);
            Assert.That(view.SetPieceHouse(player, 10), Is.False, "A layout change cannot fight a running movement.");
            playing = false;
            Vector2 paused = view.Pieces[0].NormalizedPosition;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(view.Pieces[0].NormalizedPosition, Is.EqualTo(paused));
            BoardGameplayPreview.CaptureCurrent("layout-right-curve");
            // In a [UnityTest] run from the EditMode runner, "yield return <Coroutine>" only waits one frame: the end of
            // the movement is awaited explicitly.
            playing = true; yield return UntilStill(view);
            Assert.That(view.PieceHouse(player), Is.EqualTo(6));
            Assert.That(view.PieceHouse(view.Pieces[1].Player.Id), Is.EqualTo(5));
            Assert.That(view.Pieces[0].NormalizedBaseWidth, Is.GreaterThan(view.Pieces[1].NormalizedBaseWidth));
            BoardGameplayPreview.CaptureCurrent("layout-split-houses");

            Vector2 before = view.Pieces[1].NormalizedPosition;
            Assert.That(view.SetPieceHouse(player, 5), Is.True);
            Assert.That(view.IsRearranging, Is.True);
            yield return new WaitForSecondsRealtime(.1f);
            Vector2 during = view.Pieces[1].NormalizedPosition;
            Assert.That(during, Is.Not.EqualTo(before));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(view.IsRearranging, Is.False);
            Assert.That(view.Pieces.Select(piece => piece.NormalizedBaseWidth).Distinct().Count(), Is.EqualTo(1));
            CheckDepth(view);
            // A movement takes over an unfinished rearrangement from its current visual pose.
            view.SetPieceHouse(player, 4);
            Vector2 takeover = view.Pieces[0].NormalizedPosition;
            view.StartCoroutine(view.MoveTo(6, () => true, null));
            Assert.That(view.IsRearranging, Is.False);
            Assert.That(Vector2.Distance(takeover, view.Pieces[0].NormalizedPosition), Is.LessThan(.01f));
            yield return UntilStill(view);
            Assert.That(view.Pieces.All(piece => view.PieceHouse(piece.Player.Id) == 6), Is.True);
            view.PlaceAll(10);
            view.StartCoroutine(view.MoveTo(11, () => true, null));
            yield return new WaitForSecondsRealtime(.37f);
            BoardGameplayPreview.CaptureCurrent("layout-left-curve");
            yield return UntilStill(view);
            Assert.That(view.VisualHouse, Is.EqualTo(11));
            CheckDepth(view);
            yield return new ExitPlayMode();
        }
        private static PlayerData[] Roster(int count) => Enumerable.Range(0, count)
            .Select(i => new PlayerData("layout-" + i, "Jogador " + (i + 1), PlayerCharacters.Color(PlayerCharacters.Ids[i]), PlayerCharacters.Ids[i])).ToArray();
        /// <summary>Waits (real time, at most 10 s) until the board has no movement running.</summary>
        private static IEnumerator UntilStill(BoardPathView view)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (view.IsMoving)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("The movement never finished.");
                yield return null;
            }
        }

        private static void DisableFlow(Scene scene, LoadSceneMode mode)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out MenuSceneEntry entry)) entry.enabled = false;
                if (root.TryGetComponent(out BoardGameplayController flow)) flow.enabled = false;
            }
        }
        private static void CheckDepth(BoardPathView view)
        {
            var ordered = view.Pieces.OrderBy(piece => piece.transform.GetSiblingIndex()).ToArray();
            for (int i = 1; i < ordered.Length; i++) Assert.That(ordered[i].NormalizedPosition.y, Is.LessThanOrEqualTo(ordered[i - 1].NormalizedPosition.y));
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            SceneManager.sceneLoaded -= DisableFlow;
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
