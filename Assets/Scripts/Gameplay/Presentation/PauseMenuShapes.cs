using System;

namespace Memora.Gameplay
{
    /// <summary>
    /// Pure pixel math of the pause menu's procedural sprites (no UnityEngine dependency, so the very same shapes can
    /// be rendered outside Unity for previews). Every function returns a NEUTRAL colour (white or grey) with an
    /// anti-aliased alpha; the piece colour is applied later by Image.color / a vertex gradient, so one sprite serves
    /// all six piece colours. Coordinates are texture pixels with y pointing DOWN (row 0 = top), pixel centres at +.5.
    /// </summary>
    public static class PauseMenuShapes
    {
        public struct Pixel
        {
            public float R, G, B, A;
            public Pixel(float r, float g, float b, float a) { R = r; G = g; B = b; A = a; }
            public static Pixel White(float a) { return new Pixel(1f, 1f, 1f, a); }
            public static Pixel Grey(float shade, float a) { return new Pixel(shade, shade, shade, a); }
        }

        // ------------------------------------------------------------------ helpers

        public static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

        /// <summary>GLSL smoothstep.</summary>
        public static float Ramp(float e0, float e1, float x)
        {
            float t = Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Signed distance to a rounded box centred at the origin (half size includes the radius).</summary>
        public static float Box(float x, float y, float halfX, float halfY, float radius)
        {
            float dx = Math.Abs(x) - halfX + radius, dy = Math.Abs(y) - halfY + radius;
            float ox = Math.Max(dx, 0f), oy = Math.Max(dy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(dx, dy), 0f) - radius;
        }

        // ------------------------------------------------------------------ outline tube (9-sliced)

        /// <summary>
        /// Rounded outline with a "tube" profile, 9-sliced like CelebrationSprites.Rounded but at 2x (square texture of
        /// <paramref name="size"/> px, corner <paramref name="corner"/> px): darker grey at both edges of the stroke,
        /// white in the middle. Tinted with the piece colour it reads as a rounded, lit frame (dark outer and inner
        /// lines, bright centre), with a single anti-aliased edge on each side and uniform thickness.
        /// </summary>
        public static Pixel Tube(float x, float y, float size, float corner, float stroke)
        {
            float half = size * .5f;
            return TubeProfile(Box(x - half, y - half, half, half, corner), stroke);
        }

        /// <summary>The tube's shade and coverage at signed distance <paramref name="d"/> from the outer edge.</summary>
        public static Pixel TubeProfile(float d, float stroke)
        {
            float alpha = Math.Min(Clamp01(.5f - d), Clamp01(.5f + d + stroke));
            if (alpha <= 0f) return Pixel.White(0f);
            float t = Clamp01(-d / stroke); // 0 outer edge .. 1 inner edge
            float shade = .7f + .3f * Ramp(0f, .3f, t) * (1f - Ramp(.66f, 1f, t));
            return Pixel.Grey(shade, alpha);
        }

        // ------------------------------------------------------------------ dynamic palette

        public struct Rgb
        {
            public float R, G, B;
            public Rgb(float r, float g, float b) { R = r; G = g; B = b; }
            public static Rgb Lerp(Rgb a, Rgb b, float t) { return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t); }
        }

        /// <summary>Every colour of the pause card derived from ONE piece colour (hue kept, value/saturation adjusted).</summary>
        public sealed class Palette
        {
            public Rgb HeaderTop, HeaderBottom, Lip, Rim, Frame, TitleOutline, TitleShadow, IconBars, CapsuleFill, CapsuleEdge, Divider;
        }

