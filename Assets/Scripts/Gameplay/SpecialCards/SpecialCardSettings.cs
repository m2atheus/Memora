using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Central, Inspector-editable configuration of the special-card draw (lives on the GameManager of the
    /// MenuSession prefab). Every player gets their own draw with these rules. Weights are relative:
    /// 25/25/25/25 means 25% each, and 0 means never.
    /// </summary>
    [Serializable]
    public sealed class SpecialCardSettings
    {
        [Tooltip("Primeira casa que pode receber uma carta especial (a casa 1 é a partida e fica protegida).")]
        [Range(1, BoardJourney.HouseCount - 1)] public int firstEligibleHouse = 2;
        [Tooltip("Última casa que pode receber uma carta especial (a casa 15 é a chegada e fica protegida).")]
        [Range(1, BoardJourney.HouseCount - 1)] public int lastEligibleHouse = BoardJourney.HouseCount - 1;
        [Tooltip("Casas especiais de cada jogador em cada fase (1-5, 6-10, 11-15). Uma casa elegível de cada fase sempre fica sem carta.")]
        [Min(0)] public int housesPerPhase = 3;
        [Tooltip("Quantas vezes o mesmo tipo de carta pode aparecer na mesma fase de um jogador (relaxado se faltarem tipos).")]
        [Min(1)] public int maxSameType = 2;

        // Every effect is drawn with the same chance by default. A weight of zero removes an effect from the draw
        // (its rules, look and saves stay supported).
        [Header("Pesos em partidas com 2 ou mais jogadores")]
        [Min(0f)] public float skipTurnWeight = 25f;
        [Min(0f)] public float backWeight = 25f;
        [Min(0f)] public float forwardWeight = 25f;
        [Min(0f)] public float shuffleWeight = 25f;

        [Header("Pesos em partidas solo (\"Passar a vez\" nunca aparece)")]
        [Min(0f)] public float soloBackWeight = 34f;
        [Min(0f)] public float soloForwardWeight = 33f;
        [Min(0f)] public float soloShuffleWeight = 33f;

        /// <summary>Every effect this version knows, in a stable order (used by the weighted draw and save validation).</summary>
        public static readonly SpecialCardType[] AllTypes =
            { SpecialCardType.SkipTurn, SpecialCardType.BackOneHouse, SpecialCardType.ForwardOneHouse, SpecialCardType.Shuffle };

        /// <summary>Relative weight of an effect in the given mode. Zero means "never drawn".</summary>
        public float WeightOf(SpecialCardType type, bool solo)
        {
            switch (type)
            {
                case SpecialCardType.SkipTurn: return solo ? 0f : Sanitize(skipTurnWeight);
                case SpecialCardType.BackOneHouse: return Sanitize(solo ? soloBackWeight : backWeight);
                case SpecialCardType.ForwardOneHouse: return Sanitize(solo ? soloForwardWeight : forwardWeight);
                case SpecialCardType.Shuffle: return Sanitize(solo ? soloShuffleWeight : shuffleWeight);
                default: return 0f;
            }
        }

        /// <summary>
        /// One weighted draw with a single random number over the cumulative weights, so each type keeps exactly
        /// its configured probability. Types in <paramref name="excluded"/> are left out (their weight is
        /// redistributed proportionally). Returns None when nothing can be drawn.
        /// </summary>
        public SpecialCardType PickType(System.Random random, bool solo, ICollection<SpecialCardType> excluded = null)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            float total = 0f;
            foreach (SpecialCardType type in AllTypes)
                if (excluded == null || !excluded.Contains(type)) total += WeightOf(type, solo);
            if (total <= 0f) return SpecialCardType.None;
            double roll = random.NextDouble() * total;
            SpecialCardType last = SpecialCardType.None;
            foreach (SpecialCardType type in AllTypes)
            {
                if (excluded != null && excluded.Contains(type)) continue;
                float weight = WeightOf(type, solo);
                if (weight <= 0f) continue;
                last = type;
                if (roll < weight) return type;
                roll -= weight;
            }
            return last; // Floating-point rounding at the very end of the range.
        }

        private static float Sanitize(float weight) => float.IsNaN(weight) || float.IsInfinity(weight) || weight < 0f ? 0f : weight;
    }
}
