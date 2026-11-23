using System.Linq;
using Memora.Gameplay;
using Memora.Multiplayer;
using NUnit.Framework;
using UnityEngine;

namespace Memora.Tests
{
    /// <summary>Pause menu: the outer frame follows the active piece's colour (one menu, six possible frames).</summary>
    public sealed class PauseMenuTests
    {
        [Test]
        public void EveryPieceColourGivesItsOwnFrame()
        {
            Color[] frames = PlayerCharacters.Ids.Select(id => GameplayUI.PauseFrameTone(PlayerCharacters.Color(id))).ToArray();
            Assert.That(frames.Length, Is.EqualTo(6), "Blue, red, green, yellow, purple and orange.");
            Assert.That(frames.Distinct().Count(), Is.EqualTo(6), "Six different frames.");
            foreach (string id in PlayerCharacters.Ids)
            {
                Color piece = PlayerCharacters.Color(id), frame = GameplayUI.PauseFrameTone(piece);
                Color.RGBToHSV(piece, out float pieceHue, out _, out _);
                Color.RGBToHSV(frame, out float frameHue, out _, out _);
                Assert.That(frameHue, Is.EqualTo(pieceHue).Within(.01f), id + ": the piece's own hue is kept.");
                float luminance = .2126f * frame.r + .7152f * frame.g + .0722f * frame.b;
                Assert.That(luminance, Is.LessThanOrEqualTo(.68f), id + ": never too light against the cream body.");
            }
        }

        /// <summary>
        /// The new card's palette, for each of the six pieces: header, lip and tube keep the piece's own hue (one menu,
        /// six colours, no fixed colour), the header is lighter at the top than at the bottom, and the "Pausa" outline
        /// is dark enough for the white title, also on yellow and orange.
        /// </summary>
        [Test]
        public void EveryPieceGetsItsOwnReadableHeader()
        {
            foreach (string id in PlayerCharacters.Ids)
            {
                Color piece = PlayerCharacters.Color(id);
                PauseMenuShapes.Palette palette = PauseMenuShapes.PaletteFor(new PauseMenuShapes.Rgb(piece.r, piece.g, piece.b));
                Color.RGBToHSV(piece, out float hue, out _, out _);
                foreach (PauseMenuShapes.Rgb part in new[] { palette.HeaderTop, palette.HeaderBottom, palette.Lip, palette.Frame, palette.TitleOutline })
                {
                    Color.RGBToHSV(new Color(part.R, part.G, part.B), out float partHue, out _, out _);
                    float difference = Mathf.Abs(Mathf.DeltaAngle(partHue * 360f, hue * 360f));
                    Assert.That(difference, Is.LessThan(2f), id + ": every coloured part keeps the piece's hue.");
                }
                Assert.That(Luminance(palette.HeaderTop), Is.GreaterThan(Luminance(palette.HeaderBottom)), id + ": header lighter at the top.");
                Assert.That(Luminance(palette.Lip), Is.LessThan(Luminance(palette.HeaderBottom)), id + ": the lip is deeper than the band.");
                // Yellow's outline is a deep golden brown (about .31); white is 1.
                Assert.That(Luminance(palette.TitleOutline), Is.LessThan(.35f), id + ": the white title's outline stays dark.");
                Assert.That(Luminance(palette.CapsuleFill), Is.GreaterThan(.8f), id + ": the capsule stays pale behind the navy name.");
            }
        }

        private static float Luminance(PauseMenuShapes.Rgb c) => .2126f * c.R + .7152f * c.G + .0722f * c.B;
    }
}
