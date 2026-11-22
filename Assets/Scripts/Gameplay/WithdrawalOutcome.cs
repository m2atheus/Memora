namespace Memora.Gameplay
{
    /// <summary>What a withdrawal ("Desistir") changed. Pure data, produced by <see cref="TurnController.TryWithdraw"/>.</summary>
    public readonly struct WithdrawalOutcome
    {
        /// <summary>Roster index of the player who withdrew.</summary>
        public int PlayerIndex { get; }
        /// <summary>Roster index of the player who plays next, -1 when the match is over.</summary>
        public int NextPlayerIndex { get; }
        /// <summary>Player classified because everyone else in the race withdrew, -1 when nobody was.</summary>
        public int LastStandingIndex { get; }
        /// <summary>Nobody is left in the race: the match is over.</summary>
        public bool EndsMatch { get; }

        public WithdrawalOutcome(int playerIndex, int nextPlayerIndex, int lastStandingIndex, bool endsMatch)
        {
            PlayerIndex = playerIndex;
            NextPlayerIndex = nextPlayerIndex;
            LastStandingIndex = lastStandingIndex;
            EndsMatch = endsMatch;
        }
    }
}
