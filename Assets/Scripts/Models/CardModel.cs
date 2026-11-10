using System;

namespace Memora.Models
{
    /// <summary>One runtime card instance; the same CardData can be reused safely.</summary>
    public sealed class CardModel
    {
        public CardData Data { get; }
        public bool IsFaceUp { get; private set; }
        public bool IsMatched { get; private set; }
        public event Action Changed;

        public CardModel(CardData data)
        {
            if (data == null || !data.IsValid)
                throw new ArgumentException("A card requires valid configuration.", nameof(data));
            Data = data;
        }

        internal void Reveal()
        {
            IsFaceUp = true;
            Changed?.Invoke();
        }

        internal void Hide()
        {
            IsFaceUp = false;
            Changed?.Invoke();
        }

        internal void MarkMatched()
        {
            IsMatched = true;
            Changed?.Invoke();
        }
    }
}
