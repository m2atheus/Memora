using System;
using System.Collections.Generic;
using Memora.Models;

namespace Memora.Levels.Memory
{
    /// <summary>
    /// Association rule of "Perguntas e Respostas": two cards form a pair only when one is a question, the other is an
    /// answer, and the explicit table of the challenge says the answer belongs to that question. Two questions (or two
    /// answers) never match, and texts or file names are never compared.
    /// </summary>
    public sealed class QuestionAnswerMatchValidator : IMatchValidator
    {
        /// <summary>Question card id -> its answer card id.</summary>
        private readonly Dictionary<string, string> answers = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary><paramref name="pairs"/>: (question card id, answer card id) of every association.</summary>
        public QuestionAnswerMatchValidator(IEnumerable<KeyValuePair<string, string>> pairs)
        {
            if (pairs == null) throw new ArgumentNullException(nameof(pairs));
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in pairs)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value) || pair.Key == pair.Value)
                    throw new ArgumentException("An association needs a question card and a different answer card.", nameof(pairs));
                if (!used.Add(pair.Key) || !used.Add(pair.Value))
                    throw new ArgumentException("Each card belongs to a single association: " + pair.Key + " / " + pair.Value, nameof(pairs));
                answers[pair.Key] = pair.Value;
            }
        }

        public int AssociationCount => answers.Count;

        public bool IsMatch(CardData first, CardData second)
        {
            if (first == null || second == null || !first.IsValid || !second.IsValid) return false;
            if (string.Equals(first.Id, second.Id, StringComparison.Ordinal)) return false;
            CardData question = first.Role == CardRole.Question ? first : second.Role == CardRole.Question ? second : null;
            CardData answer = question == first ? second : first;
            if (question == null || answer.Role != CardRole.Answer) return false;
            return answers.TryGetValue(question.Id, out string expected) && string.Equals(expected, answer.Id, StringComparison.Ordinal)
                && string.Equals(question.AssociationId, answer.AssociationId, StringComparison.Ordinal);
        }
    }
}
