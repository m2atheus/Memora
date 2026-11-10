using System;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>Shared presentation settings. Slot coordinates are relative to each house's usable surface.</summary>
    [Serializable]
    public sealed class BoardPieceLayout
    {
        [Range(.35f, .5f)] public float soloBaseWidth = .45f;
        public float[] groupScales = { 1f, .95f, .88f, .82f, .76f, .72f };
        [Range(.2f, .35f)] public float rearrangeSeconds = .28f;
        [Tooltip("Visible base width / sprite width: blue, red, green, yellow, purple, orange.")]
        public float[] baseWidthRatios = { 1f, .837f, 1f, .82f, .987f, 1f };

        public float Scale(int count) => groupScales[Mathf.Clamp(count, 1, 6) - 1];
        public Vector2 Slot(int index, int count)
        {
            if (count < 1 || count > 6 || index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(count));
            switch (count)
            {
                case 1: return new Vector2(-.25f, .05f);
                case 2: return new Vector2(index == 0 ? -.26f : .26f, .02f);
                case 3: return index == 0 ? new Vector2(0f, .26f) : new Vector2(index == 1 ? -.28f : .28f, -.26f);
                case 4: return new Vector2(index % 2 == 0 ? -.26f : .26f, index < 2 ? .26f : -.28f);
                case 5: return index < 3 ? new Vector2((index - 1) * .31f, .26f) : new Vector2(index == 3 ? -.22f : .22f, -.28f);
                // The front row bends around the printed number; its middle base sits just above it.
                default: return index == 4 ? new Vector2(.09f, .06f)
                    : new Vector2((index % 3 - 1) * .32f, index < 3 ? .27f : -.28f);
            }
        }
    }
}
