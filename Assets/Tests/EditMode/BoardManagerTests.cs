using System;
using Memora.Board;
using Memora.Models;
using NUnit.Framework;

namespace Memora.Tests
{
    public sealed class BoardManagerTests
    {
        [Test]
        public void QueriesSparseLogicalCellsAndPublishesSelection()
        {
            var manager = new BoardManager();
            var position = new BoardPosition(-3, 7);
            var tile = new BoardTileData(position, true, "memory-01");
            manager.Configure(new[] { tile });
            Assert.That(manager.TryGetTile(new BoardPosition(-3, 7), out BoardTileData found), Is.True);
            Assert.That(found.ChallengeId, Is.EqualTo("memory-01"));
            int events = 0;
            manager.TileSelected += selected => { Assert.That(selected, Is.SameAs(tile)); events++; };
            Assert.That(manager.TrySelectTile(position), Is.True);
            Assert.That(manager.TrySelectTile(new BoardPosition(0, 0)), Is.False);
            Assert.That(events, Is.EqualTo(1));
        }

        [Test]
        public void RejectsDuplicateCoordinatesWithoutDestroyingCurrentBoard()
        {
            var manager = new BoardManager();
            var tile = new BoardTileData(new BoardPosition(1, 2));
            manager.Configure(new[] { tile });
            Assert.Throws<ArgumentException>(() => manager.Configure(new[] { tile, tile }));
            Assert.Throws<ArgumentException>(() => manager.Configure(new BoardTileData[] { null }));
            Assert.That(manager.Tiles.Count, Is.EqualTo(1));
        }

        [Test]
        public void PlacesPiecesOnlyOnWalkableExistingCellsAndResetsRuntimeState()
        {
            var manager = new BoardManager();
            var open = new BoardPosition(1, 1);
            var blocked = new BoardPosition(2, 1);
            manager.Configure(new[] { new BoardTileData(open), new BoardTileData(blocked, false) });
            int events = 0;
            manager.PieceMoved += movement =>
            {
                Assert.That(movement.PlayerId, Is.EqualTo("p1"));
                Assert.That(movement.Position, Is.EqualTo(open));
                events++;
            };
            Assert.That(manager.TryPlacePiece("p1", blocked), Is.False);
            Assert.That(manager.TryPlacePiece("p1", new BoardPosition(99, 99)), Is.False);
            Assert.That(manager.TryPlacePiece("", open), Is.False);
            Assert.That(manager.TryPlacePiece("p1", open), Is.True);
            Assert.That(manager.TryPlacePiece("p1", open), Is.False);
            Assert.That(manager.TryGetPiecePosition("p1", out BoardPosition position), Is.True);
            Assert.That(position, Is.EqualTo(open));
            Assert.That(events, Is.EqualTo(1));
            manager.Configure(new[] { new BoardTileData(open) });
            Assert.That(manager.TryGetPiecePosition("p1", out _), Is.False);
            manager.Clear();
            Assert.That(manager.Tiles, Is.Empty);
        }
    }
}
