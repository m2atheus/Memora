using System;
using UnityEngine;

namespace Memora.Models
{
    /// <summary>Integer board address, independent of world space and projection.</summary>
    [Serializable]
    public struct BoardPosition : IEquatable<BoardPosition>
    {
        [SerializeField] private int x;
        [SerializeField] private int y;

        public int X => x;
        public int Y => y;

        public BoardPosition(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public bool Equals(BoardPosition other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is BoardPosition other && Equals(other);
        public override int GetHashCode() => unchecked((x * 397) ^ y);
        public override string ToString() => $"({x}, {y})";
        public static bool operator ==(BoardPosition left, BoardPosition right) => left.Equals(right);
        public static bool operator !=(BoardPosition left, BoardPosition right) => !left.Equals(right);
    }
}
