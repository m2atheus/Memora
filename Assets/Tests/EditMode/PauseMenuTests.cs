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
    }
}
