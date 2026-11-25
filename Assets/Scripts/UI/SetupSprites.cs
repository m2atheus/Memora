using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memora.UI
{
    /// <summary>
    /// Sprites of the "Preparar partida" screen, drawn by code once at runtime (signed distance fields, anti-aliased
    /// edges, real transparency), like <see cref="Memora.Gameplay.CelebrationSprites"/>. None carries text, numbers or
    /// characters: TMP labels and the original 2.5D piece sprites go on top of them.
    ///   • White icons, tinted by Image.color: <see cref="Person"/>, <see cref="Pair"/>, <see cref="Group"/>,
    ///     <see cref="Gamepad"/>, <see cref="Shuffle"/>, <see cref="Check"/>, <see cref="Strokes"/>, <see cref="Disc"/>.
    ///   • Illustrations with baked colours: <see cref="StarGold"/>, <see cref="StarEmpty"/>.
    ///   • 9-sliced shapes (white, tinted): <see cref="RoundedTop"/> and <see cref="RoundedTopGradient"/> (only the top
    ///     corners rounded: section headers). Corner radius in UI units = <see cref="CornerPixels"/> /
    ///     Image.pixelsPerUnitMultiplier (see <see cref="CornerMultiplier"/>).
    /// <see cref="Render"/> returns a readable texture of any of them (the editor exports them as PNG files).
    /// </summary>
    public static class SetupSprites
    {
        public const float CornerPixels = 48f;
        private const int SliceSize = 128;

        public static float CornerMultiplier(float radius) => CornerPixels / Mathf.Max(1f, radius);

        public static readonly string[] Names =
        {
            "Person", "Pair", "Group", "Gamepad", "Shuffle", "Check", "Strokes", "Disc", "StarGold", "StarEmpty", "RoundedTop", "RoundedTopGradient",
            "Speaker", "SpeakerOff"
        };

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>One person (head and shoulders): "1 jogador" and the "Nomes e personagens" heading.</summary>
        public static Sprite Person => Get("Person");
        /// <summary>Two people, the second one behind: "2 jogadores".</summary>
        public static Sprite Pair => Get("Pair");
        /// <summary>Three people, the middle one in front: 3 or more players and the "Quantos vão jogar?" heading.</summary>
        public static Sprite Group => Get("Group");
        /// <summary>Game controller: the "Dificuldade" heading.</summary>
        public static Sprite Gamepad => Get("Gamepad");
        /// <summary>Two crossing arrows: the "trocar personagem" button.</summary>
        public static Sprite Shuffle => Get("Shuffle");
        /// <summary>Check mark: the selected difficulty.</summary>
        public static Sprite Check => Get("Check");
        /// <summary>Three short strokes fanning to the left (mirror for the right side): decorations beside a piece.</summary>
        public static Sprite Strokes => Get("Strokes");
        /// <summary>Plain anti-aliased disc (badges, glows behind icons).</summary>
        public static Sprite Disc => Get("Disc");
        /// <summary>Gold star with a warm outline and a small highlight.</summary>
        public static Sprite StarGold => Get("StarGold");
        /// <summary>The same star in a neutral grey.</summary>
        public static Sprite StarEmpty => Get("StarEmpty");
        /// <summary>Rounded rectangle with only the top corners rounded (9-sliced).</summary>
        public static Sprite RoundedTop => Get("RoundedTop");
        /// <summary><see cref="RoundedTop"/> shaded white at the top to a soft grey at the bottom (tinted: a gentle gradient).</summary>
        public static Sprite RoundedTopGradient => Get("RoundedTopGradient");
        /// <summary>Loudspeaker with two sound waves: "som ligado".</summary>
        public static Sprite Speaker => Get("Speaker");
        /// <summary>Loudspeaker with a small cross instead of the waves: "sem som".</summary>
        public static Sprite SpeakerOff => Get("SpeakerOff");

        private static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out Sprite sprite) && sprite != null) return sprite;
            Texture2D texture = Render(name, false);
            Vector4 border = name.StartsWith("RoundedTop", StringComparison.Ordinal) ? Vector4.one * CornerPixels : Vector4.zero;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = "Setup" + name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            cache[name] = sprite;
            return sprite;
        }

        /// <summary>Draws one sprite's pixels. <paramref name="readable"/> keeps the texture readable (PNG export).</summary>
        public static Texture2D Render(string name, bool readable)
        {
            switch (name)
            {
                case "Person": return Draw(name, 128, 128, readable, PersonPixel);
                case "Pair": return Draw(name, 128, 128, readable, PairPixel);
                case "Group": return Draw(name, 160, 128, readable, GroupPixel);
                case "Gamepad": return Draw(name, 160, 128, readable, GamepadPixel);
                case "Shuffle": return Draw(name, 128, 128, readable, ShufflePixel);
                case "Check": return Draw(name, 128, 128, readable, CheckPixel);
                case "Strokes": return Draw(name, 96, 96, readable, StrokesPixel);
                case "Disc": return Draw(name, 128, 128, readable, DiscPixel);
                case "Speaker": return Draw(name, 128, 128, readable, p => SpeakerPixel(p, true));
                case "SpeakerOff": return Draw(name, 128, 128, readable, p => SpeakerPixel(p, false));
                case "StarGold": return Draw(name, 128, 128, readable, p => StarPixel(p, true));
                case "StarEmpty": return Draw(name, 128, 128, readable, p => StarPixel(p, false));
                case "RoundedTop": return Draw(name, SliceSize, SliceSize, readable, p => White(Mathf.Clamp01(.5f - RoundedTopDistance(p))));
                case "RoundedTopGradient":
                    return Draw(name, SliceSize, SliceSize, readable, p =>
                    {
                        float shade = Mathf.Lerp(.78f, 1f, Ramp(0f, SliceSize, p.y));
                        return new Color(shade, shade, shade, Mathf.Clamp01(.5f - RoundedTopDistance(p)));
                    });
                default: throw new ArgumentException("Unknown setup sprite: " + name, nameof(name));
            }
        }

        // =============================================================================================================
        // Icons (y up, texture pixels)
        // =============================================================================================================

        /// <summary>A person: round head over rounded shoulders, a clear gap between them.</summary>
        private static float PersonShape(Vector2 p, Vector2 center, float scale)
        {
            Vector2 q = (p - center) / scale;
            Vector2 head = new Vector2(0f, 26f);
            float headDistance = Vector2.Distance(q, head) - 22f;
            float body = Box(q - new Vector2(0f, -30f), new Vector2(38f, 28f), 26f);
            body = Mathf.Max(body, -(Vector2.Distance(q, head) - 29f));
            body = Mathf.Max(body, -q.y - 58f);
            return Mathf.Min(headDistance, body) * scale;
        }

        private static Color PersonPixel(Vector2 p) => White(Mathf.Clamp01(.5f - PersonShape(p, new Vector2(64f, 62f), 1f)));

        private static Color PairPixel(Vector2 p)
        {
            float front = PersonShape(p, new Vector2(50f, 58f), .86f);
            float back = PersonShape(p, new Vector2(88f, 66f), .74f);
            back = Mathf.Max(back, -(front - 7f));
            return White(Mathf.Clamp01(.5f - Mathf.Min(front, back)));
        }

        private static Color GroupPixel(Vector2 p)
        {
            float front = PersonShape(p, new Vector2(80f, 56f), .84f);
            float left = PersonShape(p, new Vector2(38f, 66f), .68f);
            float right = PersonShape(p, new Vector2(122f, 66f), .68f);
            float gap = front - 7f;
            left = Mathf.Max(left, -gap);
            right = Mathf.Max(right, -gap);
            return White(Mathf.Clamp01(.5f - Mathf.Min(front, Mathf.Min(left, right))));
        }

        /// <summary>A rounded controller with two grips, a cut-out cross on the left and two buttons on the right.</summary>
        private static Color GamepadPixel(Vector2 p)
        {
            float body = Box(p - new Vector2(80f, 70f), new Vector2(64f, 34f), 30f);
            float grips = Mathf.Min(Vector2.Distance(p, new Vector2(42f, 46f)) - 28f, Vector2.Distance(p, new Vector2(118f, 46f)) - 28f);
            float shape = Mathf.Min(body, grips);
            Vector2 pad = new Vector2(48f, 70f);
            float cross = Mathf.Min(Box(p - pad, new Vector2(17f, 6f), 2.5f), Box(p - pad, new Vector2(6f, 17f), 2.5f));
            float buttons = Mathf.Min(Vector2.Distance(p, new Vector2(108f, 80f)) - 8f, Vector2.Distance(p, new Vector2(124f, 64f)) - 8f);
            shape = Mathf.Max(shape, -cross);
            shape = Mathf.Max(shape, -buttons);
            return White(Mathf.Clamp01(.5f - shape));
        }

        /// <summary>Two arrows crossing in an X between two straight runs, heads pointing right; the rising one passes over.</summary>
        private static Color ShufflePixel(Vector2 p)
        {
            const float half = 6.5f;
            float rising = Mathf.Min(SegmentDistance(p, new Vector2(16f, 38f), new Vector2(46f, 38f)),
                Mathf.Min(SegmentDistance(p, new Vector2(46f, 38f), new Vector2(80f, 90f)), SegmentDistance(p, new Vector2(80f, 90f), new Vector2(100f, 90f)))) - half;
            float falling = Mathf.Min(SegmentDistance(p, new Vector2(16f, 90f), new Vector2(46f, 90f)),
                Mathf.Min(SegmentDistance(p, new Vector2(46f, 90f), new Vector2(80f, 38f)), SegmentDistance(p, new Vector2(80f, 38f), new Vector2(100f, 38f)))) - half;
            float upperHead = TriangleDistance(p, new[] { new Vector2(96f, 108f), new Vector2(120f, 90f), new Vector2(96f, 72f) }) - 2.5f;
            float lowerHead = TriangleDistance(p, new[] { new Vector2(96f, 56f), new Vector2(120f, 38f), new Vector2(96f, 20f) }) - 2.5f;
            rising = Mathf.Min(rising, upperHead);
            falling = Mathf.Min(falling, lowerHead);
            falling = Mathf.Max(falling, -(rising - 6f));
            return White(Mathf.Clamp01(.5f - Mathf.Min(rising, falling)));
        }

        private static Color CheckPixel(Vector2 p)
        {
            float check = Mathf.Min(SegmentDistance(p, new Vector2(30f, 66f), new Vector2(54f, 40f)), SegmentDistance(p, new Vector2(54f, 40f), new Vector2(100f, 88f))) - 11f;
            return White(Mathf.Clamp01(.5f - check));
        }

        private static Color StrokesPixel(Vector2 p)
        {
            // Three separate rays radiating to the left from a point beyond the right edge (they never meet).
            float a = SegmentDistance(p, new Vector2(66f, 48f), new Vector2(28f, 48f)) - 6f;
            float b = SegmentDistance(p, new Vector2(62f, 70f), new Vector2(34f, 88f)) - 5.5f;
            float c = SegmentDistance(p, new Vector2(62f, 26f), new Vector2(34f, 8f)) - 5.5f;
            return White(Mathf.Clamp01(.5f - Mathf.Min(a, Mathf.Min(b, c))));
        }

        private static Color DiscPixel(Vector2 p) => White(Mathf.Clamp01(.5f - (Vector2.Distance(p, new Vector2(64f, 64f)) - 62f)));

        /// <summary>A rounded loudspeaker (box and cone) with two round waves, or a cross when the sound is off.</summary>
        private static Color SpeakerPixel(Vector2 p, bool on)
        {
            float box = Box(p - new Vector2(30f, 64f), new Vector2(13f, 15f), 4f);
            float cone = TriangleDistance(p, new[] { new Vector2(34f, 64f), new Vector2(70f, 102f), new Vector2(70f, 26f) }) - 3f;
            cone = Mathf.Max(cone, p.x - 70f);
            float speaker = Mathf.Min(box, cone);
            float extra;
            if (on)
            {
                // Two arcs centred on the cone's mouth, each limited to about +/-48 degrees.
                Vector2 q = p - new Vector2(58f, 64f);
                float angle = Mathf.Abs(Mathf.Atan2(q.y, q.x));
                float limit = 48f * Mathf.Deg2Rad;
                float Arc(float radius)
                {
                    if (angle <= limit) return Mathf.Abs(q.magnitude - radius) - 5.5f;
                    Vector2 end = new Vector2(Mathf.Cos(limit), Mathf.Sin(limit) * Mathf.Sign(q.y)) * radius;
                    return Vector2.Distance(q, end) - 5.5f;
                }
                extra = Mathf.Min(Arc(30f), Arc(49f));
            }
            else
            {
                extra = Mathf.Min(SegmentDistance(p, new Vector2(84f, 48f), new Vector2(114f, 80f)),
                    SegmentDistance(p, new Vector2(84f, 80f), new Vector2(114f, 48f))) - 6.5f;
            }
            return White(Mathf.Clamp01(.5f - Mathf.Min(speaker, extra)));
        }

        /// <summary>Rounded five-pointed star: gold (warm gradient, orange rim, highlight) or neutral grey.</summary>
        private static Color StarPixel(Vector2 p, bool gold)
        {
            Vector2 q = p - new Vector2(64f, 60f);
            float star = Star5(q, 54f, .5f) - 7f;
            if (star > 2f) return Color.clear;
            float t = Ramp(8f, 120f, p.y);
            Color light = gold ? new Color32(255, 236, 110, 255) : new Color32(232, 236, 243, 255);
            Color deep = gold ? new Color32(255, 180, 12, 255) : new Color32(190, 198, 211, 255);
            Color rim = gold ? new Color32(222, 128, 6, 255) : new Color32(160, 169, 185, 255);
            Color body = Color.Lerp(deep, light, t);
            Color color = Outlined(star, 6f, body, rim);
            // A soft highlight on the upper-left arm.
            float shine = Vector2.Distance(new Vector2(q.x * .8f + q.y * .35f, q.y - q.x * .35f), new Vector2(-6f, 24f)) - 10f;
            float highlight = Mathf.Clamp01(.5f - shine) * (gold ? .75f : .6f);
            Color result = Color.Lerp(color, new Color(1f, 1f, 1f, color.a), highlight * Mathf.Clamp01(-star - 6f));
            result.a = color.a;
            return result;
        }

        /// <summary>Distance to the 128 px square with the top corners rounded (radius 48) and square bottom corners.</summary>
        private static float RoundedTopDistance(Vector2 p)
        {
            Vector2 q = p - new Vector2(SliceSize * .5f, SliceSize * .5f);
            float half = SliceSize * .5f;
            if (q.y <= 0f) return Mathf.Max(Mathf.Abs(q.x) - half, Mathf.Abs(q.y) - half);
            return Box(q, new Vector2(half, half), CornerPixels);
        }

        // =============================================================================================================
        // Helpers
        // =============================================================================================================

        private static Color White(float alpha) => new Color(1f, 1f, 1f, alpha);

        private static Color Outlined(float distance, float border, Color fill, Color outline)
        {
            Color color = Color.Lerp(fill, outline, Mathf.Clamp01(.5f + distance + border));
            color.a = Mathf.Clamp01(.5f - distance);
            return color;
        }

        private static float Ramp(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Box(Vector2 q, Vector2 half, float radius)
        {
            Vector2 d = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - half + new Vector2(radius, radius);
            Vector2 outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, edge) / edge.sqrMagnitude);
            return Vector2.Distance(p, a + edge * t);
        }

        private static float TriangleDistance(Vector2 point, Vector2[] corners)
        {
            float sign = Mathf.Sign((corners[1].x - corners[0].x) * (corners[2].y - corners[0].y) - (corners[1].y - corners[0].y) * (corners[2].x - corners[0].x));
            bool inside = true;
            float nearest = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 3], edge = b - a;
                if (Vector2.Dot(point - a, new Vector2(edge.y, -edge.x) * sign) > 0f) inside = false;
                nearest = Mathf.Min(nearest, SegmentDistance(point, a, b));
            }
            return inside ? -nearest : nearest;
        }

        /// <summary>Signed distance to a five-pointed star pointing up (outer radius r, inner ratio rf).</summary>
        private static float Star5(Vector2 p, float r, float rf)
        {
            Vector2 k1 = new Vector2(.809016994f, -.587785252f), k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        private static Texture2D Draw(string name, int width, int height, bool readable, Func<Vector2, Color> shade)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Setup" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = shade(new Vector2(x + .5f, y + .5f));
            texture.SetPixels(pixels);
            texture.Apply(false, !readable);
            return texture;
        }
    }
}
