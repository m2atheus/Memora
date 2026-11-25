using System;
using System.Collections.Generic;
using Memora.Models;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Educational cards of the first phase (houses 1-5): identical pairs. Each challenge draws different images
    /// (never the same image twice, never two images of the same theme pair such as "Abelha" and "Mel", which would
    /// look related), duplicates each one into two runtime cards with unique ids and a shared association.
    /// Two kinds of entries share the bank: the original illustrations (the card draws its blue frame and name pill
    /// around them) and complete card pictures (<see cref="Entry.fullCardArt"/>: frame, cream sheet and name are part
    /// of the picture, shown as they are). The matching rule is the same for both: two copies of one entry.
    /// </summary>
    [CreateAssetMenu(fileName = "EducationalCardBank", menuName = "Memora/Educational Card Bank")]
    public sealed class EducationalCardBank : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Identificador único, sem acentos (também é o nome do arquivo da ilustração).")]
            public string id;
            [Tooltip("Legenda mostrada na carta.")]
            public string displayName;
            public Sprite image;
            [Tooltip("Tema da folha de origem (natureza, corpo, escola, ciências, comunidade).")]
            public string theme;
            [Tooltip("Par temático da folha (ex.: abelha-mel). Um desafio nunca usa duas cartas do mesmo grupo.")]
            public string group;
            [Tooltip("A imagem já é a carta completa (moldura azul, fundo creme e nome): a carta não desenha moldura nem legenda por cima.")]
            public bool fullCardArt;

            public Entry() { }
            public Entry(string id, string displayName, Sprite image, string theme, string group)
            {
                this.id = id; this.displayName = displayName; this.image = image; this.theme = theme; this.group = group;
            }
            public Entry(string id, string displayName, Sprite image, string theme, string group, bool fullCardArt)
                : this(id, displayName, image, theme, group) => this.fullCardArt = fullCardArt;
            public string GroupKey => string.IsNullOrWhiteSpace(group) ? id : group;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();
        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>
        /// Prefix of the first phase's ids in a player's history ("educativa:abacaxi"), which also holds the pairs of
        /// "Memória das Conexões" and "Perguntas e Respostas": the prefix keeps the three kinds apart.
        /// </summary>
        public const string HistoryPrefix = "educativa:";

        /// <summary>History id of an entry (the association id of its two cards).</summary>
        public static string HistoryIdOf(string entryId) => string.IsNullOrWhiteSpace(entryId) ? null : HistoryPrefix + entryId;

        /// <summary>True for the id of a runtime copy of this bank ("abacaxi#1").</summary>
        public static bool IsRuntimeCardId(string cardId)
        {
            int separator = string.IsNullOrEmpty(cardId) ? -1 : cardId.LastIndexOf('#');
            return separator > 0 && separator < cardId.Length - 1;
        }

        /// <summary>Entries that can be shown: an id, a caption and an image.</summary>
        public static bool IsUsable(Entry entry) => entry != null && !string.IsNullOrWhiteSpace(entry.id)
            && !string.IsNullOrWhiteSpace(entry.displayName) && entry.image != null;

        public bool CanBuild(int pairCount) => CanBuild(pairCount, true);

        /// <summary>
        /// <paramref name="includeFullCards"/> false: only the original illustrations (the entries other phases fall back
        /// on, e.g. "Difícil" phase 3, which therefore stays exactly as it was).
        /// </summary>
        public bool CanBuild(int pairCount, bool includeFullCards)
            => pairCount > 0 && Pick(Source(includeFullCards), pairCount, new System.Random(0), true).Count == pairCount;

        private List<Entry> Source(bool includeFullCards)
            => includeFullCards ? entries : entries.FindAll(entry => entry != null && !entry.fullCardArt);

        private static CardData Create(Entry entry, string cardId)
            => CardData.CreateRuntime(cardId, entry.displayName, entry.image, entry.id, !entry.fullCardArt, entry.fullCardArt);

        /// <summary>
        /// Draws <paramref name="pairCount"/> entries in random order: distinct ids and distinct theme groups.
        /// Returns fewer entries when the bank cannot satisfy the request. Pure logic (unit-testable).
        /// </summary>
        public static List<Entry> Pick(IReadOnlyList<Entry> source, int pairCount, System.Random random, bool requireImage = false)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (random == null) throw new ArgumentNullException(nameof(random));
            var pool = new List<Entry>();
            foreach (Entry entry in source)
                if (entry != null && !string.IsNullOrWhiteSpace(entry.id) && (!requireImage || IsUsable(entry))) pool.Add(entry);
            for (int i = pool.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            var picked = new List<Entry>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var groups = new HashSet<string>(StringComparer.Ordinal);
            foreach (Entry entry in pool)
            {
                if (picked.Count == pairCount) break;
                if (!ids.Add(entry.id)) continue;
                if (!groups.Add(entry.GroupKey)) continue;
                picked.Add(entry);
            }
            return picked;
        }

        /// <summary>
        /// Same draw for one player, who never gets back an image from <paramref name="history"/> (their own history,
        /// oldest first; only the <see cref="HistoryPrefix"/> ids count) while the bank has enough images they have not
        /// seen. Only when it is exhausted (e.g. after many "Volte uma casa") every unseen image is used and the rest
        /// comes from the ones seen the longest time ago; <paramref name="repeated"/> tells how many, so nothing is
        /// repeated silently. The rules of a single challenge (distinct ids and theme groups) always apply. An empty
        /// history gives exactly the same draw as <see cref="Pick(IReadOnlyList{Entry}, int, System.Random, bool)"/>.
        /// </summary>
        public static List<Entry> Pick(IReadOnlyList<Entry> source, int pairCount, System.Random random, bool requireImage,
            IReadOnlyList<string> history, out int repeated)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            repeated = 0;
            var seenOrder = new List<string>();
            if (history != null)
                foreach (string id in history)
                    if (id != null && id.StartsWith(HistoryPrefix, StringComparison.Ordinal) && id.Length > HistoryPrefix.Length)
                        seenOrder.Add(id.Substring(HistoryPrefix.Length));
            if (seenOrder.Count == 0) return Pick(source, pairCount, random, requireImage);

            var seen = new HashSet<string>(seenOrder, StringComparer.Ordinal);
            var fresh = new List<Entry>();
            foreach (Entry entry in source) if (entry != null && !seen.Contains(entry.id)) fresh.Add(entry);
            List<Entry> picked = Pick(fresh, pairCount, random, requireImage);
            if (picked.Count >= pairCount) return picked;

            // Exhausted for this player: the oldest images of their history complete the challenge.
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var groups = new HashSet<string>(StringComparer.Ordinal);
            foreach (Entry entry in picked) { ids.Add(entry.id); groups.Add(entry.GroupKey); }
            foreach (string id in seenOrder)
            {
                if (picked.Count >= pairCount) break;
                Entry old = null;
                foreach (Entry entry in source)
                    if (entry != null && entry.id == id && (!requireImage || IsUsable(entry))) { old = entry; break; }
                if (old == null || ids.Contains(old.id) || groups.Contains(old.GroupKey)) continue;
                ids.Add(old.id);
                groups.Add(old.GroupKey);
                picked.Add(old);
                repeated++;
            }
            return picked;
        }

        /// <summary>
        /// Rebuilds one runtime copy from its id ("imageId#1"), e.g. to resume a saved challenge. False when the
        /// image is no longer in the bank.
        /// </summary>
        public bool TryCreateCard(string cardId, out CardData card)
        {
            card = null;
            int separator = string.IsNullOrEmpty(cardId) ? -1 : cardId.LastIndexOf('#');
            if (separator <= 0) return false;
            string entryId = cardId.Substring(0, separator);
            foreach (Entry entry in entries)
            {
                if (!IsUsable(entry) || entry.id != entryId) continue;
                card = Create(entry, cardId);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Two runtime copies of each drawn image ("id#1", "id#2"), matched by their shared association (the entry
        /// id). The caller shuffles the deck and destroys the cards when the challenge ends.
        /// </summary>
        public List<CardData> BuildDeck(int pairCount, System.Random random) => BuildDeck(pairCount, random, true);

        /// <summary>
        /// Same; <paramref name="includeFullCards"/> false draws only the original illustrations (see
        /// <see cref="CanBuild(int, bool)"/>). Either way each drawn theme gives exactly two identical copies.
        /// </summary>
        public List<CardData> BuildDeck(int pairCount, System.Random random, bool includeFullCards)
            => BuildDeck(pairCount, random, includeFullCards, null, out _);

        /// <summary>
        /// Same, for one player: never an image of their <paramref name="history"/> while the bank has enough unseen
        /// ones (see <see cref="Pick(IReadOnlyList{Entry}, int, System.Random, bool, IReadOnlyList{string}, out int)"/>).
        /// </summary>
        public List<CardData> BuildDeck(int pairCount, System.Random random, bool includeFullCards, IReadOnlyList<string> history, out int repeated)
        {
            List<Entry> picked = Pick(Source(includeFullCards), pairCount, random, true, history, out repeated);
            if (picked.Count != pairCount) throw new InvalidOperationException("O banco de cartas educativas não tem imagens suficientes para " + pairCount + " pares.");
            var deck = new List<CardData>(pairCount * 2);
            foreach (Entry entry in picked)
                for (int copy = 1; copy <= 2; copy++)
                    deck.Add(Create(entry, entry.id + "#" + copy));
            return deck;
        }
    }
}
