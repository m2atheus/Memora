using System;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Central presentation settings for pieces sharing a house. Slot coordinates are relative to the house's
    /// usable surface: x in fractions of its usable width, y in fractions of its usable depth (+ = back of the house,
    /// higher on screen). Horizontal spacing is expressed in base widths so formations scale with the pieces.
    /// </summary>
    [Serializable]
    public sealed class BoardPieceLayout
    {
        public const int MaxPieces = 6;
        // Rows from back to front: 1 | 2 side by side | triangle 1+2 | 2x2 | 3+2 | 3+3.
        private static readonly int[][] Formations = { new[] { 1 }, new[] { 2 }, new[] { 1, 2 }, new[] { 2, 2 }, new[] { 3, 2 }, new[] { 3, 3 } };

        [Header("Tamanho")]
        [Tooltip("Largura da base circular de uma peça sozinha, em fração da largura útil da casa.")]
        [Range(.35f, .5f)] public float soloBaseWidth = .46f;
        [Tooltip("Escala relativa a soloBaseWidth para 1, 2, 3, 4, 5 e 6 peças na mesma casa.")]
        public float[] groupScales = { 1f, .95f, .9f, .86f, .84f, .82f };
        [Tooltip("Fração da largura útil que um grupo pode ocupar. Se a formação não couber, a escala é reduzida automaticamente.")]
        [Range(.7f, 1.1f)] public float usableFill = 1f;

        [Header("Formação")]
        [Tooltip("Distância entre centros nas fileiras de três peças, em larguras de base (menor que 1 sobrepõe levemente).")]
        [Range(.7f, 1.2f)] public float rowSpacing = .82f;
        [Tooltip("Distância entre centros nas fileiras de duas peças, em larguras de base.")]
        [Range(.8f, 1.3f)] public float pairSpacing = 1.04f;
        [Tooltip("Estreitamento da fileira traseira, sugerindo perspectiva.")]
        [Range(.8f, 1f)] public float rearRowNarrowing = .94f;
        [Tooltip("Profundidade da fileira traseira, em fração da profundidade útil (positivo = fundo da casa, mais alto na tela).")]
        [Range(0f, .45f)] public float rearRowDepth = .28f;
        [Tooltip("Profundidade da fileira dianteira, em fração da profundidade útil.")]
        [Range(-.45f, 0f)] public float frontRowDepth = -.16f;
        [Tooltip("Profundidade de grupos com uma única fileira (duas peças).")]
        [Range(-.3f, .3f)] public float singleRowDepth = 0f;
        [Tooltip("Avanço da peça central nas fileiras de três, formando um arco natural.")]
        [Range(0f, .12f)] public float rowArc = .05f;
        [Tooltip("Posição de uma peça sozinha. O deslocamento lateral revela parte do número da casa.")]
        public Vector2 soloOffset = new Vector2(-.22f, 0f);

        [Header("Animação")]
        [Range(.2f, .35f)] public float rearrangeSeconds = .28f;
        [Tooltip("Visible base width / sprite width: blue, red, green, yellow, purple, orange.")]
        public float[] baseWidthRatios = { 1f, .837f, 1f, .82f, .987f, 1f };

        public float Scale(int count)
        {
            if (groupScales == null || groupScales.Length == 0) return 1f;
            return groupScales[Mathf.Clamp(count, 1, groupScales.Length) - 1];
        }

        /// <summary>Number of rows used for <paramref name="count"/> pieces (back row first).</summary>
        public static int RowCount(int count) { Check(0, count); return Formations[count - 1].Length; }

        /// <summary>Base width in fractions of usable width, capped so the whole formation fits the usable surface.</summary>
        public float BaseWidth(int count, float houseScale = 1f)
        {
            Check(0, count);
            float desired = soloBaseWidth * Scale(count) * Mathf.Max(0f, houseScale);
            float half = usableFill * .5f;
            float cap = count == 1 ? (half - Mathf.Abs(soloOffset.x)) * 2f : half / HalfExtentInBaseWidths(count);
            return Mathf.Max(.05f, Mathf.Min(desired, cap));
        }

        public Vector2 Slot(int index, int count) => Slot(index, count, BaseWidth(count));

        public Vector2 Slot(int index, int count, float baseWidth)
        {
            Check(index, count);
            if (count == 1) return soloOffset;
            int[] rows = Formations[count - 1];
            int row = 0, column = index;
            while (column >= rows[row]) column -= rows[row++];
            int size = rows[row];
            float depth = rows.Length == 1 ? singleRowDepth : row == 0 ? rearRowDepth : frontRowDepth;
            if (size >= 3 && column * 2 == size - 1) depth -= rowArc;
            return new Vector2((column - (size - 1) * .5f) * Spacing(rows, row) * baseWidth, depth);
        }

        private float Spacing(int[] rows, int row)
        {
            float spacing = rows[row] <= 2 ? pairSpacing : rowSpacing;
            return rows.Length > 1 && row == 0 ? spacing * rearRowNarrowing : spacing;
        }

        private float HalfExtentInBaseWidths(int count)
        {
            int[] rows = Formations[count - 1];
            float widest = 0f;
            for (int row = 0; row < rows.Length; row++) widest = Mathf.Max(widest, (rows[row] - 1) * .5f * Spacing(rows, row));
            return widest + .5f;
        }

        private static void Check(int index, int count)
        {
            if (count < 1 || count > MaxPieces) throw new ArgumentOutOfRangeException(nameof(count));
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}
