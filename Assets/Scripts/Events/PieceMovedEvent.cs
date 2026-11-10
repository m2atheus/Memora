using Memora.Models;

namespace Memora.Events
{
    public readonly struct PieceMovedEvent
    {
        public string PlayerId { get; }
        public BoardPosition Position { get; }

        public PieceMovedEvent(string playerId, BoardPosition position)
        {
            PlayerId = playerId;
            Position = position;
        }
    }
}
