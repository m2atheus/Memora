using System;
using Memora.Models;

namespace Memora.Levels.Memory
{
    /// <summary>Default association rule; ids distinguish cards, association ids group pairs.</summary>
    public sealed class MatchValidator : IMatchValidator
    {
        public bool IsMatch(CardData first, CardData second)
        {
            return first != null && second != null && first.IsValid && second.IsValid
                && !string.Equals(first.Id, second.Id, StringComparison.Ordinal)
                && string.Equals(first.AssociationId, second.AssociationId, StringComparison.Ordinal);
        }
    }
}
