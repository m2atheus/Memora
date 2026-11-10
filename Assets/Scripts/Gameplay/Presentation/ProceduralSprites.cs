using System;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Tiny anti-aliased shapes generated once at runtime (no new image assets): active-piece marker,
    /// match badge, soft glow, ring and circle. Colors are baked white unless stated, so Image.color tints them.
    /// </summary>
    public static class ProceduralSprites
    {
        private static Sprite arrow, check, glow, ring, circle, cloud;

        /// <summary>
        /// A complete, uncropped cartoon cloud (the illustrated cloud files are cut at their edges because they were
        /// drawn to sit against the screen border). White top fading to a soft sky blue at the base.
        /// </summary>
        public static Sprite Cloud => cloud != null ? cloud : cloud = Create("Cloud", 256, 128, new Vector2(.5f, .5f), (p, w, h) =>
        {
            float d = CapsuleDistance(p, new Vector2(46f, 36f), new Vector2(210f, 36f), 22f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(84f, 62f)) - 36f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(132f, 74f)) - 44f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(182f, 60f)) - 32f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(56f, 46f)) - 24f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(206f, 44f)) - 22f);
            float shade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 100f, p.y));
            Color color = Color.Lerp(new Color(.80f, .88f, 1f), Color.white, shade);
            color.a = Mathf.Clamp01(.5f - d);
            return color;
        });

        private static Sprite shine;

        /// <summary>
        /// 9-sliced rounded rectangle (32 px corners) whose white alpha fades from top to bottom: a soft highlight
        /// for the top of a frame, so a flat colour reads like the reference's sky-blue gradient.
        /// </summary>
        public static Sprite RoundedShine => shine != null ? shine : shine = Create("RoundedShine", 128, 128, new Vector2(.5f, .5f), (p, w, h) =>
        {
            Vector2 inner = new Vector2(Mathf.Clamp(p.x, 32f, 96f), Mathf.Clamp(p.y, 32f, 96f));
            float d = Vector2.Distance(p, inner) - 32f;
            float fade = Mathf.SmoothStep(0f, 1f, p.y / 128f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - d) * fade);
        }, new Vector4(32f, 32f, 32f, 32f));

        private static float CapsuleDistance(Vector2 p, Vector2 a, Vector2 b, float radius) => SegmentDistance(p, a, b) - radius;

        /// <summary>Rounded downward marker, warm yellow with a dark outline matching the cartoon pieces.</summary>
        public static Sprite Arrow => arrow != null ? arrow : arrow = Create("ActiveArrow", 64, 52, new Vector2(.5f, 0f), (p, w, h) =>
        {
            Vector2[] corners = { new Vector2(10f, 44f), new Vector2(54f, 44f), new Vector2(32f, 10f) };
            float distance = TriangleDistance(p, corners) - 5f;
            return Outlined(distance, 3.5f, new Color(1f, .83f, .27f, 1f), new Color(.36f, .23f, .07f, 1f));
        });

        /// <summary>Green circle with a white check mark and a dark-green rim.</summary>
        public static Sprite Check => check != null ? check : check = Create("MatchBadge", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
        {
            Vector2 center = new Vector2(32f, 32f);
            float disc = Vector2.Distance(p, center) - 28f;
            Color body = Outlined(disc, 3f, new Color(.24f, .75f, .42f, 1f), new Color(.1f, .43f, .22f, 1f));
            float mark = Mathf.Min(SegmentDistance(p, new Vector2(19f, 33f), new Vector2(28f, 23f)),
                SegmentDistance(p, new Vector2(28f, 23f), new Vector2(46f, 42f))) - 4f;
            float markAlpha = Mathf.Clamp01(.5f - mark);
            Color result = Color.Lerp(body, Color.white, markAlpha * (body.a > 0f ? 1f : 0f));
            result.a = body.a;
            return result;
        });

        /// <summary>Radial white glow with smooth falloff.</summary>
        public static Sprite Glow => glow != null ? glow : glow = Create("SoftGlow", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
        {
            float d = Vector2.Distance(p, new Vector2(32f, 32f)) / 32f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        });

        /// <summary>Thin white ring with soft edges.</summary>
        public static Sprite Ring => ring != null ? ring : ring = Create("Ring", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
        {
            float d = Mathf.Abs(Vector2.Distance(p, new Vector2(32f, 32f)) - 26f) - 3f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - d));
        });

        private static Sprite forward, passTurn;

        /// <summary>Rounded white arrow pointing right (mirror it with a negative X scale to point left).</summary>
        public static Sprite ForwardArrow => forward != null ? forward : forward = Create("ForwardArrow", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
        {
            float shaft = SegmentDistance(p, new Vector2(12f, 32f), new Vector2(36f, 32f)) - 6.5f;
            float head = TriangleDistance(p, new[] { new Vector2(30f, 52f), new Vector2(54f, 32f), new Vector2(30f, 12f) }) - 3f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - Mathf.Min(shaft, head)));
        });

        /// <summary>White circular arrow (clockwise): "the turn goes round to the next player".</summary>
        public static Sprite PassTurnArrow => passTurn != null ? passTurn : passTurn = Create("PassTurnArrow", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
        {
            Vector2 center = new Vector2(32f, 31f);
            const float radius = 19f, gapStart = 18f, gapEnd = 84f;
            Vector2 offset = p - center;
            float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            float ring = Mathf.Abs(offset.magnitude - radius) - 5f;
            // Outside the gap the ring is solid; inside it, the distance to the nearest arc end keeps round caps.
            if (angle > gapStart && angle < gapEnd)
            {
                Vector2 a = center + radius * new Vector2(Mathf.Cos(gapStart * Mathf.Deg2Rad), Mathf.Sin(gapStart * Mathf.Deg2Rad));
                ring = Vector2.Distance(p, a) - 5f;
            }
            // Arrow head at the arc end (gapEnd), pointing clockwise.
            float end = gapEnd * Mathf.Deg2Rad;
            Vector2 radial = new Vector2(Mathf.Cos(end), Mathf.Sin(end));
            Vector2 tangent = new Vector2(radial.y, -radial.x);
            Vector2 tip = center + radial * radius + tangent * 13f;
            Vector2 baseCenter = center + radial * radius - tangent * 3f;
            float head = TriangleDistance(p, new[] { tip, baseCenter + radial * 12f, baseCenter - radial * 12f }) - 1.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - Mathf.Min(ring, head)));
        });

        private static Sprite shuffle;

        /// <summary>White "shuffle" icon: two rounded arrows crossing each other, both pointing right.</summary>
        public static Sprite ShuffleArrows => shuffle != null ? shuffle : shuffle = Create("ShuffleArrows", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
        {
            const float stroke = 4.5f;
            float lines = Mathf.Min(
                Mathf.Min(SegmentDistance(p, new Vector2(9f, 18f), new Vector2(20f, 18f)), SegmentDistance(p, new Vector2(20f, 18f), new Vector2(38f, 46f))),
                Mathf.Min(SegmentDistance(p, new Vector2(38f, 46f), new Vector2(46f, 46f)), SegmentDistance(p, new Vector2(9f, 46f), new Vector2(20f, 46f))));
            lines = Mathf.Min(lines, Mathf.Min(SegmentDistance(p, new Vector2(20f, 46f), new Vector2(38f, 18f)), SegmentDistance(p, new Vector2(38f, 18f), new Vector2(46f, 18f))));
            float heads = Mathf.Min(
                TriangleDistance(p, new[] { new Vector2(44f, 56f), new Vector2(58f, 46f), new Vector2(44f, 36f) }),
                TriangleDistance(p, new[] { new Vector2(44f, 28f), new Vector2(58f, 18f), new Vector2(44f, 8f) })) - 1.5f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - Mathf.Min(lines - stroke, heads)));
        });

        /// <summary>Solid anti-aliased white circle.</summary>
        public static Sprite Circle => circle != null ? circle : circle = Create("Circle", 64, 64, new Vector2(.5f, .5f), (p, w, h) =>
            new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - (Vector2.Distance(p, new Vector2(32f, 32f)) - 30f))));

        private static Color Outlined(float distance, float border, Color fill, Color outline)
        {
            Color color = Color.Lerp(fill, outline, Mathf.Clamp01(.5f + distance + border));
            color.a = Mathf.Clamp01(.5f - distance);
            return color;
        }

        private static Sprite Create(string name, int width, int height, Vector2 pivot, Func<Vector2, int, int, Color> shade, Vector4 border = default)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = shade(new Vector2(x + .5f, y + .5f), width, height);
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot, 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, edge) / edge.sqrMagnitude);
            return Vector2.Distance(p, a + edge * t);
        }

        /// <summary>Exact signed distance (positive outside) to a triangle of either winding.</summary>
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
    }
}
