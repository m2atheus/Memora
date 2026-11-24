namespace Memora.Gameplay
{
    /// <summary>A connection just found in "Memória das Conexões": what the educational strip shows.</summary>
    public readonly struct ConnectionInsight
    {
        /// <summary>Pair id in the bank (e.g. "chave-fechadura").</summary>
        public string PairId { get; }
        /// <summary>Both names in the pair's own order ("Chave + Fechadura").</summary>
        public string Title { get; }
        /// <summary>Short explanation of the relation, for children aged 7 to 12.</summary>
        public string Explanation { get; }
        /// <summary>The kind of relation (e.g. "Veículo e lugar").</summary>
        public string Relation { get; }
        /// <summary>This pair completed the challenge (the panel waits for it to be read before closing).</summary>
        public bool CompletesChallenge { get; }

        /// <summary>
        /// Shorter text for the one-line strip of the tightest panels (the explanation itself when it is already short;
        /// the answer alone for a question, whose card stays revealed next to it).
        /// </summary>
        public string Compact { get; }

        public ConnectionInsight(string pairId, string title, string explanation, string relation, bool completesChallenge)
            : this(pairId, title, explanation, relation, completesChallenge, explanation) { }

        public ConnectionInsight(string pairId, string title, string explanation, string relation, bool completesChallenge, string compact)
        {
            PairId = pairId;
            Title = title;
            Explanation = explanation;
            Relation = relation;
            CompletesChallenge = completesChallenge;
            Compact = string.IsNullOrEmpty(compact) ? explanation : compact;
        }

        /// <summary>Seconds the strip stays fully visible: enough to read it calmly, never long enough to get in the way.</summary>
        public static float ReadSeconds(string text) => System.Math.Max(4f, System.Math.Min(7f, 2.4f + .05f * (text ?? string.Empty).Length));

        /// <summary>
        /// The last connection of a challenge: how long the panel stays open (every card already found, nothing to
        /// click) so the explanation is read before the piece moves. 3 to 4.5 seconds, longer for longer sentences.
        /// </summary>
        public static float FinalReadSeconds(string text) => System.Math.Max(3f, System.Math.Min(4.5f, ReadSeconds(text) - 1f));

        /// <summary>How long the strip holds this insight.</summary>
        public float HoldSeconds => CompletesChallenge ? FinalReadSeconds(Explanation) : ReadSeconds(Explanation);
    }
}
