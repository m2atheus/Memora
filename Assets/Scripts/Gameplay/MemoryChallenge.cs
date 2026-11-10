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
    /// <summary>Timing and UI adapter for the existing MemorySession and MatchValidator rules.</summary>
    public sealed class MemoryChallenge : MonoBehaviour
    {
        [SerializeField] private CardData[] cardPool;
        [SerializeField] private MemoryCardUI[] cards;
        [SerializeField] private GridLayoutGroup grid;
        private GameManager game;
        private float resolveRemaining;
        private bool completionSent;
        private bool solo;
        public MemorySession Session { get; private set; }
        public int MatchedPairs => Session == null ? 0 : Session.Cards.Count(card => card.IsMatched) / 2;
        public bool IsResolving => resolveRemaining > 0f || cards.Any(card => card.gameObject.activeSelf && card.IsAnimating);
        public event Action Completed;
        public event Action<string> FeedbackChanged;
        /// <summary>Pairs found, pairs in the challenge and whether the last attempt matched (null when a challenge starts).</summary>
        public event Action<int, int, bool?> PairProgress;

        /// <summary>Presentation only: passes the visual theme to every card.</summary>
        public void SetTheme(GameplayTheme theme)
        {
            foreach (MemoryCardUI card in cards) card.SetTheme(theme);
        }
        private void Awake() { foreach (MemoryCardUI card in cards) card.Clicked += OnClick; }
        private void OnClick(int index) => TrySelect(index);

        public void Begin(GameManager owner, int pairCount, int seed) => Begin(owner, pairCount, seed, false);

        /// <summary>Starts the active player's challenge. Solo only changes the wording, never the rules.</summary>
        public void Begin(GameManager owner, int pairCount, int seed, bool solo)
        {
            game = owner;
            this.solo = solo;
            if (Session != null) Session.PairResolved -= OnPair;
            var random = new System.Random(seed);
            var groups = cardPool.GroupBy(card => card.AssociationId).Select(group => group.ToArray()).ToList();
            if (pairCount < 1 || pairCount > groups.Count || pairCount * 2 > cards.Length || groups.Any(pair => pair.Length != 2))
                throw new InvalidOperationException("Configure pares completos para o desafio de memória.");
            Shuffle(groups, random);
            var deck = groups.Take(pairCount).SelectMany(pair => pair).ToList();
            Shuffle(deck, random);
            Session = new MemorySession(deck, new MatchValidator());
            Session.PairResolved += OnPair;
            completionSent = false;
            resolveRemaining = 0f;
            grid.constraintCount = pairCount == 2 ? 2 : pairCount;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].gameObject.SetActive(i < deck.Count);
                if (i < deck.Count) cards[i].Bind(Session.Cards[i], i, owner);
            }
            PairProgress?.Invoke(0, pairCount, null);
            FeedbackChanged?.Invoke(solo ? "Vire duas cartas e procure os pares. Observe com atenção!"
                : "Vire duas cartas e procure os pares. A equipe pode ajudar a lembrar!");
        }
        private static void Shuffle<T>(IList<T> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); T item = list[i]; list[i] = list[j]; list[j] = item; }
        }
        public bool TrySelect(int index) => isActiveAndEnabled && game != null && game.IsPlaying
            && Session != null && !completionSent && !IsResolving && Session.TrySelect(index);
        private void OnPair(MatchResolvedEvent result)
        {
            resolveRemaining = result.IsMatch ? .55f : 1.15f;
            if (!result.IsMatch)
                for (int i = 0; i < Session.Cards.Count && i < cards.Length; i++)
                    if (Session.Cards[i].IsFaceUp && !Session.Cards[i].IsMatched) cards[i].PlayMismatch();
            PairProgress?.Invoke(MatchedPairs, Session.Cards.Count / 2, result.IsMatch);
            FeedbackChanged?.Invoke(result.IsMatch
                ? solo ? "Muito bem! Você encontrou um par!" : "Muito bem! Mais um par para a equipe!"
                : solo ? "Quase! Guarde onde estão essas cartas e tente de novo." : "Quase! Lembrem juntos onde estão essas cartas.");
        }
        private void Update()
        {
            if (game == null || !game.IsPlaying || Session == null || resolveRemaining <= 0f) return;
            resolveRemaining = Mathf.Max(0f, resolveRemaining - Time.unscaledDeltaTime);
            if (resolveRemaining > 0f) return;
            if (Session.HasPendingMismatch) Session.TryHideMismatch();
            if (Session.IsCompleted && !completionSent) { completionSent = true; Completed?.Invoke(); }
        }
        private void OnDestroy() { if (Session != null) Session.PairResolved -= OnPair; }
    }
}
