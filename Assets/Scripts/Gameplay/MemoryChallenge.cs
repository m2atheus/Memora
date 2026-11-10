using System;
using System.Collections.Generic;
using System.Linq;
using Memora.Core;
using Memora.Events;
using Memora.Levels.Memory;
using Memora.Models;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Timing and UI adapter for the existing MemorySession and MatchValidator rules.
    /// Grid slots are mapped to session cards; an optional special card takes one random extra slot. The special
    /// card never enters the MemorySession, so it can neither be compared nor count towards completion.
    /// </summary>
    public sealed class MemoryChallenge : MonoBehaviour
    {
        /// <summary>Pause between the end of the special card's flip and its effect, so its face is seen first.</summary>
        private const float SpecialRevealHold = .35f;
        [SerializeField] private CardData[] cardPool;
        [SerializeField] private MemoryCardUI[] cards;
        [SerializeField] private GridLayoutGroup grid;
        [Tooltip("Cartas educativas da primeira fase (casas 1 a 5): pares de imagens idênticas.")]
        [SerializeField] private EducationalCardBank firstPhaseBank;
        /// <summary>Runtime copies created for the current challenge (educational pairs), destroyed with it.</summary>
        private readonly List<CardData> runtimeCards = new List<CardData>();
        /// <summary>Stagger between cards when a challenge deals its grid.</summary>
        private const float DealStagger = .028f;
        private readonly HashSet<MemoryCardUI> wired = new HashSet<MemoryCardUI>();
        private MemoryCardUI template;
        private GameManager game;
        private GameplayTheme theme;
        private float resolveRemaining, specialRemaining;
        private bool completionSent;
        private bool solo;
        private bool locked;
        private int[] sessionOfSlot = Array.Empty<int>();
        private int[] slotOfSession = Array.Empty<int>();
        public MemorySession Session { get; private set; }
        public int MatchedPairs => Session == null ? 0 : Session.Cards.Count(card => card.IsMatched) / 2;
        public int PairCount => Session == null ? 0 : Session.Cards.Count / 2;
        public bool IsResolving => resolveRemaining > 0f || specialRemaining > 0f || cards.Any(card => card != null && card.gameObject.activeSelf && card.IsAnimating);
        /// <summary>Total cards shown (pairs plus the special card).</summary>
        public int SlotCount => sessionOfSlot.Length;
        /// <summary>Grid slot of the special card, -1 when the challenge has none.</summary>
        public int SpecialSlot { get; private set; } = -1;
        public SpecialCardType SpecialType { get; private set; }
        public bool SpecialRevealed { get; private set; }
        /// <summary>Input blocked: a special effect is being applied, or the challenge was ended early.</summary>
        public bool IsLocked => locked;
        public MemoryGridLayout Layout { get; private set; }
        public Vector2 GridSize => Layout.Count > 0 ? Layout.Size : Vector2.zero;
        public event Action Completed;
        public event Action<string> FeedbackChanged;
        /// <summary>Pairs found, pairs in the challenge and whether the last attempt matched (null when a challenge starts).</summary>
        public event Action<int, int, bool?> PairProgress;
        /// <summary>The special card finished flipping face up; input stays locked until the owner resumes or aborts.</summary>
        public event Action<SpecialCardType> SpecialRevealedEvent;

        /// <summary>Presentation only: passes the visual theme to every card.</summary>
        public void SetTheme(GameplayTheme value)
        {
            theme = value;
            EnsureCapacity(BoardJourney.MaxPairCount * 2 + 1);
            foreach (MemoryCardUI card in cards) card.SetTheme(theme);
        }
        private void Awake() => EnsureCapacity(BoardJourney.MaxPairCount * 2 + 1);
        private void OnClick(int index) => TrySelect(index);

        /// <summary>
        /// The scene authors a few card slots; the rest are cloned once from an untouched copy of the first slot
        /// (before any card builds its decoration), so every slot looks and behaves the same.
        /// </summary>
        private void EnsureCapacity(int needed)
        {
            if (cards == null || cards.Length == 0) throw new InvalidOperationException("Configure ao menos uma carta no desafio de memória.");
            if (cards.Length < needed)
            {
                Transform parent = cards[0].transform.parent;
                if (template == null)
                {
                    template = Instantiate(cards[0], parent);
                    template.name = "MemoryCardTemplate";
                    template.gameObject.SetActive(false);
                }
                var list = cards.ToList();
                while (list.Count < needed)
                {
                    MemoryCardUI clone = Instantiate(template, parent);
                    clone.name = "MemoryCard_" + list.Count;
                    clone.gameObject.SetActive(false);
                    if (theme != null) clone.SetTheme(theme);
                    list.Add(clone);
                }
                cards = list.ToArray();
            }
            foreach (MemoryCardUI card in cards)
                if (wired.Add(card)) card.Clicked += OnClick;
        }

        public void Begin(GameManager owner, int pairCount, int seed) => Begin(owner, pairCount, seed, false);

        public void Begin(GameManager owner, int pairCount, int seed, bool solo) => Begin(owner, pairCount, seed, solo, SpecialCardType.None);

        public void Begin(GameManager owner, int pairCount, int seed, bool solo, SpecialCardType special)
            => Begin(owner, pairCount, seed, solo, special, 0);

        /// <summary>True when the challenge of this house uses the educational identical pairs (first phase).</summary>
        public bool UsesEducationalCards(int house) => house >= 1 && house <= BoardJourney.FirstPhaseLastHouse && firstPhaseBank != null;

        /// <summary>
        /// Starts the active player's challenge. Solo only changes the wording, never the rules. Houses 1-5 draw
        /// identical pairs from the educational bank; every other house keeps the configured card pool.
        /// </summary>
        public void Begin(GameManager owner, int pairCount, int seed, bool solo, SpecialCardType special, int house)
        {
            game = owner;
            this.solo = solo;
            if (Session != null) Session.PairResolved -= OnPair;
            var random = new System.Random(seed);
            bool hasSpecial = special != SpecialCardType.None;
            int total = pairCount * 2 + (hasSpecial ? 1 : 0);
            List<CardData> deck;
            var previousRuntime = new List<CardData>(runtimeCards);
            runtimeCards.Clear();
            if (UsesEducationalCards(house) && firstPhaseBank.CanBuild(pairCount))
            {
                // Different images every challenge; two copies of each, matched by their shared association.
                deck = firstPhaseBank.BuildDeck(pairCount, random);
                runtimeCards.AddRange(deck);
            }
            else
            {
                var groups = cardPool.GroupBy(card => card.AssociationId).Select(group => group.ToArray()).ToList();
                if (pairCount < 1 || pairCount > groups.Count || groups.Any(pair => pair.Length != 2))
                    throw new InvalidOperationException("Configure pares completos para o desafio de memória.");
                Shuffle(groups, random);
                deck = groups.Take(pairCount).SelectMany(pair => pair).ToList();
            }
            EnsureCapacity(total);
            Shuffle(deck, random);
            Session = new MemorySession(deck, new MatchValidator());
            // The previous challenge's runtime cards are no longer referenced by any session.
            ReleaseRuntimeCards(previousRuntime);
            Session.PairResolved += OnPair;
            completionSent = false;
            locked = false;
            resolveRemaining = specialRemaining = 0f;
            SpecialType = special;
            SpecialRevealed = false;
            // The special card takes a random slot anywhere in the grid; normal cards fill the others in order.
            SpecialSlot = hasSpecial ? random.Next(total) : -1;
            sessionOfSlot = new int[total];
            slotOfSession = new int[deck.Count];
            for (int slot = 0, next = 0; slot < total; slot++)
            {
                if (slot == SpecialSlot) { sessionOfSlot[slot] = -1; continue; }
                sessionOfSlot[slot] = next;
                slotOfSession[next] = slot;
                next++;
            }
            for (int i = 0; i < cards.Length; i++)
            {
                bool used = i < total;
                cards[i].gameObject.SetActive(used);
                if (!used) continue;
                if (i == SpecialSlot) cards[i].BindSpecial(special, i, owner);
                else cards[i].Bind(Session.Cards[sessionOfSlot[i]], i, owner);
            }
            ApplyLayout(total);
            PairProgress?.Invoke(0, pairCount, null);
            FeedbackChanged?.Invoke(solo ? "Vire duas cartas e procure os pares. Observe com atenção!"
                : "Vire duas cartas e procure os pares. A equipe pode ajudar a lembrar!");
        }

        /// <summary>Centred rows at a uniform scale; the authored card proportions are never distorted.</summary>
        private void ApplyLayout(int total)
        {
            Vector2 cell = grid != null ? grid.cellSize : ((RectTransform)cards[0].transform).sizeDelta;
            float spacing = grid != null ? grid.spacing.x : 20f;
            // Same area the challenge panel reserves for its grid: cards grow up to 120% with few cards and shrink
            // only as much as needed with many (never distorted).
            Layout = MemoryGridLayout.Compute(total, cell, spacing, ChallengePanelLayout.MaxGridArea, ChallengePanelLayout.MaxCardScale);
            // The grid component is kept for its authored cell/spacing values; positions are set here instead,
            // because a GridLayoutGroup cannot centre an incomplete last row.
            if (grid != null)
            {
                grid.enabled = false;
                ((RectTransform)grid.transform).sizeDelta = Layout.Size;
            }
            for (int i = 0; i < total; i++)
            {
                var rect = (RectTransform)cards[i].transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = cell;
                rect.anchoredPosition = Layout.Position(i);
                rect.localScale = new Vector3(Layout.Scale, Layout.Scale, 1f);
                // A short "deal": cards pop in one after another, in reading order.
                cards[i].PlayEntrance(i * DealStagger);
            }
        }

        private static void Shuffle<T>(IList<T> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); T item = list[i]; list[i] = list[j]; list[j] = item; }
        }

        /// <summary>Grid slot showing a given MemorySession card.</summary>
        public int SlotOf(int sessionIndex) => sessionIndex >= 0 && sessionIndex < slotOfSession.Length ? slotOfSession[sessionIndex] : -1;
        /// <summary>MemorySession card shown at a grid slot, -1 for the special card or an unused slot.</summary>
        public int SessionIndexOf(int slot) => slot >= 0 && slot < sessionOfSlot.Length ? sessionOfSlot[slot] : -1;

        private bool CanInteract => isActiveAndEnabled && game != null && game.IsPlaying && Session != null
            && !completionSent && !locked && !IsResolving;

        /// <summary>Selects the card at a grid slot: pairs go to MemorySession, the special card to its own event.</summary>
        public bool TrySelect(int slot)
        {
            if (!CanInteract || slot < 0 || slot >= sessionOfSlot.Length) return false;
            if (slot == SpecialSlot) return TryRevealSpecial();
            return Session.TrySelect(sessionOfSlot[slot]);
        }

        /// <summary>
        /// Reveals the special card once. A normal card already face up stays selected (the special card is not an
        /// attempt), so the player simply picks its partner after the effect.
        /// </summary>
        private bool TryRevealSpecial()
        {
            if (SpecialSlot < 0 || SpecialRevealed || !cards[SpecialSlot].RevealSpecial()) return false;
            SpecialRevealed = true;
            locked = true;
            specialRemaining = cards[SpecialSlot].FlipSeconds + SpecialRevealHold;
            return true;
        }

        /// <summary>Unlocks the challenge after a forward/back effect: the remaining pairs can be found as before.</summary>
        public void ResumeAfterSpecial(string feedback = null)
        {
            if (completionSent || Session == null) return;
            locked = false;
            if (!string.IsNullOrEmpty(feedback)) FeedbackChanged?.Invoke(feedback);
        }

        /// <summary>
        /// Ends the challenge early ("Passar a vez" or an arrival): no completion event, no further clicks. The
        /// incomplete state is discarded by the next Begin.
        /// </summary>
        public void Abort()
        {
            locked = true;
            completionSent = true;
            resolveRemaining = specialRemaining = 0f;
        }

        private void OnPair(MatchResolvedEvent result)
        {
            resolveRemaining = result.IsMatch ? .55f : 1.15f;
            if (!result.IsMatch)
                for (int i = 0; i < Session.Cards.Count; i++)
                {
                    int slot = SlotOf(i);
                    if (Session.Cards[i].IsFaceUp && !Session.Cards[i].IsMatched && slot >= 0 && slot < cards.Length) cards[slot].PlayMismatch();
                }
            PairProgress?.Invoke(MatchedPairs, Session.Cards.Count / 2, result.IsMatch);
            FeedbackChanged?.Invoke(result.IsMatch
                ? solo ? "Muito bem! Você encontrou um par!" : "Muito bem! Mais um par para a equipe!"
                : solo ? "Quase! Guarde onde estão essas cartas e tente de novo." : "Quase! Lembrem juntos onde estão essas cartas.");
        }
        private void Update()
        {
            if (game == null || !game.IsPlaying || Session == null || completionSent) return;
            float dt = Time.unscaledDeltaTime;
            if (specialRemaining > 0f)
            {
                specialRemaining = Mathf.Max(0f, specialRemaining - dt);
                if (specialRemaining <= 0f) SpecialRevealedEvent?.Invoke(SpecialType);
            }
            if (resolveRemaining <= 0f) return;
            resolveRemaining = Mathf.Max(0f, resolveRemaining - dt);
            if (resolveRemaining > 0f) return;
            if (Session.HasPendingMismatch) Session.TryHideMismatch();
            if (Session.IsCompleted && !completionSent) { completionSent = true; Completed?.Invoke(); }
        }
        private static void ReleaseRuntimeCards(List<CardData> cardsToRelease)
        {
            foreach (CardData card in cardsToRelease)
            {
                if (card == null) continue;
                if (Application.isPlaying) Destroy(card); else DestroyImmediate(card);
            }
            cardsToRelease.Clear();
        }

        private void OnDestroy()
        {
            if (Session != null) Session.PairResolved -= OnPair;
            ReleaseRuntimeCards(runtimeCards);
        }
    }
}
