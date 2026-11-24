using System;
using System.Collections.Generic;
using Memora.Models;

namespace Memora.Levels.Memory
{
    /// <summary>
    /// Association rule of "Memória das Conexões": two different cards form a pair only when the connection table of
    /// the challenge says so (e.g. "Chave" + "Fechadura"). The table comes from the explicit pairs of the card bank,
    /// never from sprite names, categories or captions, so cards of the same theme never match each other by accident.
    /// </summary>
    public sealed class ConnectionMatchValidator : IMatchValidator
    {
        private readonly Dictionary<string, string> partners = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary><paramref name="pairs"/>: card id of each side of every connection (order does not matter).</summary>
        public ConnectionMatchValidator(IEnumerable<KeyValuePair<string, string>> pairs)
        {
            if (pairs == null) throw new ArgumentNullException(nameof(pairs));
            foreach (KeyValuePair<string, string> pair in pairs)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value) || pair.Key == pair.Value)
                    throw new ArgumentException("A connection needs two different card ids.", nameof(pairs));
                if (partners.ContainsKey(pair.Key) || partners.ContainsKey(pair.Value))
                    throw new ArgumentException("Each card belongs to a single connection: " + pair.Key + " / " + pair.Value, nameof(pairs));
                partners[pair.Key] = pair.Value;
                partners[pair.Value] = pair.Key;
            }
        }

        public int ConnectionCount => partners.Count / 2;

        public bool TryGetPartner(string cardId, out string partner)
        {
            partner = null;
            return cardId != null && partners.TryGetValue(cardId, out partner);
        }

        public bool IsMatch(CardData first, CardData second)
        {
            return first != null && second != null && first.IsValid && second.IsValid
                && !string.Equals(first.Id, second.Id, StringComparison.Ordinal)
                && partners.TryGetValue(first.Id, out string partner)
                && string.Equals(partner, second.Id, StringComparison.Ordinal);
        }
    }
}
