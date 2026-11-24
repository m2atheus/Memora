using System;
using System.Collections.Generic;
using Memora.Levels.Memory;
using Memora.Models;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Cards of "Perguntas e Respostas" (third phase, houses 11-15): associations of one question and its answer.
    /// Every association is explicit: a stable id ("L3_C01_P01"), the set (sheet) and pair number, the question and the
    /// answer texts, the illustration of each card, the associations it must never share a challenge with (answers
    /// that could fit another question of the same challenge), whether it can be dealt, the association it repeats (a
    /// question asked again on another sheet is the same question for a player) and a review note.
    ///
    /// Runtime ids: question "quiz:L3_C01_P01:P", answer "quiz:L3_C01_P01:R", association "quiz:L3_C01_P01".
    /// The card shows its own illustration and its text (rendered by the game, never baked into the picture).
    /// </summary>
    [CreateAssetMenu(fileName = "QuizCardBank", menuName = "Memora/Quiz Card Bank")]
    public sealed class QuizCardBank : ScriptableObject
    {
        public const string Prefix = "quiz:";
        public const string QuestionSuffix = ":P", AnswerSuffix = ":R";
        /// <summary>Board phase of this bank ("Perguntas e Respostas", houses 11-15).</summary>
        public const int PhaseNumber = 3;

        [Serializable]
        public sealed class Pair
        {
            [Tooltip("Identificador único e estável (ex.: L3_C01_P01).")]
            public string id;
            [Tooltip("Conjunto (folha) de origem.")]
            public int set;
            [Tooltip("Número do par dentro do conjunto.")]
            public int number;
            [TextArea(2, 4)] public string question;
            [TextArea(2, 4)] public string answer;
            [Tooltip("Tema curto mostrado na faixa de acerto (ex.: Separação do lixo). Só apresentação: a pergunta não muda.")]
            public string topic;
            public Sprite questionImage;
            public Sprite answerImage;
            [Tooltip("Associações que nunca aparecem no mesmo desafio que esta (respostas que serviriam a outra pergunta).")]
            public List<string> avoidWith = new List<string>();
            [Tooltip("Desmarcado: fora dos sorteios (ex.: pergunta repetida em outra folha).")]
            public bool available = true;
            [Tooltip("Associação que esta repete (mesma pergunta em outra folha); vazia quando é a original.")]
            public string duplicateOf;
            [Tooltip("Observação para a revisão pedagógica (nunca exibida no jogo).")]
            [TextArea(1, 3)] public string reviewNote;

            public Pair() { }
            public Pair(string id, int set, int number, string question, string answer, Sprite questionImage, Sprite answerImage, params string[] avoidWith)
            {
                this.id = id; this.set = set; this.number = number; this.question = question; this.answer = answer;
                this.questionImage = questionImage; this.answerImage = answerImage;
                this.avoidWith = new List<string>(avoidWith ?? Array.Empty<string>());
            }

            public string AssociationId => Prefix + id;
            public string QuestionCardId => Prefix + id + QuestionSuffix;
            public string AnswerCardId => Prefix + id + AnswerSuffix;
        }

        [SerializeField] private List<Pair> pairs = new List<Pair>();
        public IReadOnlyList<Pair> Pairs => pairs;

        /// <summary>Test and tooling hook: replaces the pairs (the asset is never modified at runtime).</summary>
        public void SetPairs(IEnumerable<Pair> value) => pairs = new List<Pair>(value);

        /// <summary>Complete association: id, both texts and (in game) both illustrations.</summary>
        public static bool IsUsable(Pair pair, bool requireImage = true)
            => pair != null && !string.IsNullOrWhiteSpace(pair.id) && !string.IsNullOrWhiteSpace(pair.question) && !string.IsNullOrWhiteSpace(pair.answer)
                && (!requireImage || (pair.questionImage != null && pair.answerImage != null));

        /// <summary>An association the game may deal: usable and available (a repeated question is not).</summary>
        public static bool IsPlayable(Pair pair, bool requireImage = true) => IsUsable(pair, requireImage) && pair.available;

        /// <summary>Every association the game may deal, each id once.</summary>
        public List<Pair> PlayablePairs => Distinct(pairs, true);
        public int PlayableCount => PlayablePairs.Count;

        private static List<Pair> Distinct(IEnumerable<Pair> source, bool requireImage)
        {
            var result = new List<Pair>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Pair pair in source)
                if (IsPlayable(pair, requireImage) && ids.Add(pair.id)) result.Add(pair);
            return result;
        }

        /// <summary>Associations one player needs to play the whole phase once (houses 11-15) in a difficulty.</summary>
        public static int PairsNeededForPhase(GameDifficulty difficulty)
        {
            int total = 0;
            for (int house = ChallengePhases.All[2].firstHouse; house <= ChallengePhases.All[2].lastHouse; house++)
                total += BoardJourney.PairCountFor(house, difficulty);
            return total;
        }

        /// <summary>The bank lets a player go through the five houses without ever seeing a question twice.</summary>
        public bool CoversPhase(GameDifficulty difficulty) => PlayableCount >= PairsNeededForPhase(difficulty);

        public bool CanBuild(int count) => count > 0 && PlayableCount >= count;

        /// <summary>
        /// Draws associations for one player (see <see cref="ConnectionPairPicker"/>): never one of their
        /// <paramref name="history"/> while unseen ones are enough, never two that could be confused, every set mixed.
        /// </summary>
        public static List<Pair> Pick(IReadOnlyList<Pair> source, int count, System.Random random, bool requireImage, IReadOnlyList<string> history, out int repeated)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return ConnectionPairPicker.Pick(Distinct(source, requireImage), pair => pair.id, pair => pair.avoidWith, count, random, history, out repeated);
        }

        /// <summary>
        /// Deck of one player's new challenge: a question card and an answer card per drawn association, each with its
        /// own id, sharing the association. <paramref name="repeated"/>: associations that had to come back (bank exhausted).
        /// </summary>
        public List<CardData> BuildDeck(int count, System.Random random, IReadOnlyList<string> history, out int repeated)
        {
            List<Pair> picked = Pick(PlayablePairs, count, random, true, history, out repeated);
            if (picked.Count != count) throw new InvalidOperationException("O banco de perguntas não tem associações suficientes para " + count + " pares.");
            var deck = new List<CardData>(count * 2);
            foreach (Pair pair in picked)
            {
                deck.Add(CreateQuestion(pair));
                deck.Add(CreateAnswer(pair));
            }
            return deck;
        }

        private static CardData CreateQuestion(Pair pair)
            => CardData.CreateRuntime(pair.QuestionCardId, pair.question, pair.questionImage, pair.AssociationId, false, false, CardRole.Question);

        private static CardData CreateAnswer(Pair pair)
            => CardData.CreateRuntime(pair.AnswerCardId, pair.answer, pair.answerImage, pair.AssociationId, false, false, CardRole.Answer);

        /// <summary>
        /// Rebuilds one runtime card from its id, e.g. to resume a saved challenge. Only playable associations: a card of
        /// an association made unavailable later is not rebuilt, and that challenge is safely dealt again instead.
        /// </summary>
        public bool TryCreateCard(string cardId, out CardData card)
        {
            card = null;
            if (string.IsNullOrEmpty(cardId) || !cardId.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            foreach (Pair pair in PlayablePairs)
            {
                if (pair.QuestionCardId == cardId) { card = CreateQuestion(pair); return true; }
                if (pair.AnswerCardId == cardId) { card = CreateAnswer(pair); return true; }
            }
            return false;
        }

        public bool TryGetPair(string associationId, out Pair pair)
        {
            pair = null;
            if (string.IsNullOrEmpty(associationId)) return false;
            foreach (Pair candidate in PlayablePairs)
                if (candidate.AssociationId == associationId) { pair = candidate; return true; }
            return false;
        }

        /// <summary>Association id of a runtime association ("quiz:L3_C01_P01" -> "L3_C01_P01"), null otherwise.</summary>
        public static string PairIdOf(string associationId)
            => associationId != null && associationId.StartsWith(Prefix, StringComparison.Ordinal) ? associationId.Substring(Prefix.Length) : null;

        public static bool IsQuizCard(CardData card) => card != null && card.Id != null && card.Id.StartsWith(Prefix, StringComparison.Ordinal) && card.Role != CardRole.None;

        /// <summary>The rule of every quiz challenge: exactly the playable associations of this bank, question + answer.</summary>
        public QuestionAnswerMatchValidator CreateValidator()
        {
            var table = new List<KeyValuePair<string, string>>();
            foreach (Pair pair in PlayablePairs) table.Add(new KeyValuePair<string, string>(pair.QuestionCardId, pair.AnswerCardId));
            return new QuestionAnswerMatchValidator(table);
        }

        /// <summary>
        /// Text as the card shows it: the game's fonts have no subscript "₂" nor curly quotes, so they become TextMeshPro's
        /// own subscript and straight quotes (the bank keeps the original text).
        /// </summary>
        public static string ForDisplay(string text)
            => string.IsNullOrEmpty(text) ? string.Empty
                : text.Replace("₂", "<sub>2</sub>").Replace('“', '"').Replace('”', '"').Replace('‘', '\'').Replace('’', '\'');
    }
}