        public static Palette PaletteFor(Rgb piece)
        {
            float h, s, v;
            ToHsv(piece, out h, out s, out v);
            var white = new Rgb(1f, 1f, 1f);
            var p = new Palette();
            p.HeaderTop = FromHsv(h, s * .86f, Math.Min(1f, v * 1.06f));
            p.HeaderBottom = FromHsv(h, Math.Min(1f, s * 1.05f), v * .84f);
            p.Lip = FromHsv(h, Math.Min(1f, s * 1.08f), v * .68f);
            p.Rim = Rgb.Lerp(piece, white, .6f);
            p.Frame = FromHsv(h, s * .95f, Math.Min(1f, v * 1.04f));
            p.TitleOutline = FromHsv(h, Math.Min(1f, s * 1.05f), v * .42f);
            p.TitleShadow = FromHsv(h, s, v * .28f);
            p.IconBars = p.HeaderBottom;
            p.CapsuleFill = Rgb.Lerp(piece, white, .86f);
            p.CapsuleEdge = Rgb.Lerp(piece, white, .56f);
            p.Divider = Rgb.Lerp(piece, white, .5f);
            return p;
        }

        public static void ToHsv(Rgb c, out float h, out float s, out float v)
        {
            float max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B)), delta = max - min;
            v = max;
            s = max <= 0f ? 0f : delta / max;
            if (delta <= 0f) { h = 0f; return; }
            if (max == c.R) h = ((c.G - c.B) / delta) % 6f;
            else if (max == c.G) h = (c.B - c.R) / delta + 2f;
            else h = (c.R - c.G) / delta + 4f;
            h /= 6f;
            if (h < 0f) h += 1f;
        }

        public static Rgb FromHsv(float h, float s, float v)
        {
            s = Clamp01(s); v = Clamp01(v);
            float c = v * s, hp = h * 6f, x = c * (1f - Math.Abs(hp % 2f - 1f)), m = v - c;
            float r, g, b;
            if (hp < 1f) { r = c; g = x; b = 0f; }
            else if (hp < 2f) { r = x; g = c; b = 0f; }
            else if (hp < 3f) { r = 0f; g = c; b = x; }
            else if (hp < 4f) { r = 0f; g = x; b = c; }
            else if (hp < 5f) { r = x; g = 0f; b = c; }
            else { r = c; g = 0f; b = x; }
            return new Rgb(r + m, g + m, b + m);
        }

        // ------------------------------------------------------------------ header (fixed size)

        /// <summary>Lower edge of the header: a gentle symmetric wave (lower in the middle and at the sides).</summary>
        public static float WaveEdge(float x, float width, float edge, float amplitude)
        {
            float u = x / width;
            return edge + amplitude * (float)Math.Cos(2.0 * Math.PI * 2.0 * (u - .5) * .85);
        }

        /// <summary>Signed distance (approximate, in px) to the header band: rounded top corners, wavy bottom.</summary>
        private static float HeaderDistance(float x, float y, float width, float height, float radius, float edge, float amplitude)
        {
            // Rounded box from the top, taller than the band so only its top corners matter; the wave cuts the bottom.
            float top = Box(x - width * .5f, y - (height + radius) * .5f, width * .5f, (height + radius) * .5f, radius);
            float wave = y - WaveEdge(x, width, edge, amplitude);
            return Math.Max(top, wave);
        }

        public enum HeaderPart { Band, Lip, Rim }

        /// <summary>
        /// The three layers of the header, all in one texture frame (<paramref name="width"/> x <paramref name="height"/>
        /// px) so they line up exactly:
        ///   Band ─ the whole header: rounded top corners, wavy lower edge (white; a vertical gradient colours it);
        ///   Lip  ─ a strip of <paramref name="lip"/> px along the inside of the wave (white; tinted with a deep shade);
        ///   Rim  ─ a thin light line of <paramref name="rim"/> px just below the wave (white; tinted with a pale shade).
        /// </summary>
        public static Pixel Header(HeaderPart part, float x, float y, float width, float height, float radius, float edge, float amplitude,
            float lip, float rim)
        {
            float d = HeaderDistance(x, y, width, height, radius, edge, amplitude);
            float wave = WaveEdge(x, width, edge, amplitude) - y; // > 0 above the wave
            switch (part)
            {
                case HeaderPart.Band:
                    return Pixel.White(Clamp01(.5f - d));
                case HeaderPart.Lip:
                {
                    float inside = Clamp01(.5f - d);
                    float strip = 1f - Ramp(lip * .55f, lip, wave);
                    return Pixel.White(inside * strip);
                }
                default:
                {
                    float below = Clamp01(.5f - wave);            // starts at the wave
                    float strip = 1f - Ramp(rim - 1f, rim, -wave); // ends rim px below it
                    float sides = Clamp01(.5f + Math.Min(x, width - x));
                    return Pixel.White(below * strip * sides);
                }
            }
        }

        // ------------------------------------------------------------------ small decorations

        /// <summary>
        /// Crescent highlight for the header's top-left corner (mirror it for the right one): an arc hugging the corner,
        /// thick in the middle and tapering to points, with soft edges. White; drawn at low opacity.
        /// </summary>
        public static Pixel Glint(float x, float y, float size)
        {
            float cx = size * .66f, cy = size * .66f, r = size * .44f;
            float dx = x - cx, dyUp = cy - y;
            double angle = Math.Atan2(dyUp, dx) * 180.0 / Math.PI; // 90 = up, 180 = left
            if (angle < 0) angle += 360.0;
            float t = (float)((angle - 92.0) / (178.0 - 92.0));
            if (t <= 0f || t >= 1f) return Pixel.White(0f);
            float width = size * .15f * (float)Math.Pow(Math.Sin(Math.PI * t), .7);
            float dist = Math.Abs((float)Math.Sqrt(dx * dx + dyUp * dyUp) - r) - width * .5f;
            float soft = size * .02f + 1f;
            return Pixel.White(1f - Ramp(-soft, soft, dist));
        }

        /// <summary>
        /// Three-stroke yellow burst fanning to the LEFT from the right-middle of a square of <paramref name="size"/> px
        /// (mirror it for the right side): three separate chunky rounded strokes, thicker at the outer end, a
        /// light-to-golden fill and a thin orange outline. Fixed colours (it is a decoration, not tinted).
        /// </summary>
        public static Pixel Spark(float x, float y, float size)
        {
            float ax = size * .96f, ay = size * .5f;
            float best = float.MaxValue, across = 0f;
            double[] angles = { 140.0, 180.0, 220.0 };
            float[] lengths = { .36f, .44f, .36f };
            for (int i = 0; i < 3; i++)
            {
                double a = angles[i] * Math.PI / 180.0;
                float dirX = (float)Math.Cos(a), dirY = -(float)Math.Sin(a); // y down
                float start = size * .3f, end = start + size * lengths[i];
                float px = x - ax, py = y - ay;
                float along = px * dirX + py * dirY;
                float t = Clamp01((along - start) / (end - start));
                float cxp = ax + dirX * (start + (end - start) * t), cyp = ay + dirY * (start + (end - start) * t);
                float r = size * (.055f + .05f * t);
                float ddx = x - cxp, ddy = y - cyp;
                float d = (float)Math.Sqrt(ddx * ddx + ddy * ddy) - r;
                if (d < best)
                {
                    best = d;
                    // Position across the stroke (-1 top side .. 1 bottom side) for the shading.
                    float nx = -dirY, ny = dirX;
                    across = r > 0f ? Math.Max(-1f, Math.Min(1f, (ddx * nx + ddy * ny) / r)) : 0f;
                    if (dirX < 0f) across = -across;
                }
            }
            float alpha = Clamp01(.5f - best);
            if (alpha <= 0f) return Pixel.White(0f);
            float light = Clamp01(.5f - across * .5f);
            float fr = 1f, fg = .78f + .14f * light, fb = .1f + .32f * light;
            float outline = Ramp(-size * .032f, -size * .008f, best);
            fr = fr + (.91f - fr) * outline; fg = fg + (.52f - fg) * outline; fb = fb + (.04f - fb) * outline;
            return new Pixel(fr, fg, fb, alpha);
        }
    }
}
