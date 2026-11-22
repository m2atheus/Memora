using System.Linq;
using Memora.Gameplay;
using Memora.Models;
using NUnit.Framework;
using UnityEngine;

namespace Memora.Tests
{
    /// <summary>
    /// "Fim de partida!": the dynamic message follows how the match ended, and every sprite of the screen is an
    /// independent, transparent image (nothing baked from a screenshot).
    /// </summary>
    public sealed class EndGameScreenTests
    {
        private static readonly PlayerData Joao = new PlayerData("p1", "João sem dente", Color.blue, "orange");
        private static readonly PlayerData Jose = new PlayerData("p2", "jose bigode", Color.green, "green");
        private static readonly PlayerData Vine = new PlayerData("p3", "vine marombas", Color.magenta, "purple");

        [Test]
        public void TheMessageFollowsHowTheMatchEnded()
        {
            Assert.That(GameplayUI.EndMessageFor(new[] { Joao, Jose, Vine }, null, null), Is.EqualTo("Parabéns! Todos concluíram a aventura!"));
            Assert.That(GameplayUI.EndMessageFor(new[] { Joao }, new[] { Jose, Vine }, Joao),
                Is.EqualTo("<b>João sem dente</b> venceu: foi o último jogador restante na partida!"), "The reference's case.");
            Assert.That(GameplayUI.EndMessageFor(new[] { Joao }, null, null), Is.EqualTo("Parabéns, <b>João sem dente</b>! Você completou o percurso!"), "Solo.");
            Assert.That(GameplayUI.EndMessageFor(new[] { Jose, Joao }, new[] { Vine }, Joao), Does.Contain("<b>João sem dente</b> foi o último na partida e ficou em 2"));
            Assert.That(GameplayUI.EndMessageFor(new[] { Joao, Jose }, new[] { Vine }, null), Is.EqualTo("Parabéns! Quem continuou concluiu a aventura!"));
            Assert.That(GameplayUI.EndMessageFor(new PlayerData[0], new[] { Joao }, null), Is.EqualTo("Partida encerrada. Que tal tentar de novo?"), "Solo, given up.");
        }

        [Test]
        public void EverySpriteIsTransparentAroundItsShape()
        {
            foreach (string name in CelebrationSprites.Names)
            {
                Texture2D texture = CelebrationSprites.Render(name, true);
                try
                {
                    Assert.That(texture.width, Is.GreaterThanOrEqualTo(96), name + ": high enough resolution.");
                    Assert.That(texture.GetPixel(0, texture.height - 1).a, Is.LessThan(.05f), name + ": no background in the corner.");
                    Assert.That(texture.GetPixels().Any(pixel => pixel.a > .9f) || name == "Rays" || name == "RoundedGloss" || name == "SoftShadow", Is.True, name + ": has a visible shape.");
                }
                finally
                {
                    Object.DestroyImmediate(texture);
                }
            }
            Assert.That(CelebrationSprites.Rounded.border, Is.EqualTo(Vector4.one * CelebrationSprites.CornerPixels), "Panels and buttons are 9-sliced.");
            Assert.That(CelebrationSprites.CornerMultiplier(48f), Is.EqualTo(1f).Within(.0001f));
        }
    }
}
