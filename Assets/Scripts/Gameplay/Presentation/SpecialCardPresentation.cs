using Memora.Models;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Look and words of each special card (presentation only; the rules live in TurnController/SpecialCardPlan).
    /// Friendly, never punitive texts for 7-12 year olds.
    /// </summary>
    public static class SpecialCardPresentation
    {
        public const string ShuffleMessage = "Embaralhamento! As cartas mudaram de lugar!";

        public static string Title(SpecialCardType type)
        {
            switch (type)
            {
                case SpecialCardType.SkipTurn: return "Passar a vez!";
                case SpecialCardType.BackOneHouse: return "Volte uma casa!";
                case SpecialCardType.ForwardOneHouse: return "Avance uma casa!";
                case SpecialCardType.Shuffle: return "Embaralhamento!";
                default: return string.Empty;
            }
        }

        /// <summary>Strong colour: card rim, icon disc and glow.</summary>
        public static Color Accent(SpecialCardType type)
        {
            switch (type)
            {
                case SpecialCardType.SkipTurn: return new Color32(238, 92, 66, 255);
                case SpecialCardType.BackOneHouse: return new Color32(245, 146, 32, 255);
                case SpecialCardType.ForwardOneHouse: return new Color32(52, 184, 98, 255);
                case SpecialCardType.Shuffle: return new Color32(140, 92, 230, 255);
                default: return Color.white;
            }
        }

        /// <summary>Light tint: card face and the feedback pill.</summary>
        public static Color Soft(SpecialCardType type)
        {
            switch (type)
            {
                case SpecialCardType.SkipTurn: return new Color32(255, 229, 222, 255);
                case SpecialCardType.BackOneHouse: return new Color32(255, 238, 212, 255);
                case SpecialCardType.ForwardOneHouse: return new Color32(222, 247, 229, 255);
                case SpecialCardType.Shuffle: return new Color32(238, 230, 255, 255);
                default: return Color.white;
            }
        }

        public static Sprite Icon(SpecialCardType type)
        {
            switch (type)
            {
                case SpecialCardType.SkipTurn: return ProceduralSprites.PassTurnArrow;
                case SpecialCardType.Shuffle: return ProceduralSprites.ShuffleArrows;
                default: return ProceduralSprites.ForwardArrow;
            }
        }

        /// <summary>The back arrow is the forward arrow mirrored.</summary>
        public static bool IconMirrored(SpecialCardType type) => type == SpecialCardType.BackOneHouse;

        /// <summary>Message shown in the challenge when the card is revealed.</summary>
        public static string Message(SpecialCardOutcome outcome, PlayerData next, bool solo = false)
        {
            switch (outcome.Type)
            {
                case SpecialCardType.SkipTurn:
                    return next != null ? $"Ops! Sua vez passou! Agora é a vez de {next.DisplayName}!" : "Ops! Sua vez passou!";
                case SpecialCardType.BackOneHouse:
                    return solo ? "Ops! Volte uma casa. Um novo desafio vai começar lá!"
                        : next != null ? $"Ops! Volte uma casa. Depois é a vez de {next.DisplayName}!" : "Ops! Volte uma casa.";
                case SpecialCardType.ForwardOneHouse:
                    return outcome.Arrived ? "Que sorte! Esse impulso leva você até a chegada!"
                        : "Que sorte! Avance uma casa e continue o desafio!";
                case SpecialCardType.Shuffle:
                    return ShuffleMessage;
                default:
                    return string.Empty;
            }
        }

        /// <summary>Board hint while the piece moves.</summary>
        public static string MoveHint(SpecialCardOutcome outcome, PlayerData mover, bool solo)
        {
            string who = solo ? "Sua peça" : $"A peça de {mover.DisplayName}";
            return outcome.Type == SpecialCardType.BackOneHouse
                ? $"{who} volta para a casa {outcome.ToHouse}."
                : $"{who} avança para a casa {outcome.ToHouse}!";
        }
    }
}
