using System;
using System.Collections.Generic;
using Memora.Levels.Memory;
using Memora.Models;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Cards of "Memória das Conexões" (second phase, houses 6-10): pairs of two different cards linked by a logical
    /// relation ("Chave" + "Fechadura"). Every pair is explicit and configurable: its own id, the id, name and picture
    /// of each card, the relation, a short educational explanation shown when the pair is found, and the pairs it
    /// must never share a challenge with (plausible alternative partners). Matching never looks at sprite names.
    ///
    /// Runtime ids: a card is "conexao:&lt;card id&gt;" and both cards of a pair share the association
    /// "conexao:&lt;pair id&gt;", so the rest of the game (saves, completion, turns) handles them like any other pair.
    /// </summary>
    [CreateAssetMenu(fileName = "ConnectionCardBank", menuName = "Memora/Connection Card Bank")]
    public sealed class ConnectionCardBank : ScriptableObject
    {
        /// <summary>Prefix of runtime card and association ids (never used by the other phases).</summary>
        public const string Prefix = "conexao:";

        [Serializable]
        public sealed class Card
        {
            [Tooltip("Identificador único da carta, sem acentos (também é o nome do arquivo).")]
            public string id;
            [Tooltip("Nome da carta (o mesmo escrito na arte).")]
            public string displayName;
            [Tooltip("Arte completa da carta: moldura, ilustração e nome.")]
            public Sprite image;

            public Card() { }
            public Card(string id, string displayName, Sprite image) { this.id = id; this.displayName = displayName; this.image = image; }
        }

        [Serializable]
        public sealed class Pair
        {
            [Tooltip("Identificador único do par (ex.: chave-fechadura).")]
            public string id;
            [Tooltip("Grupo temático da folha (cotidiano, transportes, animais, conhecimento, profissoes).")]
            public string group;
            [Tooltip("Relação lógica entre as duas cartas (ex.: Veículo e lugar).")]
            public string relation;
            [Tooltip("Explicação curta mostrada quando o par é encontrado.")]
            [TextArea(2, 4)] public string explanation;
            public Card first = new Card();
            public Card second = new Card();
            [Tooltip("Pares que nunca aparecem no mesmo desafio que este (associações alternativas plausíveis).")]
            public List<string> avoidWith = new List<string>();
            [Tooltip("Fase do tabuleiro a que o par pertence (2 = Memória das Conexões).")]
            public int phase = PhaseNumber;
            [Tooltip("Desmarcado: o par fica fora dos sorteios (sem apagar o cadastro).")]
            public bool available = true;

            public Pair() { }
            public Pair(string id, string group, string relation, string explanation, Card first, Card second, params string[] avoidWith)
            {
                this.id = id; this.group = group; this.relation = relation; this.explanation = explanation;
                this.first = first; this.second = second;
                this.avoidWith = new List<string>(avoidWith ?? Array.Empty<string>());
            }

            /// <summary>"Chave + Fechadura": both names, in the pair's own order.</summary>
            public string Title => (first != null ? first.displayName : string.Empty) + " + " + (second != null ? second.displayName : string.Empty);
            public string AssociationId => Prefix + id;
        }

        /// <summary>Board phase of this bank ("Memória das Conexões", houses 6-10).</summary>
        public const int PhaseNumber = 2;

        [SerializeField] private List<Pair> pairs = new List<Pair>();
        [Tooltip("Pares proibidos: nunca sorteados nem reconstruídos, mesmo que alguém os cadastre depois.")]
        [SerializeField] private List<string> excludedPairs = new List<string>();
        [Tooltip("Cartas proibidas: nenhum par que use uma delas é sorteado.")]
        [SerializeField] private List<string> excludedCards = new List<string>();
        public IReadOnlyList<Pair> Pairs => pairs;
        public IReadOnlyList<string> ExcludedPairs => excludedPairs;
        public IReadOnlyList<string> ExcludedCards => excludedCards;

        /// <summary>Test and tooling hook: replaces the pairs (the asset is never modified at runtime).</summary>
        public void SetPairs(IEnumerable<Pair> value) => pairs = new List<Pair>(value);

        /// <summary>Test and tooling hook: replaces the excluded pair and card ids.</summary>
        public void SetExclusions(IEnumerable<string> pairIds, IEnumerable<string> cardIds)
        {
            excludedPairs = new List<string>(pairIds ?? Array.Empty<string>());
            excludedCards = new List<string>(cardIds ?? Array.Empty<string>());
        }

        /// <summary>
        /// A pair the game may deal: usable, available, of the second phase, and neither the pair nor one of its
        /// cards excluded.
        /// </summary>
        public bool IsPlayable(Pair pair)
            => IsUsable(pair) && pair.available && pair.phase == PhaseNumber
                && !excludedPairs.Contains(pair.id) && !excludedCards.Contains(pair.first.id) && !excludedCards.Contains(pair.second.id);

        /// <summary>Every pair the game may deal (see <see cref="IsPlayable"/>).</summary>
        public List<Pair> PlayablePairs => Distinct(pairs.FindAll(IsPlayable), true);
        public int PlayableCount => PlayablePairs.Count;

        /// <summary>Connections one player needs to play the whole phase once (houses 6-10) in a difficulty.</summary>
        public static int PairsNeededForPhase(GameDifficulty difficulty)
        {
            int total = 0;
            for (int house = ChallengeMechanics.ConnectionsFirstHouse; house <= ChallengeMechanics.ConnectionsLastHouse; house++)
                total += BoardJourney.PairCountFor(house, difficulty);
            return total;
        }

        /// <summary>The bank lets a player go through the five houses without ever seeing a pair twice.</summary>
        public bool CoversPhase(GameDifficulty difficulty) => PlayableCount >= PairsNeededForPhase(difficulty);

        private static bool IsUsableCard(Card card, bool requireImage)
            => card != null && !string.IsNullOrWhiteSpace(card.id) && !string.IsNullOrWhiteSpace(card.displayName) && (!requireImage || card.image != null);

        /// <summary>A pair that can be dealt: ids, two different cards with names, explanation and (in game) pictures.</summary>
        public static bool IsUsable(Pair pair, bool requireImage = true)
            => pair != null && !string.IsNullOrWhiteSpace(pair.id) && !string.IsNullOrWhiteSpace(pair.explanation)
                && IsUsableCard(pair.first, requireImage) && IsUsableCard(pair.second, requireImage)
                && !string.Equals(pair.first.id, pair.second.id, StringComparison.Ordinal);

        /// <summary>Usable pairs, each card id in a single pair (a card in two pairs would have two partners).</summary>
        private static List<Pair> Distinct(IEnumerable<Pair> source, bool requireImage)
        {
            var usable = new List<Pair>();
            var cards = new HashSet<string>(StringComparer.Ordinal);
            foreach (Pair pair in source)
            {
                if (!IsUsable(pair, requireImage) || cards.Contains(pair.first.id) || cards.Contains(pair.second.id)) continue;
                cards.Add(pair.first.id); cards.Add(pair.second.id);
                usable.Add(pair);
            }
            return usable;
        }

        /// <summary>Draws <paramref name="count"/> usable pairs (see <see cref="ConnectionPairPicker"/>). Pure logic.</summary>
        public static List<Pair> Pick(IReadOnlyList<Pair> source, int count, System.Random random, bool requireImage = true)
            => Pick(source, count, random, requireImage, null, out _);

        /// <summary>Same draw for one player, avoiding the pairs of their <paramref name="history"/> (oldest first).</summary>
        public static List<Pair> Pick(IReadOnlyList<Pair> source, int count, System.Random random, bool requireImage,
            IReadOnlyList<string> history, out int repeated)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ConnectionPairPicker.Pick(Distinct(source, requireImage), pair => pair.id, pair => pair.avoidWith, count, random, history, out repeated);
        }

        public bool CanBuild(int count) => count > 0 && PlayableCount >= count;

        public static string CardId(Card card) => Prefix + card.id;

        /// <summary>True for a card dealt from a connection bank.</summary>
        public static bool IsConnectionCard(CardData card) => card != null && card.Id != null && card.Id.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>
        /// One runtime card per side of each drawn pair (never two copies of a picture), with a unique id and the pair's
        /// shared association. The caller shuffles the deck and destroys the cards when the challenge ends.
        /// </summary>
        public List<CardData> BuildDeck(int count, System.Random random) => BuildDeck(count, random, null, out _);

        /// <summary>
        /// Deck of one player's new challenge: only playable pairs, none of their <paramref name="history"/> while the
        /// bank still has enough pairs they have not seen (see <see cref="ConnectionPairPicker"/>);
        /// <paramref name="repeated"/> counts the pairs that had to come back because the bank ran out for them.
        /// </summary>
        public List<CardData> BuildDeck(int count, System.Random random, IReadOnlyList<string> history, out int repeated)
        {
            List<Pair> picked = Pick(PlayablePairs, count, random, true, history, out repeated);
            if (picked.Count != count) throw new InvalidOperationException("O banco de conexões não tem pares suficientes para " + count + " pares.");
            var deck = new List<CardData>(count * 2);
            foreach (Pair pair in picked)
            {
                deck.Add(Create(pair, pair.first));
                deck.Add(Create(pair, pair.second));
            }
            return deck;
        }

        private static CardData Create(Pair pair, Card card)
            => CardData.CreateRuntime(CardId(card), card.displayName, card.image, pair.AssociationId, false, true);

        /// <summary>Rebuilds one runtime card from its id ("conexao:chave"), e.g. to resume a saved challenge.</summary>
        public bool TryCreateCard(string cardId, out CardData card)
        {
            card = null;
            if (!TryFindCard(cardId, out Pair pair, out Card side)) return false;
            card = Create(pair, side);
            return true;
        }

        /// <summary>The usable pair holding a runtime card id, and which side of it the card is.</summary>
        public bool TryFindCard(string cardId, out Pair pair, out Card card)
        {
            pair = null; card = null;
            if (string.IsNullOrEmpty(cardId) || !cardId.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            // Only playable pairs: a saved card of a pair that was excluded later is not rebuilt, so that challenge is
            // safely replaced by a new deal instead of bringing the excluded pair back.
            foreach (Pair candidate in PlayablePairs)
            {
                if (CardId(candidate.first) == cardId) { pair = candidate; card = candidate.first; return true; }
                if (CardId(candidate.second) == cardId) { pair = candidate; card = candidate.second; return true; }
            }
            return false;
        }

        /// <summary>Pair id of a runtime association id ("conexao:chave-fechadura" -> "chave-fechadura"), null otherwise.</summary>
        public static string PairIdOf(string associationId)
            => associationId != null && associationId.StartsWith(Prefix, StringComparison.Ordinal) ? associationId.Substring(Prefix.Length) : null;

        /// <summary>The pair of a runtime association id ("conexao:chave-fechadura").</summary>
        public bool TryGetPair(string associationId, out Pair pair)
        {
            pair = null;
            if (string.IsNullOrEmpty(associationId)) return false;
            foreach (Pair candidate in PlayablePairs)
                if (candidate.AssociationId == associationId) { pair = candidate; return true; }
            return false;
        }

        /// <summary>
        /// The association rule of a connections challenge: exactly the pairs of this bank, by card id. Every usable
        /// pair is listed, so a resumed challenge and a new one follow the same table.
        /// </summary>
        public ConnectionMatchValidator CreateValidator()
        {
            var table = new List<KeyValuePair<string, string>>();
            foreach (Pair pair in PlayablePairs)
                table.Add(new KeyValuePair<string, string>(CardId(pair.first), CardId(pair.second)));
            return new ConnectionMatchValidator(table);
        }
    }
}
