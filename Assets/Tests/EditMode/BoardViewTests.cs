using Memora.Models;
using Memora.Views;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    public sealed class BoardViewTests : TestAssets
    {
        [TestCase(0, 0)]
        [TestCase(3, -2)]
        [TestCase(-4, 7)]
        public void IsometricProjectionRoundTripsWithTransformedBoard(int x, int y)
        {
            GameObject board = Track(new GameObject("Board"));
            board.transform.position = new Vector3(4f, -2f, 0f);
            board.transform.rotation = Quaternion.Euler(0f, 0f, 15f);
            board.transform.localScale = new Vector3(2f, 3f, 1f);
            BoardView view = board.AddComponent<BoardView>();
            var position = new BoardPosition(x, y);
            Assert.That(view.WorldToLogical(view.LogicalToWorld(position)), Is.EqualTo(position));
        }

        [Test]
        public void CanUseUnityIsometricGridForProjection()
        {
            Grid grid = Track(new GameObject("Grid")).AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            BoardView view = grid.gameObject.AddComponent<BoardView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("grid").objectReferenceValue = grid;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var position = new BoardPosition(3, -2);
            Assert.That(view.WorldToLogical(view.LogicalToWorld(position)), Is.EqualTo(position));
        }

        [Test]
        public void LowerCellsSortInFrontAndPiecesSortAboveTheirCell()
        {
            BoardView view = Track(new GameObject("Board")).AddComponent<BoardView>();
            SpriteRenderer tile = Track(new GameObject("Tile")).AddComponent<SpriteRenderer>();
            SpriteRenderer piece = Track(new GameObject("Piece")).AddComponent<SpriteRenderer>();
            var front = new BoardPosition(0, 0);
            var back = new BoardPosition(1, 1);
            view.ApplySorting(tile, back);
            int backOrder = tile.sortingOrder;
            view.ApplySorting(tile, front);
            view.ApplySorting(piece, front, 1);
            Assert.That(tile.sortingOrder, Is.GreaterThan(backOrder));
            Assert.That(piece.sortingOrder, Is.GreaterThan(tile.sortingOrder));
        }
    }
}
