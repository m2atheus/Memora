using System;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Card grid of a memory challenge. Cards keep their authored size and proportion and are only scaled as a
    /// whole; rows are centred, including an incomplete last row (e.g. 9 cards = 5 + 4). Pure math, no scene access.
    /// </summary>
    public readonly struct MemoryGridLayout
    {
        /// <summary>Two layouts closer than this in scale count as equally readable; the tidier one wins.</summary>
        private const float ScaleTolerance = .02f;

        public int Count { get; }
        public int Columns { get; }
        public int Rows { get; }
        /// <summary>Uniform scale applied to every card (never above the authored size).</summary>
        public float Scale { get; }
        /// <summary>Authored card cell (unscaled).</summary>
        public Vector2 Cell { get; }
        /// <summary>Authored spacing between cells (unscaled).</summary>
        public float Spacing { get; }
        /// <summary>Scaled size of the whole grid.</summary>
        public Vector2 Size => new Vector2(Columns * Cell.x + (Columns - 1) * Spacing, Rows * Cell.y + (Rows - 1) * Spacing) * Scale;
        public Vector2 ScaledCell => Cell * Scale;
        public int EmptySlots => Columns * Rows - Count;

        private MemoryGridLayout(int count, int columns, int rows, float scale, Vector2 cell, float spacing)
        {
            Count = count; Columns = columns; Rows = rows; Scale = scale; Cell = cell; Spacing = spacing;
        }

        /// <summary>
        /// Picks the column count that shows the cards biggest inside <paramref name="maxArea"/>; ties prefer fewer
        /// empty slots, then fewer columns (a more compact panel).
        /// </summary>
        public static MemoryGridLayout Compute(int count, Vector2 cell, float spacing, Vector2 maxArea, float maxScale = 1f)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            if (cell.x <= 0f || cell.y <= 0f) throw new ArgumentOutOfRangeException(nameof(cell));
            spacing = Mathf.Max(0f, spacing);
            MemoryGridLayout best = default;
            bool found = false;
            for (int columns = 1; columns <= count; columns++)
            {
                int rows = (count + columns - 1) / columns;
                float width = columns * cell.x + (columns - 1) * spacing;
                float height = rows * cell.y + (rows - 1) * spacing;
                float scale = Mathf.Min(maxScale, maxArea.x / width, maxArea.y / height);
                var candidate = new MemoryGridLayout(count, columns, rows, scale, cell, spacing);
                if (!found || IsBetter(candidate, best)) { best = candidate; found = true; }
            }
            return best;
        }

        private static bool IsBetter(MemoryGridLayout candidate, MemoryGridLayout best)
        {
            if (candidate.Scale > best.Scale + ScaleTolerance) return true;
            if (candidate.Scale < best.Scale - ScaleTolerance) return false;
            if (candidate.EmptySlots != best.EmptySlots) return candidate.EmptySlots < best.EmptySlots;
            return candidate.Columns < best.Columns;
        }

        /// <summary>Centre of the card at <paramref name="index"/>, relative to the grid centre (scaled units).</summary>
        public Vector2 Position(int index)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            int row = index / Columns;
            int inRow = row == Rows - 1 ? Count - row * Columns : Columns;
            int column = index % Columns;
            float stepX = (Cell.x + Spacing) * Scale, stepY = (Cell.y + Spacing) * Scale;
            float x = (column - (inRow - 1) * .5f) * stepX;
            float y = ((Rows - 1) * .5f - row) * stepY;
            return new Vector2(x, y);
        }
    }
}
