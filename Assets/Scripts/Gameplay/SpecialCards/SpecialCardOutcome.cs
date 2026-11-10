namespace Memora.Gameplay
{
    /// <summary>Result of an applied special card, already committed to the journey and the turn order.</summary>
    public readonly struct SpecialCardOutcome
    {
        public SpecialCardType Type { get; }
        /// <summary>Roster index of the player who revealed the card (the only piece an effect may move).</summary>
        public int PlayerIndex { get; }
        public int FromHouse { get; }
        public int ToHouse { get; }
        /// <summary>The challenge is over: "Passar a vez", "Volte uma casa" or an arrival caused by "Avance uma casa".</summary>
        public bool EndsChallenge { get; }
        /// <summary>The player reached house 15 through the card.</summary>
        public bool Arrived { get; }
        /// <summary>Roster index of whoever holds the turn after the effect.</summary>
        public int NextPlayerIndex { get; }
        public bool MovesPiece => ToHouse != FromHouse;

        public SpecialCardOutcome(SpecialCardType type, int playerIndex, int fromHouse, int toHouse, bool endsChallenge, bool arrived, int nextPlayerIndex)
        {
            Type = type;
            PlayerIndex = playerIndex;
            FromHouse = fromHouse;
            ToHouse = toHouse;
            EndsChallenge = endsChallenge;
            Arrived = arrived;
            NextPlayerIndex = nextPlayerIndex;
        }
    }
}
