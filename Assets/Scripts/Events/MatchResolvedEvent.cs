using Memora.Models;

namespace Memora.Events
{
    public readonly struct MatchResolvedEvent
    {
        public CardModel First { get; }
        public CardModel Second { get; }
        public bool IsMatch { get; }

        public MatchResolvedEvent(CardModel first, CardModel second, bool isMatch)
        {
            First = first;
            Second = second;
            IsMatch = isMatch;
        }
    }
}
