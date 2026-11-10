namespace Memora.Gameplay
{
    /// <summary>
    /// Effect of a special card hidden among the memory cards. Special cards never form pairs and never count
    /// towards a challenge's completion. New effects are added here, in <see cref="SpecialCardSettings"/> (weights),
    /// in <see cref="TurnController.TryApplySpecialCard"/> (rule) and in SpecialCardPresentation (look and text).
    /// </summary>
    public enum SpecialCardType
    {
        None = 0,
        /// <summary>"Passar a vez!": ends the active challenge without an advance. Never used with a single player left.</summary>
        SkipTurn = 1,
        /// <summary>"Volte uma casa!": the active piece goes back one house (never below house 1) and the challenge continues.</summary>
        BackOneHouse = 2,
        /// <summary>"Avance uma casa!": the active piece goes forward one house (never past 15) and the challenge continues.</summary>
        ForwardOneHouse = 3
    }
}
