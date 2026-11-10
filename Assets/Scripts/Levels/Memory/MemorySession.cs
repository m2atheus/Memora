using System;
using System.Collections.Generic;
using Memora.Events;
using Memora.Models;

namespace Memora.Levels.Memory
{
    /// <summary>Minimal pair-selection rules. Timing, input, score and level progression are external.</summary>
    public sealed class MemorySession
    {
        private readonly List<CardModel> cards = new List<CardModel>();
        private readonly IMatchValidator validator;
        private CardModel first;
        private CardModel second;
        private bool isProcessing;
        private int matchedCount;

        public IReadOnlyList<CardModel> Cards => cards.AsReadOnly();
        public bool HasPendingMismatch => second != null;
        public bool IsCompleted => matchedCount == cards.Count;
        public event Action<MatchResolvedEvent> PairResolved;

        public MemorySession(IReadOnlyList<CardData> deck, IMatchValidator validator)
        {
            if (deck == null || deck.Count < 2 || deck.Count % 2 != 0)
                throw new ArgumentException("A deck needs an even number of cards, at least two.", nameof(deck));
            this.validator = validator ?? throw new ArgumentNullException(nameof(validator));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (CardData data in deck)
            {
                if (data == null || !data.IsValid || !ids.Add(data.Id))
                    throw new ArgumentException("Cards need valid, unique ids.", nameof(deck));
                cards.Add(new CardModel(data));
            }
        }

        public bool TrySelect(int index)
        {
            if (isProcessing || HasPendingMismatch || index < 0 || index >= cards.Count)
                return false;
            CardModel selected = cards[index];
            if (selected.IsFaceUp || selected.IsMatched)
                return false;

            isProcessing = true;
            try
            {
                selected.Reveal();
                if (first == null)
                {
                    first = selected;
                    return true;
                }

                CardModel previous = first;
                bool isMatch = validator.IsMatch(previous.Data, selected.Data);
                if (isMatch)
                {
                    previous.MarkMatched();
                    selected.MarkMatched();
                    matchedCount += 2;
                    first = null;
                }
                else
                {
                    second = selected;
                }
                PairResolved?.Invoke(new MatchResolvedEvent(previous, selected, isMatch));
                return true;
            }
            finally
            {
                isProcessing = false;
            }
        }

        /// <summary>
        /// Marks a pair as already found when a saved challenge is resumed (no event, no attempt). Only valid pairs
        /// of untouched cards, before any selection.
        /// </summary>
        public bool TryRestoreMatched(int firstIndex, int secondIndex)
        {
            if (isProcessing || first != null || firstIndex == secondIndex
                || firstIndex < 0 || firstIndex >= cards.Count || secondIndex < 0 || secondIndex >= cards.Count) return false;
            CardModel a = cards[firstIndex], b = cards[secondIndex];
            if (a.IsMatched || b.IsMatched || !validator.IsMatch(a.Data, b.Data)) return false;
            a.Reveal(); b.Reveal();
            a.MarkMatched(); b.MarkMatched();
            matchedCount += 2;
            return true;
        }

        /// <summary>A single card is face up, waiting for its partner.</summary>
        public bool HasPendingSelection => first != null && second == null;

        /// <summary>
        /// Turns the waiting single card face down again (no attempt is recorded). Used before the cards are
        /// rearranged, so nothing waits for a comparison with a card that moved.
        /// </summary>
        public bool TryCancelSelection()
        {
            if (isProcessing || !HasPendingSelection) return false;
            isProcessing = true;
            try
            {
                first.Hide();
                first = null;
                return true;
            }
            finally
            {
                isProcessing = false;
            }
        }

        public bool TryHideMismatch()
        {
            if (isProcessing || !HasPendingMismatch)
                return false;
            isProcessing = true;
            try
            {
                first.Hide();
                second.Hide();
                first = null;
                second = null;
                return true;
            }
            finally
            {
                isProcessing = false;
            }
        }
    }
}
