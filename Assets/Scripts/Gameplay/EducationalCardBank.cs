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
        {
            List<Entry> picked = Pick(Source(includeFullCards), pairCount, random, true);
            if (picked.Count != pairCount) throw new InvalidOperationException("O banco de cartas educativas não tem imagens suficientes para " + pairCount + " pares.");
            var deck = new List<CardData>(pairCount * 2);
            foreach (Entry entry in picked)
                for (int copy = 1; copy <= 2; copy++)
                    deck.Add(Create(entry, entry.id + "#" + copy));
            return deck;
        }
    }
}
