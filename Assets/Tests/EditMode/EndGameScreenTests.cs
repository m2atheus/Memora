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

        /// <summary>
        /// Every way a match can end gets its own message and winner caption (one decision: GameplayUI.DescribeEnd),
        /// and a winner is never described with "último".
        /// </summary>
        [Test]
        public void TheMessageFollowsHowTheMatchEnded()
        {
            string first = "<b>" + GameplayUI.PlacementText(1) + "</b> • ";

            // A: two players, one withdraws; and 3+ players withdrawing one after the other: the one left wins.
            Expect(new[] { Jose }, new[] { Joao }, Jose, GameplayUI.EndKind.WonByWithdrawal,
                "Parabéns, <b>jose bigode</b>! Você venceu a partida!", first + "Vitória por desistência");
            Expect(new[] { Joao }, new[] { Jose, Vine }, Joao, GameplayUI.EndKind.WonByWithdrawal,
                "Parabéns, <b>João sem dente</b>! Você venceu a partida!", first + "Vitória por desistência");

            // B: everyone arrived.
            Expect(new[] { Joao, Jose, Vine }, null, null, GameplayUI.EndKind.AllArrived,
                "Parabéns! Todos concluíram a aventura!", first + "Primeiro a chegar!");

            // C: solo, completed (no rival to beat) and solo given up.
            Expect(new[] { Joao }, null, null, GameplayUI.EndKind.Solo, "Parabéns, <b>João sem dente</b>! Você completou o percurso!", "Desafio concluído!");
            Expect(new PlayerData[0], new[] { Joao }, null, GameplayUI.EndKind.GivenUp, "Partida encerrada. Que tal tentar de novo?", "Desistiu da partida");

            // D: arrivals and withdrawals keep the real result: the first to arrive is the winner; the player left in
            // the race after the others withdrew keeps the placement the rules gave them (2nd here), not a "victory".
            Expect(new[] { Jose, Joao }, new[] { Vine }, Joao, GameplayUI.EndKind.FirstArrivedOthersWithdrew,
                "Parabéns, <b>jose bigode</b>! Você chegou em primeiro lugar!", first + "Primeiro a chegar!");
            Expect(new[] { Joao, Jose }, new[] { Vine }, null, GameplayUI.EndKind.ArrivedWithWithdrawals,
                "Parabéns! Quem continuou concluiu a aventura!", first + "Primeiro a chegar!");
        }

        private static void Expect(PlayerData[] ranking, PlayerData[] withdrawn, PlayerData lastStanding, GameplayUI.EndKind kind, string message, string caption)
        {
            GameplayUI.EndOutcome outcome = GameplayUI.DescribeEnd(ranking, withdrawn, lastStanding);
            Assert.That(outcome.Kind, Is.EqualTo(kind));
            Assert.That(outcome.Message, Is.EqualTo(message), kind + ": message.");
            Assert.That(outcome.WinnerCaption, Is.EqualTo(caption), kind + ": winner caption.");
            Assert.That(GameplayUI.EndMessageFor(ranking, withdrawn, lastStanding), Is.EqualTo(message));
            Assert.That(GameplayUI.EndCaptionFor(ranking, withdrawn, lastStanding), Is.EqualTo(caption));
            Assert.That((outcome.Message + " " + outcome.WinnerCaption).ToLowerInvariant(), Does.Not.Contain("último"), kind + ": never \"último\".");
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
