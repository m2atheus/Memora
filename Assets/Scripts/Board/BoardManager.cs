using System;
using System.Collections.Generic;
using Memora.Events;
using Memora.Models;

namespace Memora.Board
{
    /// <summary>Sparse logical board. Movement legality beyond walkability belongs to future rules.</summary>
    public sealed class BoardManager
    {
        private readonly Dictionary<BoardPosition, BoardTileData> tiles
            = new Dictionary<BoardPosition, BoardTileData>();
        private readonly Dictionary<string, BoardPosition> pieces
            = new Dictionary<string, BoardPosition>(StringComparer.Ordinal);

        public IReadOnlyCollection<BoardTileData> Tiles => tiles.Values;
        public event Action BoardChanged;
        public event Action<BoardTileData> TileSelected;
        public event Action<PieceMovedEvent> PieceMoved;

        public static bool TryValidate(IReadOnlyList<BoardTileData> definitions, out string error)
        {
            if (definitions == null || definitions.Count == 0)
            {
                error = "Um tabuleiro configurado precisa de pelo menos uma casa.";
                return false;
            }
            var positions = new HashSet<BoardPosition>();
            foreach (BoardTileData tile in definitions)
            {
                if (tile == null || !positions.Add(tile.Position))
                {
                    error = "Casas não podem ser nulas nem repetir posições lógicas.";
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        public void Configure(IReadOnlyList<BoardTileData> definitions)
        {
            if (!TryValidate(definitions, out string error))
                throw new ArgumentException(error, nameof(definitions));
            tiles.Clear();
            pieces.Clear();
            foreach (BoardTileData tile in definitions)
                tiles.Add(tile.Position, tile);
            BoardChanged?.Invoke();
        }

        public void Clear()
        {
            tiles.Clear();
            pieces.Clear();
            BoardChanged?.Invoke();
        }

        public bool TryGetTile(BoardPosition position, out BoardTileData tile)
            => tiles.TryGetValue(position, out tile);

        public bool TrySelectTile(BoardPosition position)
        {
            if (!tiles.TryGetValue(position, out BoardTileData tile))
                return false;
            TileSelected?.Invoke(tile);
            return true;
        }

        public bool TryPlacePiece(string playerId, BoardPosition position)
        {
            if (string.IsNullOrWhiteSpace(playerId)
                || !tiles.TryGetValue(position, out BoardTileData tile) || !tile.IsWalkable)
                return false;
            if (pieces.TryGetValue(playerId, out BoardPosition previous) && previous == position)
                return false;
            pieces[playerId] = position;
            PieceMoved?.Invoke(new PieceMovedEvent(playerId, position));
            return true;
        }

        public bool TryGetPiecePosition(string playerId, out BoardPosition position)
        {
            position = default;
            return !string.IsNullOrWhiteSpace(playerId) && pieces.TryGetValue(playerId, out position);
        }
    }
}
