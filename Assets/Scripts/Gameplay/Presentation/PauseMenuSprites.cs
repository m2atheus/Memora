using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Sprites of the pause menu drawn by code once (shapes in <see cref="PauseMenuShapes"/>), at 2 texture pixels per
    /// UI unit so they stay crisp at 1080p and above. All but the spark are neutral (white/grey) and take the active
    /// piece's colour through Image.color or <see cref="Memora.UI.UIVerticalGradient"/>: one set of sprites for the
    /// six colours. Cached per parameters.
    /// </summary>
    public static class PauseMenuSprites
    {
        /// <summary>Texture pixels per UI unit.</summary>
        public const int Scale = 2;
        private const int TubeSize = 256;
        private const float TubeCorner = 96f;

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>
        /// pixelsPerUnitMultiplier giving the tube a corner radius of <paramref name="radius"/> UI units. The sprite has
        /// 100 x Scale px per unit, so a 96 px border shows as 96 / (Scale x multiplier) units.
        /// </summary>
        public static float TubeMultiplier(float radius) => TubeCorner / (Scale * Mathf.Max(1f, radius));

        /// <summary>The card's outline: a 9-sliced tube of <paramref name="stroke"/> units at corner <paramref name="radius"/>.</summary>
        public static Sprite Tube(float radius, float stroke)
        {
            // Texture pixels per UI unit at that corner: TubeCorner / radius.
            float pixels = Mathf.Round(stroke * TubeCorner / Mathf.Max(1f, radius) * 2f) * .5f;
            string key = "Tube" + pixels.ToString("0.#", CultureInfo.InvariantCulture);
            return Get(key, () => Create(key, TubeSize, TubeSize, (x, y) => PauseMenuShapes.Tube(x, y, TubeSize, TubeCorner, pixels),
                new Vector4(TubeCorner, TubeCorner, TubeCorner, TubeCorner)));
        }

        /// <summary>
        /// One layer of the header (band, lip or rim) for a header of <paramref name="width"/> x <paramref name="height"/>
        /// units: top corners of <paramref name="radius"/>, wave centred <paramref name="edge"/> units below the top with
        /// <paramref name="amplitude"/>, a lip of <paramref name="lip"/> and a rim of <paramref name="rim"/> units.
        /// </summary>
        public static Sprite Header(PauseMenuShapes.HeaderPart part, float width, float height, float radius, float edge, float amplitude, float lip, float rim)
        {
            string key = string.Format(CultureInfo.InvariantCulture, "Header{0}_{1}_{2}_{3}_{4}_{5}_{6}_{7}", part, width, height, radius, edge, amplitude, lip, rim);
            int w = Mathf.CeilToInt(width * Scale), h = Mathf.CeilToInt(height * Scale);
            return Get(key, () => Create(key, w, h, (x, y) => PauseMenuShapes.Header(part, x, y, w, h, radius * Scale, edge * Scale,
                amplitude * Scale, lip * Scale, rim * Scale), Vector4.zero));
        }

        /// <summary>Crescent highlight for the header's top-left corner, <paramref name="size"/> units square.</summary>
        public static Sprite Glint(float size)
        {
            int px = Mathf.CeilToInt(size * Scale);
            string key = "Glint" + px;
            return Get(key, () => Create(key, px, px, (x, y) => PauseMenuShapes.Glint(x, y, px), Vector4.zero));
        }

        /// <summary>Three-stroke yellow burst fanning to the left, <paramref name="size"/> units square.</summary>
        public static Sprite Spark(float size)
        {
            int px = Mathf.CeilToInt(size * Scale);
            string key = "Spark" + px;
            return Get(key, () => Create(key, px, px, (x, y) => PauseMenuShapes.Spark(x, y, px), Vector4.zero));
        }

        private static Sprite Get(string key, Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;
            sprite = make();
            cache[key] = sprite;
            return sprite;
        }

        /// <summary>Renders a shape (y down) into a texture (y up) and wraps it in a sprite.</summary>
        private static Sprite Create(string name, int width, int height, Func<float, float, PauseMenuShapes.Pixel> shade, Vector4 border)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Pause" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int target = (height - 1 - row) * width;
                for (int x = 0; x < width; x++)
                {
                    PauseMenuShapes.Pixel p = shade(x + .5f, row + .5f);
                    // Fully transparent texels keep a white colour, so bilinear filtering never pulls a dark fringe in.
                    pixels[target + x] = p.A <= 0f ? new Color32(255, 255, 255, 0) : (Color32)new Color(p.R, p.G, p.B, p.A);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100f * Scale, 0, SpriteMeshType.FullRect, border);
            sprite.name = "Pause" + name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
