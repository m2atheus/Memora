namespace Memora.Gameplay
{
    /// <summary>How the cards of a challenge are matched. The board phase of the challenge's house decides it.</summary>
    public enum ChallengeMechanic
    {
        /// <summary>A challenge opened without a house (tests, tools): the configured cards, no phase rule.</summary>
        Unspecified = -1,
        /// <summary>Houses 1-5, "Associação simples": two copies of the same educational picture.</summary>
        SimpleAssociation = 0,
        /// <summary>Houses 6-10, "Memória das Conexões": two different cards with a logical relation.</summary>
        Connections = 1,
        /// <summary>Houses 11-15, "Perguntas e Respostas": a question card and the card with its answer.</summary>
        ThirdPhase = 2
    }

    /// <summary>
    /// The mechanic of each board phase. The phase boundaries come from <see cref="ChallengePhases"/>; they are the
    /// same in every difficulty, so the mechanic never depends on the difficulty (only the card counts do).
    /// Pure logic, no Unity dependency.
    /// </summary>
    public static class ChallengeMechanics
    {
        /// <summary>Index of the "Memória das Conexões" phase in <see cref="ChallengePhases"/> (houses 6-10).</summary>
        public const int ConnectionsPhaseIndex = 1;
        public const string ConnectionsTitle = "Memória das Conexões";
        /// <summary>Short, non-blocking introduction shown when a connections challenge is dealt.</summary>
        public const string ConnectionsIntro = "Memória das Conexões! Descubra quais cartas combinam entre si.";

        public static ChallengeMechanic For(int house)
        {
            switch (ChallengePhases.IndexOf(house))
            {
                case 0: return ChallengeMechanic.SimpleAssociation;
                case ConnectionsPhaseIndex: return ChallengeMechanic.Connections;
                case 2: return ChallengeMechanic.ThirdPhase;
                default: return ChallengeMechanic.Unspecified;
            }
        }

        public static bool IsConnections(int house) => For(house) == ChallengeMechanic.Connections;

        public const string QuizTitle = "Perguntas e Respostas";
        /// <summary>Short, non-blocking introduction shown when a questions challenge is dealt.</summary>
        public const string QuizIntro = "Perguntas e Respostas! Encontre a carta com a resposta de cada pergunta.";
        /// <summary>Title of the strip shown when a question meets its answer.</summary>
        public const string QuizFoundTitle = "Resposta correta!";

        /// <summary>Houses 11-15 ("Perguntas e Respostas").</summary>
        public static bool IsQuiz(int house) => For(house) == ChallengeMechanic.ThirdPhase;

        /// <summary>First house of the connections phase (6).</summary>
        public static int ConnectionsFirstHouse => ChallengePhases.All[ConnectionsPhaseIndex].firstHouse;
        /// <summary>Last house of the connections phase (10).</summary>
        public static int ConnectionsLastHouse => ChallengePhases.All[ConnectionsPhaseIndex].lastHouse;
    }
}
