using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Individual, reusable sprites of the end-of-match screen, drawn by code (signed distance fields with
    /// anti-aliased edges) once at runtime, like <see cref="ProceduralSprites"/>. No image of the reference is used and
    /// none of these sprites carries text, names, placements or characters: they are the pieces the screen is built
    /// from (panels, ribbons, trophy, medals, icons) and Unity components put the real data on top.
    ///   • 9-sliced shapes (white, tinted by Image.color): <see cref="Rounded"/>, <see cref="RoundedGradient"/>,
    ///     <see cref="RoundedGloss"/>, <see cref="SoftShadow"/>. Corner radius in UI units = <see cref="CornerPixels"/> /
    ///     Image.pixelsPerUnitMultiplier (see <see cref="CornerMultiplier"/>).
    ///   • Illustrations with baked colours: <see cref="Trophy"/>, <see cref="Laurel"/>, <see cref="Sparkle"/>,
    ///     <see cref="Burst"/>, <see cref="Medal"/>, <see cref="WithdrawnBadge"/>, <see cref="Sunburst"/>, <see cref="Rays"/>.
    ///   • White icons (tinted): <see cref="House"/>, <see cref="Play"/>.
    /// <see cref="Render"/> returns a readable texture of any of them, so an editor tool can export them as PNG files.
    /// </summary>
    public static class CelebrationSprites
    {
        /// <summary>Corner radius, in texture pixels, of the 9-sliced rounded sprites.</summary>
        public const float CornerPixels = 48f;
        private const int SliceSize = 128;

        /// <summary>pixelsPerUnitMultiplier giving a corner radius of <paramref name="radius"/> UI units.</summary>
        public static float CornerMultiplier(float radius) => CornerPixels / Mathf.Max(1f, radius);

        /// <summary>Blur, in texture pixels, of <see cref="RoundedShadow"/> (around a 48 px corner).</summary>
        public const float ShadowBlurPixels = 32f;
        private const int ShadowSize = 2 * (int)(ShadowBlurPixels + CornerPixels) + 16;

        public static readonly string[] Names =
        {
            "Rounded", "RoundedGradient", "RoundedGloss", "SoftShadow", "RoundedShadow", "RoundedRing6", "Trophy", "Laurel", "Sparkle", "Burst",
            "Medal1", "Medal2", "Medal3", "Medal4", "WithdrawnBadge", "Sunburst", "Rays", "House", "Play", "Save", "Flag", "Close",
            "Stopwatch", "StopwatchBadge", "StopwatchGold", "ArrowBack", "RoundedButter", "ShineMarks", "StopwatchNavy", "RecordStrokes", "ShineBand"
        };

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Rounded => Get("Rounded");
        /// <summary>White at the top to a soft grey at the bottom: a tinted colour reads as a gentle vertical gradient.</summary>
        public static Sprite RoundedGradient => Get("RoundedGradient");
        /// <summary>Translucent white highlight on the upper half (a glossy top for buttons and ribbons).</summary>
        public static Sprite RoundedGloss => Get("RoundedGloss");
        /// <summary>Blurred rounded rectangle for drop shadows (draw it larger than its owner, tinted dark).</summary>
        public static Sprite SoftShadow => Get("SoftShadow");
        /// <summary>
        /// Drop shadow in the SAME rounded shape as <see cref="Rounded"/> (48 px corner), blurred by
        /// <see cref="ShadowBlurPixels"/>. Drawn with the owner's <see cref="CornerMultiplier"/> and grown by
        /// <see cref="ShadowMargin"/>, it follows the owner's corners exactly (no square shadow corners poking out).
        /// </summary>
        public static Sprite RoundedShadow => Get("RoundedShadow");
        /// <summary>How far (UI units) a <see cref="RoundedShadow"/> extends around an owner of corner radius <paramref name="radius"/>.</summary>
        public static float ShadowMargin(float radius) => ShadowBlurPixels / CornerMultiplier(radius);

        /// <summary>
        /// Rounded OUTLINE (transparent inside, white, tinted by Image.color), 9-sliced like <see cref="Rounded"/>: a
        /// uniform stroke of <paramref name="stroke"/> UI units at corner radius <paramref name="radius"/>, inner and
        /// outer contours concentric. Drawn on top of a body, it hides the body's own edge, so there is a single clean
        /// anti-aliased edge on each side. Sprites are cached per stroke (half-pixel steps).
        /// </summary>
        public static Sprite RoundedRing(float radius, float stroke)
        {
            float pixels = Mathf.Clamp(Mathf.Round(stroke * CornerMultiplier(radius) * 2f) * .5f, 1f, CornerPixels - 1f);
            return Get("RoundedRing" + pixels.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
        }
        public static Sprite Trophy => Get("Trophy");
        /// <summary>Right-hand laurel branch (mirror it with a negative X scale for the left one).</summary>
        public static Sprite Laurel => Get("Laurel");
        public static Sprite Sparkle => Get("Sparkle");
        /// <summary>Three little celebration strokes fanning to the left (mirror for the right side).</summary>
        public static Sprite Burst => Get("Burst");
        public static Sprite WithdrawnBadge => Get("WithdrawnBadge");
        public static Sprite Sunburst => Get("Sunburst");
        public static Sprite Rays => Get("Rays");
        public static Sprite House => Get("House");
        public static Sprite Play => Get("Play");
        /// <summary>White floppy-disk "save" icon.</summary>
        public static Sprite Save => Get("Save");
        /// <summary>White waving flag on a pole ("Desistir").</summary>
        public static Sprite Flag => Get("Flag");
        /// <summary>White rounded "X" ("Cancelar").</summary>
        public static Sprite Close => Get("Close");
        /// <summary>Medal with ribbons: 1 gold, 2 silver, 3 bronze, 4+ blue. The number is a TMP label on top.</summary>
        public static Sprite Medal(int placement) => Get("Medal" + Mathf.Clamp(placement, 1, 4));
        /// <summary>White stopwatch icon (tinted): times on the final screen and in the records.</summary>
        public static Sprite Stopwatch => Get("Stopwatch");
        /// <summary>Coloured stopwatch (cream face, blue case, gold crown): the "Recordes" button and the records title.</summary>
        public static Sprite StopwatchBadge => Get("StopwatchBadge");
        /// <summary>Gold-cased stopwatch with a cream face and a blue crown: the "Melhores tempos" title icon.</summary>
        public static Sprite StopwatchGold => Get("StopwatchGold");
        /// <summary>White rounded arrow pointing left (tinted): the "Voltar" button.</summary>
        public static Sprite ArrowBack => Get("ArrowBack");
        /// <summary>
        /// 9-sliced rounded fill with a baked butter-gold gradient (#FFF6D5 → #FFE68B → #FFD43B, top to bottom), used at
        /// full height (corner radius = half the height) so the whole gradient spans the shape: the "Recordes" body.
        /// </summary>
        public static Sprite RoundedButter => Get("RoundedButter");
        /// <summary>White reflections (a curved stroke and a dot) for the top-left corner of the "Recordes" button.</summary>
        public static Sprite ShineMarks => Get("ShineMarks");
        /// <summary>Golden stopwatch outlined in navy, cream face, navy hand: the "Recordes" button icon.</summary>
        public static Sprite StopwatchNavy => Get("StopwatchNavy");
        /// <summary>Three short golden strokes fanning up-right, beside the "Recordes" stopwatch.</summary>
        public static Sprite RecordStrokes => Get("RecordStrokes");
        /// <summary>Soft white band (transparent at both sides): the diagonal light streak of the "Recordes" button.</summary>
        public static Sprite ShineBand => Get("ShineBand");

        private static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out Sprite sprite) && sprite != null) return sprite;
            Texture2D texture = Render(name, false);
            Vector4 border = IsSliced(name) ? new Vector4(CornerPixels, CornerPixels, CornerPixels, CornerPixels) : Vector4.zero;
            if (name == "SoftShadow") border = new Vector4(56f, 56f, 56f, 56f);
            if (name == "RoundedShadow") border = Vector4.one * (ShadowBlurPixels + CornerPixels);
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = "EndGame" + name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            cache[name] = sprite;
            return sprite;
        }

        private static bool IsSliced(string name) => name.StartsWith("Rounded") || name == "SoftShadow";

        /// <summary>Draws one sprite's pixels. <paramref name="readable"/> keeps the texture readable (PNG export).</summary>
        public static Texture2D Render(string name, bool readable)
        {
            switch (name)
            {
                case "Rounded": return Draw(name, SliceSize, SliceSize, readable, RoundedPixel);
                case "RoundedGradient": return Draw(name, SliceSize, SliceSize, readable, RoundedGradientPixel);
                case "RoundedGloss": return Draw(name, SliceSize, SliceSize, readable, RoundedGlossPixel);
                case "SoftShadow": return Draw(name, SliceSize, SliceSize, readable, SoftShadowPixel);
                case "Trophy": return Draw(name, 256, 256, readable, TrophyPixel);
                case "Laurel": return Draw(name, 128, 192, readable, LaurelPixel);
                case "Sparkle": return Draw(name, 128, 128, readable, SparklePixel);
                case "Burst": return Draw(name, 96, 96, readable, BurstPixel);
                case "WithdrawnBadge": return Draw(name, 128, 128, readable, WithdrawnPixel);
                case "Sunburst": return Draw(name, 256, 256, readable, SunburstPixel);
                case "Rays": return Draw(name, 256, 256, readable, RaysPixel);
                case "House": return Draw(name, 128, 128, readable, HousePixel);
                case "Play": return Draw(name, 128, 128, readable, PlayPixel);
                case "Save": return Draw(name, 128, 128, readable, SavePixel);
                case "Flag": return Draw(name, 128, 128, readable, FlagPixel);
                case "Close": return Draw(name, 128, 128, readable, ClosePixel);
                case "Stopwatch": return Draw(name, 128, 128, readable, StopwatchPixel);
                case "StopwatchBadge": return Draw(name, 160, 160, readable, StopwatchBadgePixel);
                case "StopwatchGold": return Draw(name, 160, 160, readable, StopwatchGoldPixel);
                case "ArrowBack": return Draw(name, 128, 128, readable, ArrowBackPixel);
                case "RoundedButter": return Draw(name, SliceSize, SliceSize, readable, RoundedButterPixel);
                case "ShineMarks": return Draw(name, 128, 80, readable, ShineMarksPixel);
                case "StopwatchNavy": return Draw(name, 160, 160, readable, StopwatchNavyPixel);
                case "RecordStrokes": return Draw(name, 96, 96, readable, RecordStrokesPixel);
                case "ShineBand": return Draw(name, 128, 16, readable, ShineBandPixel);
                case "Medal1": return Draw(name, 160, 208, readable, p => MedalPixel(p, 1));
                case "Medal2": return Draw(name, 160, 208, readable, p => MedalPixel(p, 2));
                case "Medal3": return Draw(name, 160, 208, readable, p => MedalPixel(p, 3));
                case "Medal4": return Draw(name, 160, 208, readable, p => MedalPixel(p, 4));
                case "RoundedShadow": return Draw(name, ShadowSize, ShadowSize, readable, RoundedShadowPixel);
                default:
                    if (name.StartsWith("RoundedRing") && float.TryParse(name.Substring("RoundedRing".Length),
                            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float stroke))
                        return Draw(name, SliceSize, SliceSize, readable, p => RoundedRingPixel(p, stroke));
                    throw new ArgumentException("Unknown end-game sprite: " + name, nameof(name));
            }
        }

        // =============================================================================================================
        // Palette
        // =============================================================================================================

        private static readonly Color GoldLight = new Color32(255, 230, 120, 255);
        private static readonly Color Gold = new Color32(252, 196, 46, 255);
        private static readonly Color GoldDeep = new Color32(222, 146, 18, 255);
        private static readonly Color GoldLine = new Color32(160, 96, 8, 255);

        // =============================================================================================================
        // Shapes
        // =============================================================================================================

        private static float RoundedAlpha(Vector2 p) => Mathf.Clamp01(.5f - RoundedDistance(p, 0f));

        private static Color RoundedPixel(Vector2 p) => White(RoundedAlpha(p));

        private static Color RoundedGradientPixel(Vector2 p)
        {
            float shade = Mathf.Lerp(.8f, 1f, Mathf.SmoothStep(0f, 1f, p.y / SliceSize));
            return new Color(shade, shade, shade, RoundedAlpha(p));
        }

        private static Color RoundedGlossPixel(Vector2 p)
        {
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(56f, 116f, p.y));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - RoundedDistance(p, 6f)) * fade * .55f);
        }

        /// <summary>
        /// Blurred rounded rectangle: fully opaque only in the middle (hidden under its owner), then a smooth fall to
        /// fully transparent at the texture edge, so nothing but a soft glow shows around the owner, never a band.
        /// (Mathf.SmoothStep is a lerp between its first two arguments, not GLSL's smoothstep: use <see cref="Ramp"/>.)
        /// </summary>
        private static Color SoftShadowPixel(Vector2 p)
        {
            Vector2 inner = new Vector2(Mathf.Clamp(p.x, 56f, 72f), Mathf.Clamp(p.y, 56f, 72f));
            float a = 1f - Ramp(8f, 56f, Vector2.Distance(p, inner));
            return new Color(1f, 1f, 1f, a * a);
        }

        /// <summary>
        /// Uniform stroke between the 48 px rounded square and the same square shrunk by <paramref name="stroke"/>
        /// (concentric corners), each edge anti-aliased over one pixel; fully transparent inside and outside.
        /// </summary>
        private static Color RoundedRingPixel(Vector2 p, float stroke)
        {
            float d = RoundedDistance(p, 0f);
            return White(Mathf.Min(Mathf.Clamp01(.5f - d), Mathf.Clamp01(.5f + d + stroke)));
        }

        /// <summary>
        /// The 48 px rounded square (same shape as Rounded) centred in a larger texture, opaque inside and falling
        /// smoothly to zero over <see cref="ShadowBlurPixels"/> outside its edge: a soft shadow with round corners.
        /// </summary>
        private static Color RoundedShadowPixel(Vector2 p)
        {
            float half = ShadowSize * .5f - ShadowBlurPixels;
            float d = Box(p - new Vector2(ShadowSize * .5f, ShadowSize * .5f), new Vector2(half, half), CornerPixels);
            float a = 1f - Ramp(-10f, ShadowBlurPixels, d);
            return White(a * a);
        }

        /// <summary>GLSL-style smoothstep: 0 at <paramref name="edge0"/>, 1 at <paramref name="edge1"/>, smooth between.</summary>
        private static float Ramp(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Distance to the 128 px rounded square (corner radius 48), shrunk by <paramref name="inset"/>.</summary>
        private static float RoundedDistance(Vector2 p, float inset)
            => Box(p - new Vector2(SliceSize * .5f, SliceSize * .5f), new Vector2(SliceSize * .5f - inset, SliceSize * .5f - inset), CornerPixels - inset);

        private static Color TrophyPixel(Vector2 p)
        {
            // Bowl: a deep round cup with a flat rim; handles; knot, stem and a two-step base.
            float bowl = Mathf.Max(Vector2.Distance(p, new Vector2(128f, 178f)) - 64f, p.y - 226f);
            bowl = Mathf.Min(bowl, Box(p - new Vector2(128f, 226f), new Vector2(70f, 11f), 9f));
            float handles = float.MaxValue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 c = new Vector2(128f + side * 70f, 190f);
                float ring = Mathf.Abs(Vector2.Distance(p, c) - 24f) - 8f;
                handles = Mathf.Min(handles, Mathf.Max(ring, side * (128f + side * 62f - p.x)));
            }
            float knot = Box(p - new Vector2(128f, 120f), new Vector2(24f, 9f), 8f);
            float stem = Box(p - new Vector2(128f, 100f), new Vector2(13f, 20f), 5f);
            float plate = Box(p - new Vector2(128f, 74f), new Vector2(46f, 12f), 8f);
            float plinth = Box(p - new Vector2(128f, 46f), new Vector2(60f, 17f), 9f);
            float cup = Mathf.Min(Mathf.Min(bowl, handles), Mathf.Min(Mathf.Min(knot, stem), plate));
            float shape = Mathf.Min(cup, plinth);
            if (shape > 2f) return Color.clear;

            float t = Mathf.InverseLerp(40f, 236f, p.y);
            Color body = Color.Lerp(GoldDeep, GoldLight, Mathf.SmoothStep(0f, 1f, t));
            // Plinth in a warmer, deeper gold so the cup stands out.
            if (plinth < cup) body = Color.Lerp(new Color32(200, 120, 20, 255), new Color32(236, 170, 40, 255), Mathf.InverseLerp(30f, 62f, p.y));
            // Soft highlight down the left of the bowl and the rim's top edge.
            float highlight = Mathf.Clamp01(1f - Mathf.Abs(p.x - 100f) / 12f) * Mathf.Clamp01(Mathf.InverseLerp(140f, 210f, p.y)) * (bowl < 0f ? 1f : 0f);
            body = Color.Lerp(body, Color.white, highlight * .55f);
            // Star on the bowl.
            float star = Star5(p - new Vector2(128f, 182f), 30f, .48f);
            if (star < 1f && bowl < 0f)
            {
                Color starColor = Color.Lerp(new Color32(255, 250, 225, 255), new Color32(255, 222, 110, 255), Mathf.InverseLerp(210f, 160f, p.y));
                Color starEdge = Color.Lerp(starColor, GoldLine, Mathf.Clamp01(.5f + star + 2.5f));
                body = Color.Lerp(body, starEdge, Mathf.Clamp01(.5f - star));
            }
            return Outlined(shape, 4f, body, GoldLine);
        }

        private static Color LaurelPixel(Vector2 p)
        {
            // A stem curving up and to the right, with leaves alternating on both sides.
            Vector2 center = new Vector2(-12f, 96f);
            const float radius = 88f;
            float stemDistance = float.MaxValue, leaves = float.MaxValue;
            float stem = Mathf.Abs(Vector2.Distance(p, center) - radius) - 3.5f;
            float angle = Mathf.Atan2(p.y - center.y, p.x - center.x) * Mathf.Rad2Deg;
            if (angle > -58f && angle < 56f) stemDistance = stem;
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Lerp(-48f, 46f, i / 5f) * Mathf.Deg2Rad;
                Vector2 radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 tangent = new Vector2(-radial.y, radial.x);
                Vector2 basePoint = center + radial * radius;
                float size = Mathf.Lerp(1f, .8f, i / 5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 direction = (tangent * 1.1f + radial * side * .9f).normalized;
                    Vector2 leafCenter = basePoint + direction * 15f * size;
                    leaves = Mathf.Min(leaves, Leaf(p - leafCenter, direction, 17f * size, 7.5f * size));
                }
            }
            float top = Leaf(p - (center + new Vector2(Mathf.Cos(56f * Mathf.Deg2Rad), Mathf.Sin(56f * Mathf.Deg2Rad)) * radius + new Vector2(-6f, 12f)),
                new Vector2(-.45f, 1f).normalized, 14f, 6.5f);
            float shape = Mathf.Min(Mathf.Min(stemDistance, leaves), top);
            if (shape > 2f) return Color.clear;
            Color body = Color.Lerp(GoldDeep, GoldLight, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 180f, p.y) * .6f + Mathf.InverseLerp(0f, 90f, p.x) * .4f));
            return Outlined(shape, 3f, body, GoldLine);
        }

        private static Color SparklePixel(Vector2 p)
        {
            Vector2 q = p - new Vector2(64f, 64f);
            float star = Mathf.Min(Rhombus(q, new Vector2(56f, 15f)), Rhombus(q, new Vector2(15f, 56f))) - 2f;
            star = Mathf.Min(star, q.magnitude - 13f);
            if (star > 2f) return Color.clear;
            float core = Mathf.Clamp01(1f - q.magnitude / 30f);
            Color body = Color.Lerp(new Color32(255, 206, 46, 255), new Color32(255, 252, 220, 255), core);
            return Outlined(star, 3f, body, new Color32(214, 140, 10, 255));
        }

        private static Color BurstPixel(Vector2 p)
        {
            float a = SegmentDistance(p, new Vector2(70f, 48f), new Vector2(26f, 48f)) - 6f;
            float b = SegmentDistance(p, new Vector2(72f, 64f), new Vector2(38f, 86f)) - 5.5f;
            float c = SegmentDistance(p, new Vector2(72f, 32f), new Vector2(38f, 10f)) - 5.5f;
            float d = Mathf.Min(a, Mathf.Min(b, c));
            return new Color(1f, .78f, .15f, Mathf.Clamp01(.5f - d));
        }

        private static Color MedalPixel(Vector2 p, int placement)
        {
            Color disc, discLight, rim, ribbon, ribbonDeep;
            switch (placement)
            {
                case 1: discLight = GoldLight; disc = Gold; rim = GoldLine; ribbon = new Color32(232, 64, 64, 255); ribbonDeep = new Color32(160, 32, 40, 255); break;
                case 2: discLight = new Color32(244, 248, 252, 255); disc = new Color32(184, 196, 212, 255); rim = new Color32(102, 116, 138, 255); ribbon = new Color32(64, 132, 232, 255); ribbonDeep = new Color32(30, 78, 160, 255); break;
                case 3: discLight = new Color32(250, 196, 150, 255); disc = new Color32(214, 132, 72, 255); rim = new Color32(132, 70, 30, 255); ribbon = new Color32(52, 176, 92, 255); ribbonDeep = new Color32(24, 110, 52, 255); break;
                default: discLight = new Color32(206, 226, 255, 255); disc = new Color32(104, 156, 236, 255); rim = new Color32(36, 82, 168, 255); ribbon = new Color32(150, 170, 200, 255); ribbonDeep = new Color32(92, 110, 140, 255); break;
            }
            // Two ribbon tails with a V notch, behind the disc.
            float ribbons = float.MaxValue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 top = new Vector2(80f + side * 14f, 96f), bottom = new Vector2(80f + side * 40f, 14f);
                Vector2 axis = (bottom - top).normalized;
                Vector2 local = new Vector2(Vector2.Dot(p - top, new Vector2(axis.y, -axis.x)), Vector2.Dot(p - top, axis));
                float tail = Box(local - new Vector2(0f, 44f), new Vector2(17f, 46f), 3f);
                float notch = TriangleDistance(local, new[] { new Vector2(-18f, 92f), new Vector2(18f, 92f), new Vector2(0f, 76f) });
                ribbons = Mathf.Min(ribbons, Mathf.Max(tail, -notch));
            }
            float discDistance = Vector2.Distance(p, new Vector2(80f, 128f)) - 66f;
            if (discDistance <= 2f)
            {
                float t = Mathf.InverseLerp(70f, 190f, p.y + (p.x - 80f) * .25f);
                Color body = Color.Lerp(disc, discLight, Mathf.SmoothStep(0f, 1f, t));
                // Inner engraved ring.
                float ring = Mathf.Abs(Vector2.Distance(p, new Vector2(80f, 128f)) - 52f) - 2f;
                body = Color.Lerp(body, Color.Lerp(disc, rim, .45f), Mathf.Clamp01(.5f - ring) * .8f);
                Color result = Outlined(discDistance, 5f, body, rim);
                if (result.a >= 1f || ribbons > 2f) return result;
                Color under = Outlined(ribbons, 3f, ribbon, ribbonDeep);
                return Over(result, under);
            }
            if (ribbons > 2f) return Color.clear;
            Color fold = Color.Lerp(ribbon, ribbonDeep, Mathf.Clamp01(Mathf.InverseLerp(96f, 40f, p.y) * .35f));
            return Outlined(ribbons, 3f, fold, ribbonDeep);
        }

        private static Color WithdrawnPixel(Vector2 p)
        {
            float disc = Vector2.Distance(p, new Vector2(64f, 64f)) - 58f;
            if (disc > 2f) return Color.clear;
            Color body = Color.Lerp(new Color32(150, 162, 180, 255), new Color32(196, 206, 220, 255), Mathf.InverseLerp(10f, 118f, p.y));
            Color result = Outlined(disc, 4f, body, new Color32(108, 120, 140, 255));
            float minus = Box(p - new Vector2(64f, 64f), new Vector2(24f, 6.5f), 6f);
            return Over(new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - minus) * result.a), result);
        }

        private static Color SunburstPixel(Vector2 p)
        {
            Vector2 q = p - new Vector2(128f, 128f);
            float disc = q.magnitude - 124f;
            if (disc > 1f) return Color.clear;
            float angle = Mathf.Atan2(q.y, q.x);
            float wedge = Mathf.SmoothStep(0f, 1f, .5f + .5f * Mathf.Sin(angle * 12f) * 3f);
            float radial = Mathf.Clamp01(q.magnitude / 124f);
            Color warm = Color.Lerp(new Color32(255, 250, 226, 255), new Color32(255, 214, 120, 255), radial);
            Color stripe = Color.Lerp(warm, Color.white, .45f * (1f - radial));
            Color body = Color.Lerp(warm, stripe, wedge);
            body.a = Mathf.Clamp01(.5f - disc);
            return body;
        }

        private static Color RaysPixel(Vector2 p)
        {
            Vector2 q = p - new Vector2(128f, 128f);
            float angle = Mathf.Atan2(q.y, q.x);
            float beam = Mathf.Clamp01(Mathf.Sin(angle * 9f) * 2.2f - .4f);
            float fade = Mathf.Clamp01(1f - q.magnitude / 126f);
            return new Color(1f, .97f, .82f, beam * fade * fade * .9f);
        }

        private static Color HousePixel(Vector2 p)
        {
            float roof = TriangleDistance(p, new[] { new Vector2(64f, 112f), new Vector2(118f, 62f), new Vector2(10f, 62f) }) - 4f;
            float body = Box(p - new Vector2(64f, 44f), new Vector2(38f, 30f), 6f);
            float door = Box(p - new Vector2(64f, 30f), new Vector2(11f, 17f), 5f);
            float chimney = Box(p - new Vector2(94f, 98f), new Vector2(7f, 13f), 2f);
            float house = Mathf.Max(Mathf.Min(Mathf.Min(roof, body), chimney), -door);
            return White(Mathf.Clamp01(.5f - house));
        }

        private static Color PlayPixel(Vector2 p)
        {
            float triangle = TriangleDistance(p, new[] { new Vector2(36f, 108f), new Vector2(104f, 64f), new Vector2(36f, 20f) }) - 7f;
            return White(Mathf.Clamp01(.5f - triangle));
        }

        private static Color SavePixel(Vector2 p)
        {
            // Rounded square with the top-right corner cut, a shutter slot at the top and a label window below.
            float body = Box(p - new Vector2(64f, 64f), new Vector2(52f, 52f), 12f);
            float corner = Vector2.Dot(p - new Vector2(116f, 92f), new Vector2(.7071f, .7071f));
            body = Mathf.Max(body, corner);
            float shutter = Box(p - new Vector2(60f, 96f), new Vector2(24f, 15f), 3f);
            float tab = Box(p - new Vector2(72f, 96f), new Vector2(6f, 10f), 2f);
            float label = Box(p - new Vector2(64f, 38f), new Vector2(34f, 22f), 5f);
            float shape = Mathf.Max(body, -Mathf.Max(shutter, -tab));
            shape = Mathf.Max(shape, -label);
            return White(Mathf.Clamp01(.5f - shape));
        }

        /// <summary>A short shaft and an open arrow head pointing left, round caps, white.</summary>
        private static Color ArrowBackPixel(Vector2 p)
        {
            Vector2 tip = new Vector2(30f, 64f);
            float shaft = SegmentDistance(p, tip, new Vector2(102f, 64f));
            float upper = SegmentDistance(p, tip, new Vector2(64f, 98f));
            float lower = SegmentDistance(p, tip, new Vector2(64f, 30f));
            float arrow = Mathf.Min(shaft, Mathf.Min(upper, lower)) - 10f;
            return White(Mathf.Clamp01(.5f - arrow));
        }

        private static Color ClosePixel(Vector2 p)
        {
            float cross = Mathf.Min(SegmentDistance(p, new Vector2(30f, 30f), new Vector2(98f, 98f)),
                SegmentDistance(p, new Vector2(30f, 98f), new Vector2(98f, 30f))) - 11f;
            return White(Mathf.Clamp01(.5f - cross));
        }

        private static Color FlagPixel(Vector2 p)
        {
            float pole = Box(p - new Vector2(28f, 62f), new Vector2(6f, 54f), 4f);
            float knob = Vector2.Distance(p, new Vector2(28f, 118f)) - 8f;
            // A gently waving cloth: top and bottom edges follow the same wave.
            float u = Mathf.Clamp01((p.x - 34f) / 78f);
            float wave = Mathf.Sin(u * Mathf.PI * 2f) * 6f;
            float top = 110f - u * 8f + wave, bottom = top - 50f;
            float cloth = Mathf.Max(Mathf.Max(34f - p.x, p.x - 112f), Mathf.Max(p.y - top, bottom - p.y));
            float shape = Mathf.Min(Mathf.Min(pole, knob), cloth);
            return White(Mathf.Clamp01(.5f - shape));
        }

        /// <summary>
        /// Stopwatch outline in white: a round case (ring), the crown and its stem on top, a small side button, the
        /// hand pointing up-right and the centre pin. Everything else is transparent.
        /// </summary>
        private static Color StopwatchPixel(Vector2 p)
        {
            Vector2 c = new Vector2(64f, 56f);
            float ring = Mathf.Abs(Vector2.Distance(p, c) - 41f) - 7f;
            float crown = Box(p - new Vector2(64f, 117f), new Vector2(15f, 6f), 4f);
            float stem = Box(p - new Vector2(64f, 104f), new Vector2(6f, 9f), 2f);
            Vector2 side = Rotate(p - new Vector2(99f, 92f), -45f);
            float button = Box(side, new Vector2(9f, 5f), 3f);
            float hand = SegmentDistance(p, c, c + new Vector2(17f, 20f)) - 5f;
            float tick = SegmentDistance(p, c + new Vector2(0f, 24f), c + new Vector2(0f, 29f)) - 3.5f;
            float pin = Vector2.Distance(p, c) - 8f;
            float shape = Mathf.Min(Mathf.Min(Mathf.Min(ring, crown), Mathf.Min(stem, button)), Mathf.Min(Mathf.Min(hand, tick), pin));
            return White(Mathf.Clamp01(.5f - shape));
        }

        /// <summary>Coloured stopwatch: blue case with a navy outline, cream face, gold crown and button, navy hand.</summary>
        private static Color StopwatchBadgePixel(Vector2 p)
            => CasedStopwatchPixel(p, new Color32(36, 96, 214, 255), new Color32(92, 160, 255, 255), new Color32(22, 52, 120, 255),
                GoldDeep, GoldLight, GoldLine);

        /// <summary>
        /// Butter-gold gradient in the rounded shape (the "Recordes" button body): cream #FFF6D5 at the top, light
        /// yellow #FFE68B in the middle, golden yellow #FFD43B at the bottom. Never orange or metallic.
        /// </summary>
        private static Color RoundedButterPixel(Vector2 p)
        {
            Color bottom = new Color32(255, 212, 59, 255), middle = new Color32(255, 230, 139, 255), top = new Color32(255, 246, 213, 255);
            float t = Ramp(6f, 122f, p.y);
            Color body = t < .5f ? Color.Lerp(bottom, middle, t * 2f) : Color.Lerp(middle, top, (t - .5f) * 2f);
            body.a = RoundedAlpha(p);
            return body;
        }

        /// <summary>
        /// White reflections for the top-left of a glossy capsule: a short curved stroke following the corner and a
        /// small dot below it, round ends.
        /// </summary>
        private static Color ShineMarksPixel(Vector2 p)
        {
            Vector2 c = new Vector2(90f, -24f);
            const float radius = 84f, from = 100f, to = 138f;
            float angle = Mathf.Atan2(p.y - c.y, p.x - c.x) * Mathf.Rad2Deg;
            float stroke;
            if (angle >= from && angle <= to) stroke = Mathf.Abs(Vector2.Distance(p, c) - radius);
            else
            {
                Vector2 a = c + new Vector2(Mathf.Cos(from * Mathf.Deg2Rad), Mathf.Sin(from * Mathf.Deg2Rad)) * radius;
                Vector2 b = c + new Vector2(Mathf.Cos(to * Mathf.Deg2Rad), Mathf.Sin(to * Mathf.Deg2Rad)) * radius;
                stroke = Mathf.Min(Vector2.Distance(p, a), Vector2.Distance(p, b));
            }
            stroke -= 7f;
            Vector2 dotCentre = c + new Vector2(Mathf.Cos(157f * Mathf.Deg2Rad), Mathf.Sin(157f * Mathf.Deg2Rad)) * radius;
            float dot = Vector2.Distance(p, dotCentre) - 7f;
            return White(Mathf.Clamp01(.5f - Mathf.Min(stroke, dot)));
        }

        /// <summary>
        /// The "Recordes" stopwatch: a golden-yellow case outlined in navy, a cream face with a thin darker-gold edge,
        /// four navy hour marks, a navy hand pointing up-right with its pin, and a golden crown on a short stem (navy
        /// outline). No side button.
        /// </summary>
        private static Color StopwatchNavyPixel(Vector2 p)
        {
            Vector2 c = new Vector2(80f, 70f);
            Color navy = new Color32(16, 43, 96, 255);
            float caseDistance = Vector2.Distance(p, c) - 60f;
            float crown = Mathf.Min(Box(p - new Vector2(80f, 147f), new Vector2(21f, 9f), 6f), Box(p - new Vector2(80f, 131f), new Vector2(8f, 10f), 2f));
            float shape = Mathf.Min(caseDistance, crown);
            if (shape > 2f) return Color.clear;
            Color gold = Color.Lerp(new Color32(255, 186, 18, 255), new Color32(255, 222, 80, 255), Mathf.InverseLerp(12f, 156f, p.y));
            if (crown < caseDistance) return Outlined(crown, 4.5f, gold, navy);
            Color body = Outlined(caseDistance, 5f, gold, navy);
            float face = Vector2.Distance(p, c) - 44f;
            if (face < 1f)
            {
                Color cream = Color.Lerp(new Color32(255, 241, 214, 255), new Color32(255, 250, 236, 255), Mathf.InverseLerp(30f, 110f, p.y));
                body = Color.Lerp(body, Outlined(face, 2.5f, cream, new Color32(222, 150, 0, 255)), Mathf.Clamp01(.5f - face));
                float marks = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    marks = Mathf.Min(marks, SegmentDistance(p, c + dir * 30f, c + dir * 37f) - 3.2f);
                }
                float hand = SegmentDistance(p, c, c + new Vector2(17f, 19f)) - 4.2f;
                float pin = Vector2.Distance(p, c) - 6.5f;
                body = Color.Lerp(body, navy, Mathf.Clamp01(.5f - Mathf.Min(marks, Mathf.Min(hand, pin))));
            }
            body.a = Mathf.Clamp01(.5f - caseDistance);
            return body;
        }

        /// <summary>Three short golden strokes with round ends, fanning up and to the right ("conquista").</summary>
        private static Color RecordStrokesPixel(Vector2 p)
        {
            float a = SegmentDistance(p, new Vector2(19f, 66f), new Vector2(42f, 88f));
            float b = SegmentDistance(p, new Vector2(31f, 46f), new Vector2(74f, 63f));
            float c = SegmentDistance(p, new Vector2(38f, 20f), new Vector2(81f, 9f));
            float strokes = Mathf.Min(a, Mathf.Min(b, c)) - 6.5f;
            Color yellow = new Color32(255, 198, 24, 255);
            yellow.a = Mathf.Clamp01(.5f - strokes);
            return yellow;
        }

        /// <summary>Soft white band (fades in and out across its width): a diagonal light streak, stretched and rotated.</summary>
        private static Color ShineBandPixel(Vector2 p) => White(Ramp(2f, 44f, p.x) * (1f - Ramp(84f, 126f, p.x)));

        /// <summary>
        /// Gold stopwatch: gold case with its darker gold line, cream face, navy hand and marks, a blue crown and side
        /// button. Made for the blue title band of "Melhores tempos" (it stands out from the blue, matches the medals).
        /// </summary>
        private static Color StopwatchGoldPixel(Vector2 p)
            => CasedStopwatchPixel(p, GoldDeep, GoldLight, GoldLine,
                new Color32(36, 96, 214, 255), new Color32(92, 160, 255, 255), new Color32(22, 52, 120, 255));

        /// <summary>Shared drawing of the coloured stopwatches: case colours, then crown/button colours.</summary>
        private static Color CasedStopwatchPixel(Vector2 p, Color caseBottom, Color caseTop, Color caseLine, Color crownBottom, Color crownTop, Color crownLine)
        {
            Vector2 c = new Vector2(80f, 70f);
            Color navy = new Color32(22, 52, 120, 255);
            float caseDistance = Vector2.Distance(p, c) - 60f;
            float crown = Box(p - new Vector2(80f, 148f), new Vector2(20f, 8f), 6f);
            float stem = Box(p - new Vector2(80f, 133f), new Vector2(8f, 10f), 3f);
            float button = Box(Rotate(p - new Vector2(127f, 120f), -45f), new Vector2(12f, 7f), 4f);
            float gold = Mathf.Min(crown, Mathf.Min(stem, button));
            float shape = Mathf.Min(caseDistance, gold);
            if (shape > 2f) return Color.clear;
            if (gold < caseDistance)
                return Outlined(gold, 3.5f, Color.Lerp(crownBottom, crownTop, Mathf.InverseLerp(110f, 156f, p.y)), crownLine);
            Color blue = Color.Lerp(caseBottom, caseTop, Mathf.InverseLerp(10f, 130f, p.y));
            Color body = Outlined(caseDistance, 4.5f, blue, caseLine);
            float face = Vector2.Distance(p, c) - 46f;
            if (face < 1f)
            {
                Color cream = Color.Lerp(new Color32(255, 244, 214, 255), new Color32(255, 252, 240, 255), Mathf.InverseLerp(30f, 110f, p.y));
                body = Color.Lerp(body, cream, Mathf.Clamp01(.5f - face));
                // Four hour marks, the hand (up-right) and the pin, in navy.
                float marks = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    marks = Mathf.Min(marks, SegmentDistance(p, c + dir * 34f, c + dir * 41f) - 3f);
                }
                float hand = SegmentDistance(p, c, c + new Vector2(20f, 24f)) - 4.5f;
                float pin = Vector2.Distance(p, c) - 7f;
                float ink = Mathf.Min(marks, Mathf.Min(hand, pin));
                body = Color.Lerp(body, navy, Mathf.Clamp01(.5f - ink));
                // A soft gloss on the upper left of the face.
                float gloss = Mathf.Clamp01(1f - Vector2.Distance(p, c + new Vector2(-18f, 22f)) / 26f) * .35f;
                body = Color.Lerp(body, Color.white, gloss * Mathf.Clamp01(.5f - face));
            }
            body.a = Mathf.Clamp01(.5f - caseDistance);
            return body;
        }

        // =============================================================================================================
        // Helpers
        // =============================================================================================================

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        private static Color White(float alpha) => new Color(1f, 1f, 1f, alpha);

        private static Color Outlined(float distance, float border, Color fill, Color outline)
        {
            Color color = Color.Lerp(fill, outline, Mathf.Clamp01(.5f + distance + border));
            color.a = Mathf.Clamp01(.5f - distance);
            return color;
        }

        /// <summary>"top over bottom" with straight alpha.</summary>
        private static Color Over(Color top, Color bottom)
        {
            float a = top.a + bottom.a * (1f - top.a);
            if (a <= 0f) return Color.clear;
            Color c = (top * top.a + bottom * bottom.a * (1f - top.a)) / a;
            c.a = a;
            return c;
        }

        /// <summary>Signed distance to a rounded box (half size includes the radius).</summary>
        private static float Box(Vector2 q, Vector2 half, float radius)
        {
            Vector2 d = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - half + new Vector2(radius, radius);
            Vector2 outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
        }

        /// <summary>Signed distance to a rhombus with half diagonals <paramref name="b"/>.</summary>
        private static float Rhombus(Vector2 q, Vector2 b)
        {
            q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y));
            float h = Mathf.Clamp((-2f * (q.x * b.x - q.y * b.y) + b.x * b.x - b.y * b.y) / Vector2.Dot(b, b), -1f, 1f);
            Vector2 diff = q - .5f * new Vector2(b.x * (1f - h), b.y * (1f + h));
            float d = diff.magnitude;
            return d * Mathf.Sign(q.x * b.y + q.y * b.x - b.x * b.y);
        }

        /// <summary>Leaf: an ellipse along <paramref name="direction"/> (approximate distance, fine for anti-aliasing).</summary>
        private static float Leaf(Vector2 q, Vector2 direction, float length, float width)
        {
            Vector2 local = new Vector2(Vector2.Dot(q, direction), Vector2.Dot(q, new Vector2(-direction.y, direction.x)));
            float k = new Vector2(local.x / length, local.y / width).magnitude;
            return (k - 1f) * Mathf.Min(length, width);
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

        private static Texture2D Draw(string name, int width, int height, bool readable, Func<Vector2, Color> shade)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "EndGame" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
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
