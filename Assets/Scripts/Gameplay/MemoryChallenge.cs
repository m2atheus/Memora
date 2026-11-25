using System;
using System.Collections.Generic;
using System.Linq;
using Memora.Audio;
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
    /// Grid slots are mapped to session cards; the extra cards of the phase (empty distractors and the house's
    /// special card, see <see cref="ChallengeComposition"/>) take random slots among them. Extra cards never enter
    /// the MemorySession, so they can neither be compared nor count towards completion.
    /// </summary>
    public sealed class MemoryChallenge : MonoBehaviour
    {
        /// <summary>Pause between the end of the special card's flip and its effect, so its face is seen first.</summary>
        private const float SpecialRevealHold = .35f;
        public const string EmptyCardFeedback = "Nada por aqui! Continue procurando os pares.";
        [Tooltip("Pares das fases 2 e 3 (duas cartas por associação). Quando o desafio pede mais pares do que este conjunto tem, os pares vêm do banco educativo.")]
        [SerializeField] private CardData[] cardPool;
        [SerializeField] private MemoryCardUI[] cards;
        [SerializeField] private GridLayoutGroup grid;
        [Tooltip("Cartas educativas: usadas na primeira fase (casas 1 a 5) e em qualquer desafio maior que o conjunto de cartas acima.")]
        [SerializeField] private EducationalCardBank firstPhaseBank;
        [Tooltip("Memória das Conexões: pares de cartas diferentes com uma relação lógica, usados nas casas 6 a 10.")]
        [SerializeField] private ConnectionCardBank connectionBank;
        [Tooltip("Perguntas e Respostas: uma pergunta e a carta com a sua resposta, usadas nas casas 11 a 15.")]
        [SerializeField] private QuizCardBank quizBank;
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
        private MemoryCardKind[] kindOfSlot = Array.Empty<MemoryCardKind>();
        private readonly HashSet<int> revealedEmpty = new HashSet<int>();
        public MemorySession Session { get; private set; }
        public int MatchedPairs => Session == null ? 0 : Session.Cards.Count(card => card.IsMatched) / 2;
        public int PairCount => Session == null ? 0 : Session.Cards.Count / 2;
        public bool IsResolving => resolveRemaining > 0f || specialRemaining > 0f || IsShuffling || cards.Any(card => card != null && card.gameObject.activeSelf && card.IsAnimating);

        // ---- "Embaralhamento": highlight, curved slide with a small lift, settle (about 1.2 s in total). ----
        private const float ShufflePrepareSeconds = .3f, ShuffleMoveSeconds = .75f, ShuffleSettleSeconds = .18f;
        private enum ShuffleStage { None, Prepare, Move, Settle }
        private ShuffleStage shuffleStage;
        private float shuffleTime, shufflePrepare;
        private MemoryCardUI[] shuffleCards = Array.Empty<MemoryCardUI>();
        private Vector2[] shuffleFrom = Array.Empty<Vector2>(), shuffleTo = Array.Empty<Vector2>();
        private Transform[] shuffleSiblings = Array.Empty<Transform>();
        /// <summary>The shuffle animation is running (input stays blocked until it ends).</summary>
        public bool IsShuffling => shuffleStage != ShuffleStage.None;
        /// <summary>Cards that changed place in the last shuffle.</summary>
        public int LastShuffleCount { get; private set; }
        /// <summary>The shuffle animation ended and every card is at rest in its new slot.</summary>
        public event Action ShuffleFinished;
        /// <summary>Total cards shown (pairs, empty cards and the special card).</summary>
        public int SlotCount => sessionOfSlot.Length;
        /// <summary>Card counts of the running challenge.</summary>
        public ChallengeComposition Composition { get; private set; }
        /// <summary>Behaviour of the card at a grid slot (Normal for unused slots, which are never clickable).</summary>
        public MemoryCardKind KindOf(int slot) => slot >= 0 && slot < kindOfSlot.Length ? kindOfSlot[slot] : MemoryCardKind.Normal;
        /// <summary>Grid slots holding empty cards, in grid order.</summary>
        public IReadOnlyList<int> EmptySlots => Enumerable.Range(0, kindOfSlot.Length).Where(slot => kindOfSlot[slot] == MemoryCardKind.Empty).ToArray();
        public int RevealedEmptyCount => revealedEmpty.Count;
        public bool IsEmptyRevealed(int slot) => revealedEmpty.Contains(slot);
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
        /// <summary>
        /// An empty card was revealed (grid slot). It never moves a piece; the owner decides whether the attempt ends
        /// the turn (another player can play) or the player keeps trying (solo).
        /// </summary>
        public event Action<int> EmptyRevealed;
        /// <summary>A wrong pair was shown and is now face down again: the moment the turn may pass.</summary>
        public event Action MismatchHidden;
        /// <summary>"Memória das Conexões": a pair was found; carries the explanation to show.</summary>
        public event Action<ConnectionInsight> ConnectionFound;
        /// <summary>The running challenge matches different cards by their connection (houses 6-10).</summary>
        public bool IsConnectionChallenge { get; private set; }
        /// <summary>The connection bank of the second phase (null when the scene has none: phase 2 then keeps the card pool).</summary>
        public ConnectionCardBank ConnectionBank => connectionBank;
        /// <summary>Dark blue of the subject in the "Resposta correta!" title (the title itself is dark green).</summary>
        private const string QuizTopicInk = "1B3A6B";
        /// <summary>"Perguntas e Respostas": the first card of an attempt was revealed (its text can be shown larger).</summary>
        public event Action<CardData> QuizCardRevealed;
        /// <summary>The running challenge matches a question with its answer (houses 11-15).</summary>
        public bool IsQuizChallenge { get; private set; }
        /// <summary>The questions bank of the third phase (null when the scene has none: phase 3 then keeps its old cards).</summary>
        public QuizCardBank QuizBank => quizBank;
        /// <summary>The running challenge draws its identical pairs from the educational bank (houses 1-5).</summary>
        public bool IsEducationalChallenge { get; private set; }
        /// <summary>
        /// Images of the first phase, connections and questions are never dealt twice to the same player while their
        /// bank has unseen ones (the dealt pairs go to that player's own history).
        /// </summary>
        public bool TracksPairHistory => IsConnectionChallenge || IsQuizChallenge || IsEducationalChallenge;
        /// <summary>
        /// Pair ids of the running first-phase, connections or questions challenge, in deck order (empty for any other
        /// challenge): what enters the player's history. Empty, used and special cards are not pairs and never appear here.
        /// </summary>
        public IReadOnlyList<string> ConnectionPairIds
        {
            get
            {
                var ids = new List<string>();
                if (!TracksPairHistory || Session == null) return ids;
                foreach (CardModel card in Session.Cards)
                {
                    string association = card.Data.AssociationId;
                    string id = IsQuizChallenge ? QuizCardBank.PairIdOf(association)
                        : IsConnectionChallenge ? ConnectionCardBank.PairIdOf(association)
                        : EducationalCardBank.HistoryIdOf(association);
                    if (id != null && !ids.Contains(id)) ids.Add(id);
                }
                return ids;
            }
        }
        /// <summary>Pairs the last deal had to repeat because the bank ran out of pairs this player had not seen.</summary>
        public int RepeatedConnections { get; private set; }
        /// <summary>House the running challenge belongs to (where it was opened).</summary>
        public int House { get; private set; }
        /// <summary>Difficulty the running challenge was dealt in (saved with it, so a continue never resizes it).</summary>
        public GameDifficulty Difficulty { get; private set; } = ChallengePhases.DefaultDifficulty;

        /// <summary>
        /// Stops input without discarding anything (the turn is about to pass): the grid keeps its state so it can
        /// be captured and resumed later.
        /// </summary>
        public void Suspend()
        {
            StopShuffle();
            locked = true;
        }

        /// <summary>Turns a single waiting card face down again (no attempt recorded).</summary>
        public bool CancelPendingSelection() => Session != null && Session.TryCancelSelection();

        /// <summary>Presentation only: passes the visual theme to every card.</summary>
        public void SetTheme(GameplayTheme value)
        {
            theme = value;
            EnsureCapacity(ChallengePhases.MaxCards);
            foreach (MemoryCardUI card in cards) card.SetTheme(theme);
        }
        private void Awake() => EnsureCapacity(ChallengePhases.MaxCards);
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

        public void Begin(GameManager owner, int pairCount, int seed, bool solo, SpecialCardType special, int house)
            => Begin(owner, pairCount, seed, solo, special, house, owner != null ? owner.Difficulty : ChallengePhases.DefaultDifficulty);

        /// <summary>True when the challenge of this house uses the educational identical pairs (first phase).</summary>
        public bool UsesEducationalCards(int house) => house >= 1 && house <= BoardJourney.FirstPhaseLastHouse && firstPhaseBank != null;

        /// <summary>Distinct complete pairs (two cards per association) of the configured pool.</summary>
        public int PoolPairCount => cardPool == null ? 0 : CompletePoolPairs().Count;

        /// <summary>
        /// Educational identical pairs for houses 1-5, and for any challenge bigger than the configured pool (e.g.
        /// 11 pairs in "Difícil", phase 3): the pool is never padded with cards that have no partner.
        /// </summary>
        public bool UsesEducationalCards(int house, int pairCount)
            => firstPhaseBank != null && (UsesEducationalCards(house) || pairCount > PoolPairCount) && firstPhaseBank.CanBuild(pairCount, UsesEducationalCards(house));

        /// <summary>
        /// Houses 6-10 ("Memória das Conexões") draw connection pairs: two different cards linked by a relation. The
        /// difficulty still decides how many (4, 6 or 9 pairs, plus the 2 extra slots).
        /// </summary>
        public bool UsesConnectionCards(int house, int pairCount)
            => connectionBank != null && ChallengeMechanics.IsConnections(house) && connectionBank.CanBuild(pairCount);

        /// <summary>
        /// Houses 11-15 ("Perguntas e Respostas") draw question and answer cards; the difficulty still decides how many
        /// associations (plus the 2 extra slots).
        /// </summary>
        public bool UsesQuizCards(int house, int pairCount)
            => quizBank != null && ChallengeMechanics.IsQuiz(house) && quizBank.CanBuild(pairCount);

        /// <summary>
        /// Starts the active player's challenge. Solo only changes the wording, never the rules. The difficulty and
        /// the phase of the house decide the card counts (<see cref="ChallengePhases"/>): <paramref name="pairCount"/>
        /// pairs plus 2 extra cards (2 empty cards, or 1 empty card and the special card), e.g. 10, 14, 18, 20 or 24
        /// cards. Houses 1-5 draw identical pairs from the educational bank; houses 6-10 draw connection pairs (two
        /// different cards with a logical relation, "Memória das Conexões"); houses 11-15 draw question and answer
        /// cards ("Perguntas e Respostas"; without that bank they keep the configured card pool, or the educational bank
        /// when the pool is too small). Pairs are drawn at random without repeating one, and every card kind is shuffled
        /// over the whole grid.
        /// </summary>
        public void Begin(GameManager owner, int pairCount, int seed, bool solo, SpecialCardType special, int house, GameDifficulty difficulty)
            => Begin(owner, pairCount, seed, solo, special, house, difficulty, null);

        /// <summary>
        /// Same, for a player with a history of connections: a connections challenge (houses 6-10) never deals a pair
        /// of <paramref name="usedConnections"/> (pair ids, oldest first) while the bank has enough pairs the player has
        /// not seen. The caller records <see cref="ConnectionPairIds"/> in that history once the challenge is dealt.
        /// </summary>
        public void Begin(GameManager owner, int pairCount, int seed, bool solo, SpecialCardType special, int house, GameDifficulty difficulty,
            IReadOnlyList<string> usedConnections)
        {
            RepeatedConnections = 0;
            var random = new System.Random(seed);
            ChallengeComposition composition = ChallengeComposition.ForHouse(house, pairCount, special, difficulty);
            List<CardData> deck;
            var created = new List<CardData>();
            IMatchValidator validator = new MatchValidator();
            bool connections = UsesConnectionCards(house, pairCount);
            bool quiz = !connections && UsesQuizCards(house, pairCount);
            bool educational = false;
            if (connections)
            {
                // Different pairs every challenge, one card per side, matched by the bank's explicit connections.
                deck = connectionBank.BuildDeck(pairCount, random, usedConnections, out int repeated);
                RepeatedConnections = repeated;
                created.AddRange(deck);
                validator = connectionBank.CreateValidator();
            }
            else if (quiz)
            {
                // A question card and its answer card per association, never one this player has already been dealt.
                deck = quizBank.BuildDeck(pairCount, random, usedConnections, out int repeated);
                RepeatedConnections = repeated;
                created.AddRange(deck);
                validator = quizBank.CreateValidator();
            }
            else if (UsesEducationalCards(house, pairCount))
            {
                // Different images every challenge, never one this player has already been dealt while the bank has
                // unseen ones; two copies of each, matched by their shared association. Houses 1-5 draw from every
                // entry; another phase falling back on this bank (e.g. "Difícil" phase 3) keeps drawing only the
                // original illustrations, exactly as before.
                deck = firstPhaseBank.BuildDeck(pairCount, random, UsesEducationalCards(house), usedConnections, out int repeated);
                RepeatedConnections = repeated;
                created.AddRange(deck);
                educational = true;
            }
            else
            {
                if (cardPool == null || cardPool.Where(card => card != null).GroupBy(card => card.AssociationId).Any(group => group.Count() != 2))
                    throw new InvalidOperationException("Configure pares completos para o desafio de memória.");
                List<CardData[]> groups = CompletePoolPairs();
                if (pairCount < 1 || pairCount > groups.Count)
                    throw new InvalidOperationException($"O desafio pede {pairCount} pares, mas só há {groups.Count} pares completos configurados. Adicione pares ao conjunto de cartas ou ao banco educativo.");
                Shuffle(groups, random);
                deck = groups.Take(pairCount).SelectMany(pair => pair).ToList();
            }
            Shuffle(deck, random);
            var session = new MemorySession(deck, validator);
            Difficulty = difficulty;
            IsEducationalChallenge = educational;
            // Every kind is shuffled over the whole grid (the deck itself is shuffled too): extra cards can be
            // anywhere, never always last, and the special card never sits in a fixed slot.
            Install(owner, solo, house, composition, composition.BuildSlots(random), session, created, Array.Empty<int>(), false, connections, quiz);
            FeedbackChanged?.Invoke(connections ? ChallengeMechanics.ConnectionsIntro
                : quiz ? ChallengeMechanics.QuizIntro
                : solo ? "Vire duas cartas e procure os pares. Observe com atenção!"
                : "Acertou um par? Continue jogando! Errou? A vez passa para o próximo.");
        }

        /// <summary>
        /// Resumes a player's own unfinished challenge exactly as it was left: same cards in the same places, found
        /// pairs still found, used empty and special cards still shown (and never triggered again). Returns false,
        /// leaving the current challenge untouched, when the record is invalid or one of its cards no longer exists
        /// (the caller then deals a new challenge instead).
        /// </summary>
        public bool TryRestore(GameManager owner, SavedChallenge record, bool solo)
        {
            // The record keeps the difficulty it was dealt in; it must be the match's one (never resized).
            GameDifficulty difficulty = owner != null ? owner.Difficulty : ChallengePhases.DefaultDifficulty;
            if (!ChallengeRecords.IsValid(record, difficulty)) return false;
            int total = record.slots.Count;
            var kinds = new MemoryCardKind[total];
            var deck = new List<CardData>();
            var created = new List<CardData>();
            var usedExtras = new List<int>();
            var matchedSession = new List<int>();
            SpecialCardType special = SpecialCardType.None;
            bool specialUsed = false;
            for (int slot = 0; slot < total; slot++)
            {
                SavedChallengeSlot saved = record.slots[slot];
                ChallengeRecords.TryParseKind(saved.kind, out kinds[slot]);
                switch (kinds[slot])
                {
                    case MemoryCardKind.Normal:
                        if (!TryCreateCard(saved.card, created, out CardData card)) { ReleaseRuntimeCards(created); return false; }
                        if (saved.done) matchedSession.Add(deck.Count);
                        deck.Add(card);
                        break;
                    case MemoryCardKind.Special:
                        ChallengeRecords.TryParseSpecial(saved.special, out special);
                        specialUsed = saved.done;
                        if (saved.done) usedExtras.Add(slot);
                        break;
                    default:
                        if (saved.done) usedExtras.Add(slot);
                        break;
                }
            }
            // A connections or questions grid keeps its own rule (explicit table); any other grid matches by association.
            bool connections = connectionBank != null && deck.Count > 0 && deck.All(ConnectionCardBank.IsConnectionCard);
            bool quiz = quizBank != null && deck.Count > 0 && deck.All(QuizCardBank.IsQuizCard);
            if (!connections && deck.Any(ConnectionCardBank.IsConnectionCard)) { ReleaseRuntimeCards(created); return false; }
            if (!quiz && deck.Any(QuizCardBank.IsQuizCard)) { ReleaseRuntimeCards(created); return false; }
            MemorySession session;
            IMatchValidator rule = connections ? connectionBank.CreateValidator() : quiz ? quizBank.CreateValidator() : (IMatchValidator)new MatchValidator();
            try { session = new MemorySession(deck, rule); }
            catch (ArgumentException) { ReleaseRuntimeCards(created); return false; }
            // Found pairs: the matched cards must form complete pairs of the same association.
            foreach (var pair in matchedSession.GroupBy(index => deck[index].AssociationId))
            {
                int[] members = pair.ToArray();
                if (members.Length != 2 || !session.TryRestoreMatched(members[0], members[1])) { ReleaseRuntimeCards(created); return false; }
            }
            int empty = kinds.Count(kind => kind == MemoryCardKind.Empty);
            ChallengeComposition composition = ChallengeComposition.Create(record.pairs, empty + (special != SpecialCardType.None ? 1 : 0), special);
            Difficulty = difficulty;
            RepeatedConnections = 0;
            // A grid of educational copies ("abacaxi#1") keeps feeding its owner's history after a continue.
            IsEducationalChallenge = !connections && !quiz && deck.All(card => EducationalCardBank.IsRuntimeCardId(card.Id));
            Install(owner, solo, record.house, composition, kinds, session, created, usedExtras, specialUsed, connections, quiz);
            int left = PairCount - MatchedPairs;
            FeedbackChanged?.Invoke(MatchedPairs == 0 ? "Continue de onde parou! Procure os pares."
                : $"Continue de onde parou! {(left == 1 ? "Falta 1 par" : $"Faltam {left} pares")}.");
            return true;
        }

        /// <summary>The challenge as it is now (grid order, found pairs, used extra cards), owned by a player.</summary>
        public SavedChallenge Capture(string playerId)
        {
            if (Session == null) return null;
            var record = new SavedChallenge { player = playerId, house = House, pairs = PairCount, difficulty = GameDifficulties.ToSaved(Difficulty) };
            for (int slot = 0; slot < kindOfSlot.Length; slot++)
            {
                var saved = new SavedChallengeSlot { kind = kindOfSlot[slot].ToString() };
                switch (kindOfSlot[slot])
                {
                    case MemoryCardKind.Normal:
                        CardModel card = Session.Cards[sessionOfSlot[slot]];
                        saved.card = card.Data.Id;
                        saved.done = card.IsMatched;
                        break;
                    case MemoryCardKind.Special:
                        saved.special = SpecialType.ToString();
                        // Still in the short hold before its effect (e.g. paused and saved right then): not used yet,
                        // so it is hidden again on continue instead of being lost without effect.
                        saved.done = SpecialRevealed && specialRemaining <= 0f;
                        break;
                    default:
                        saved.done = revealedEmpty.Contains(slot);
                        break;
                }
                record.slots.Add(saved);
            }
            return record;
        }

        /// <summary>
        /// Connection and educational cards are rebuilt from their banks; other cards are the configured pool assets.
        /// Each source has its own id format, so a challenge saved before the connections existed (pool cards at
        /// houses 6-10) still resumes exactly as it was dealt.
        /// </summary>
        private bool TryCreateCard(string cardId, List<CardData> created, out CardData card)
        {
            card = null;
            if (connectionBank != null && connectionBank.TryCreateCard(cardId, out card)) { created.Add(card); return true; }
            if (quizBank != null && quizBank.TryCreateCard(cardId, out card)) { created.Add(card); return true; }
            if (firstPhaseBank != null && firstPhaseBank.TryCreateCard(cardId, out card)) { created.Add(card); return true; }
            card = cardPool != null ? cardPool.FirstOrDefault(item => item != null && item.Id == cardId) : null;
            return card != null;
        }

        /// <summary>Puts a dealt or resumed challenge on the grid; the previous one is released.</summary>
        private void Install(GameManager owner, bool solo, int house, ChallengeComposition composition, MemoryCardKind[] kinds,
            MemorySession session, List<CardData> created, IReadOnlyCollection<int> usedExtras, bool specialUsed, bool connections, bool quiz)
        {
            game = owner;
            this.solo = solo;
            IsConnectionChallenge = connections;
            IsQuizChallenge = quiz;
            // An interrupted shuffle never leaks into the next challenge (hierarchy and highlights restored).
            StopShuffle();
            if (Session != null) Session.PairResolved -= OnPair;
            var previousRuntime = new List<CardData>(runtimeCards);
            runtimeCards.Clear();
            runtimeCards.AddRange(created);
            Composition = composition;
            House = house;
            int total = kinds.Length;
            EnsureCapacity(total);
            Session = session;
            // The previous challenge's runtime cards are no longer referenced by any session.
            ReleaseRuntimeCards(previousRuntime);
            Session.PairResolved += OnPair;
            completionSent = false;
            locked = false;
            resolveRemaining = specialRemaining = 0f;
            SpecialType = composition.Special;
            SpecialRevealed = specialUsed;
            revealedEmpty.Clear();
            kindOfSlot = kinds;
            SpecialSlot = Array.IndexOf(kindOfSlot, MemoryCardKind.Special);
            sessionOfSlot = new int[total];
            slotOfSession = new int[session.Cards.Count];
            for (int slot = 0, next = 0; slot < total; slot++)
            {
                if (kindOfSlot[slot] != MemoryCardKind.Normal) { sessionOfSlot[slot] = -1; continue; }
                sessionOfSlot[slot] = next;
                slotOfSession[next] = slot;
                next++;
            }
            for (int i = 0; i < cards.Length; i++)
            {
                bool used = i < total;
                cards[i].gameObject.SetActive(used);
                if (!used) continue;
                switch (kindOfSlot[i])
                {
                    case MemoryCardKind.Special: cards[i].BindSpecial(SpecialType, i, owner); break;
                    case MemoryCardKind.Empty: cards[i].BindEmpty(i, owner); break;
                    default: cards[i].Bind(Session.Cards[sessionOfSlot[i]], i, owner); break;
                }
            }
            foreach (int slot in usedExtras)
            {
                if (kindOfSlot[slot] == MemoryCardKind.Empty) revealedEmpty.Add(slot);
                cards[slot].ShowRevealed();
            }
            ApplyLayout(total);
            PairProgress?.Invoke(MatchedPairs, PairCount, null);
        }

        /// <summary>Centred rows at a uniform scale; the authored card proportions are never distorted.</summary>
        private void ApplyLayout(int total)
        {
            Vector2 cell = grid != null ? grid.cellSize : ((RectTransform)cards[0].transform).sizeDelta;
            float spacing = grid != null ? grid.spacing.x : 20f;
            // Same area the challenge panel reserves for its grid: cards grow up to 120% with few cards and shrink
            // only as much as needed with many (never distorted).
            Layout = MemoryGridLayout.Compute(total, cell, spacing, ChallengePanelLayout.MaxGridArea,
                IsQuizChallenge ? ChallengePanelLayout.QuizMaxCardScale : ChallengePanelLayout.MaxCardScale);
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

        /// <summary>Pool associations with exactly two cards (the only ones that can be dealt).</summary>
        private List<CardData[]> CompletePoolPairs()
        {
            if (cardPool == null) return new List<CardData[]>();
            return cardPool.Where(card => card != null).GroupBy(card => card.AssociationId)
                .Select(group => group.ToArray()).Where(pair => pair.Length == 2).ToList();
        }

        private static void Shuffle<T>(IList<T> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); T item = list[i]; list[i] = list[j]; list[j] = item; }
        }

        /// <summary>Grid slot showing a given MemorySession card.</summary>
        public int SlotOf(int sessionIndex) => sessionIndex >= 0 && sessionIndex < slotOfSession.Length ? slotOfSession[sessionIndex] : -1;
        /// <summary>MemorySession card shown at a grid slot, -1 for an empty/special card or an unused slot.</summary>
        public int SessionIndexOf(int slot) => slot >= 0 && slot < sessionOfSlot.Length ? sessionOfSlot[slot] : -1;

        private bool CanInteract => isActiveAndEnabled && game != null && game.IsPlaying && Session != null
            && !completionSent && !locked && !IsResolving;

        /// <summary>
        /// Selects the card at a grid slot by its kind: pairs go to MemorySession, the special card to its own event,
        /// and an empty card is simply revealed.
        /// </summary>
        public bool TrySelect(int slot)
        {
            if (!CanInteract || slot < 0 || slot >= sessionOfSlot.Length) return false;
            switch (kindOfSlot[slot])
            {
                case MemoryCardKind.Special: return TryRevealSpecial();
                case MemoryCardKind.Empty: return TryRevealEmpty(slot);
                default:
                    if (!Session.TrySelect(sessionOfSlot[slot])) return false;
                    MemoraAudio.Play(Sfx.CardFlip);
                    // Reading aid ("Perguntas e Respostas"): the first card of an attempt, now face up, can be read larger
                    // in the panel. Only that revealed card's own text: nothing hidden, no hint, no effect on the rules
                    // (the second card is picked as always; its result replaces the reading strip).
                    if (IsQuizChallenge && Session.HasPendingSelection) QuizCardRevealed?.Invoke(Session.Cards[sessionOfSlot[slot]].Data);
                    return true;
            }
        }

        /// <summary>
        /// Reveals an empty card once. It is not an attempt: no pair, no mismatch, no effect, no lock. A normal card
        /// already face up stays selected, so the player simply goes on looking for its partner; two empty cards
        /// never match each other because neither one ever reaches MemorySession. The card stays face up (and not
        /// clickable) for the rest of the challenge.
        /// </summary>
        private bool TryRevealEmpty(int slot)
        {
            if (revealedEmpty.Contains(slot) || !cards[slot].RevealExtra()) return false;
            revealedEmpty.Add(slot);
            MemoraAudio.Play(Sfx.CardFlip);
            // A soft "poof" once its empty face shows.
            MemoraAudio.Play(Sfx.EmptyCard, 0f, 1f, cards[slot].FlipSeconds * .6f);
            FeedbackChanged?.Invoke(EmptyCardFeedback);
            EmptyRevealed?.Invoke(slot);
            return true;
        }

        /// <summary>
        /// Reveals the special card once. A normal card already face up stays selected (the special card is not an
        /// attempt), so the player simply picks its partner after the effect.
        /// </summary>
        private bool TryRevealSpecial()
        {
            if (SpecialSlot < 0 || SpecialRevealed || !cards[SpecialSlot].RevealExtra()) return false;
            SpecialRevealed = true;
            locked = true;
            specialRemaining = cards[SpecialSlot].FlipSeconds + SpecialRevealHold;
            MemoraAudio.Play(Sfx.CardFlip);
            // A magic shimmer as the special face appears.
            MemoraAudio.Play(Sfx.SpecialReveal, 0f, 1f, cards[SpecialSlot].FlipSeconds * .5f);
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
            StopShuffle();
            locked = true;
            completionSent = true;
            resolveRemaining = specialRemaining = 0f;
        }

        /// <summary>
        /// "Embaralhamento": rearranges the cards still in play while the challenge stays locked (call it after the
        /// special card was activated). Taking part: unmatched normal cards, hidden empty cards and a hidden special
        /// card. Staying put: found pairs, revealed empty cards and the revealed special card. A single card waiting
        /// for its partner is turned face down first, so no comparison ever waits on a card that moved.
        /// The new slots are committed at once (the grid is always consistent, even if the animation is cut short);
        /// the animation only shows the cards travelling there. Returns false when nothing can be shuffled.
        /// </summary>
        public bool BeginShuffle(int seed)
        {
            if (Session == null || completionSent || IsShuffling) return false;
            Session.TryCancelSelection();
            List<int> eligible = Enumerable.Range(0, kindOfSlot.Length).Where(CanShuffle).ToList();
            LastShuffleCount = 0;
            if (eligible.Count < 2) { ShuffleFinished?.Invoke(); return false; }
            int[] target = CardShuffle.Plan(eligible.Select(Signature).ToList(), new System.Random(seed));

            // Hierarchy order of every child, so the reading order can be restored after the moving cards were lifted.
            Transform parent = cards[0].transform.parent;
            shuffleSiblings = Enumerable.Range(0, parent.childCount).Select(parent.GetChild).ToArray();
            var siblingOfSlot = new int[kindOfSlot.Length];
            for (int slot = 0; slot < siblingOfSlot.Length; slot++) siblingOfSlot[slot] = cards[slot].transform.GetSiblingIndex();

            var oldKind = (MemoryCardKind[])kindOfSlot.Clone();
            var oldSession = (int[])sessionOfSlot.Clone();
            var oldCards = (MemoryCardUI[])cards.Clone();
            shuffleCards = new MemoryCardUI[eligible.Count];
            shuffleFrom = new Vector2[eligible.Count];
            shuffleTo = new Vector2[eligible.Count];
            for (int i = 0; i < eligible.Count; i++)
            {
                int from = eligible[i], to = eligible[target[i]];
                kindOfSlot[to] = oldKind[from];
                sessionOfSlot[to] = oldSession[from];
                if (oldSession[from] >= 0) slotOfSession[oldSession[from]] = to;
                cards[to] = oldCards[from];
                cards[to].SetIndex(to);
                shuffleCards[i] = oldCards[from];
                shuffleFrom[i] = Layout.Position(from);
                shuffleTo[i] = Layout.Position(to);
                if (from != to) LastShuffleCount++;
            }
            SpecialSlot = Array.IndexOf(kindOfSlot, MemoryCardKind.Special);
            // Each slot keeps its place in the hierarchy; only the card occupying it changed.
            foreach (int slot in Enumerable.Range(0, siblingOfSlot.Length)) shuffleSiblings[siblingOfSlot[slot]] = cards[slot].transform;

            // The waiting card (if any) finishes flipping face down during the highlight, before anything moves.
            shufflePrepare = Mathf.Max(ShufflePrepareSeconds, cards[0].FlipSeconds + .05f);
            shuffleTime = 0f;
            shuffleStage = ShuffleStage.Prepare;
            return true;
        }

        private bool CanShuffle(int slot)
        {
            switch (kindOfSlot[slot])
            {
                case MemoryCardKind.Empty: return !revealedEmpty.Contains(slot);
                case MemoryCardKind.Special: return slot == SpecialSlot && !SpecialRevealed;
                default: return sessionOfSlot[slot] >= 0 && !Session.Cards[sessionOfSlot[slot]].IsMatched;
            }
        }

        /// <summary>What a card shows once revealed: two copies of one pair look alike, so do two empty cards.</summary>
        private string Signature(int slot)
        {
            switch (kindOfSlot[slot])
            {
                case MemoryCardKind.Empty: return "empty";
                case MemoryCardKind.Special: return "special:" + SpecialType;
                default: return "pair:" + Session.Cards[sessionOfSlot[slot]].Data.AssociationId;
            }
        }

        private void StepShuffle(float dt)
        {
            shuffleTime += dt;
            float scale = Layout.Scale;
            switch (shuffleStage)
            {
                case ShuffleStage.Prepare:
                {
                    // The cards taking part light up and swell a little.
                    float t = Mathf.Clamp01(shuffleTime / shufflePrepare);
                    foreach (MemoryCardUI card in shuffleCards)
                    {
                        card.SetShuffleGlow(t);
                        card.transform.localScale = Vector3.one * scale * (1f + .05f * UIMotion.EaseOutCubic(t));
                    }
                    if (t < 1f) return;
                    // Moving cards travel above the ones that stay.
                    foreach (MemoryCardUI card in shuffleCards) card.transform.SetAsLastSibling();
                    MemoraAudio.Play(Sfx.Shuffle);
                    NextShuffleStage(ShuffleStage.Move);
                    return;
                }
                case ShuffleStage.Move:
                {
                    float t = Mathf.Clamp01(shuffleTime / ShuffleMoveSeconds);
                    float eased = UIMotion.EaseInOutSine(t);
                    float lift = Mathf.Sin(t * Mathf.PI);
                    for (int i = 0; i < shuffleCards.Length; i++)
                    {
                        Vector2 from = shuffleFrom[i], to = shuffleTo[i], path = to - from;
                        // A gentle curve, alternating sides so the cards do not all bend the same way.
                        Vector2 side = path.sqrMagnitude > .01f ? new Vector2(-path.y, path.x).normalized : Vector2.zero;
                        float bend = Mathf.Min(70f * scale, path.magnitude * .28f) * (i % 2 == 0 ? 1f : -1f);
                        var rect = (RectTransform)shuffleCards[i].transform;
                        rect.anchoredPosition = Vector2.LerpUnclamped(from, to, eased) + side * bend * lift;
                        rect.localScale = Vector3.one * scale * (1.05f + .07f * lift);
                    }
                    if (t >= 1f) NextShuffleStage(ShuffleStage.Settle);
                    return;
                }
                case ShuffleStage.Settle:
                {
                    // Landing: back to the normal size while the highlight fades.
                    float t = Mathf.Clamp01(shuffleTime / ShuffleSettleSeconds);
                    foreach (MemoryCardUI card in shuffleCards)
                    {
                        card.SetShuffleGlow(1f - t);
                        card.transform.localScale = Vector3.one * scale * Mathf.Lerp(1.05f, 1f, UIMotion.EaseOutCubic(t));
                    }
                    if (t < 1f) return;
                    StopShuffle();
                    ShuffleFinished?.Invoke();
                    return;
                }
            }
        }

        private void NextShuffleStage(ShuffleStage stage)
        {
            shuffleStage = stage;
            shuffleTime = 0f;
        }

        /// <summary>Ends the shuffle animation at once: every card exactly in its slot, normal size, hierarchy restored.</summary>
        private void StopShuffle()
        {
            if (shuffleStage == ShuffleStage.None) return;
            shuffleStage = ShuffleStage.None;
            for (int i = 0; i < shuffleCards.Length; i++)
            {
                if (shuffleCards[i] == null) continue;
                var rect = (RectTransform)shuffleCards[i].transform;
                rect.anchoredPosition = shuffleTo[i];
                rect.localScale = new Vector3(Layout.Scale, Layout.Scale, 1f);
                shuffleCards[i].SetShuffleGlow(0f);
            }
            for (int i = 0; i < shuffleSiblings.Length; i++)
                if (shuffleSiblings[i] != null) shuffleSiblings[i].SetSiblingIndex(i);
            shuffleCards = Array.Empty<MemoryCardUI>();
            shuffleSiblings = Array.Empty<Transform>();
        }

        private void OnPair(MatchResolvedEvent result)
        {
            resolveRemaining = result.IsMatch ? .55f : 1.15f;
            ConnectionCardBank.Pair pair = null;
            bool connection = result.IsMatch && IsConnectionChallenge && connectionBank != null
                && connectionBank.TryGetPair(result.Second.Data.AssociationId, out pair);
            // After the last connection the panel stays open a little longer (every card is found, nothing can be
            // clicked), so its explanation is read before the piece moves. Only the timing changes, never the rules.
            if (connection && Session.IsCompleted) resolveRemaining = ConnectionInsight.FinalReadSeconds(pair.explanation);
            QuizCardBank.Pair question = null;
            bool answered = result.IsMatch && IsQuizChallenge && quizBank != null && quizBank.TryGetPair(result.Second.Data.AssociationId, out question);
            if (answered && Session.IsCompleted) resolveRemaining = ConnectionInsight.FinalReadSeconds(question.topic + " " + question.answer);
            if (!result.IsMatch)
                for (int i = 0; i < Session.Cards.Count; i++)
                {
                    int slot = SlotOf(i);
                    if (Session.Cards[i].IsFaceUp && !Session.Cards[i].IsMatched && slot >= 0 && slot < cards.Length) cards[slot].PlayMismatch();
                }
            PlayPairSound(result.IsMatch);
            PairProgress?.Invoke(MatchedPairs, Session.Cards.Count / 2, result.IsMatch);
            if (IsConnectionChallenge)
            {
                // A wrong attempt is "not a pair in this challenge", never a wrong idea: other links can make sense too.
                FeedbackChanged?.Invoke(result.IsMatch
                    ? solo ? "Muito bem! Você encontrou uma conexão!" : "Muito bem! Encontrou uma conexão, continue jogando!"
                    : solo ? "Essas duas não formam um par neste desafio. Tente outra combinação!"
                    : "Essas duas não formam um par neste desafio. Lembrem onde elas estão!");
                if (connection) ConnectionFound?.Invoke(new ConnectionInsight(pair.id, pair.Title, pair.explanation, pair.relation, Session.IsCompleted));
                return;
            }
            if (IsQuizChallenge)
            {
                // Two questions, two answers or an answer of another question: "not the answer", never a scolding.
                FeedbackChanged?.Invoke(result.IsMatch
                    ? solo ? "Muito bem! Você encontrou a resposta!" : "Muito bem! Encontrou a resposta, continue jogando!"
                    : solo ? "Essa carta não responde a essa pergunta. Tente outra!"
                    : "Essa carta não responde a essa pergunta. Lembrem onde elas estão!");
                // The strip confirms it ("Resposta correta!"), names the subject in a few words and shows the answer; the
                // full question stays on its card, revealed next to it (the bank's question text is never changed).
                if (answered)
                {
                    string title = ChallengeMechanics.QuizFoundTitle;
                    // (The title font has no "·": a light green bar separates the confirmation from the subject.)
                    if (!string.IsNullOrWhiteSpace(question.topic)) title += "  <color=#5CB276>|</color>  <color=#" + QuizTopicInk + ">" + question.topic + "</color>";
                    string answer = "<b>" + QuizCardBank.ForDisplay(question.answer) + "</b>";
                    ConnectionFound?.Invoke(new ConnectionInsight(question.id, title, answer, ChallengeMechanics.QuizTitle, Session.IsCompleted, answer));
                }
                return;
            }
            FeedbackChanged?.Invoke(result.IsMatch
                ? solo ? "Muito bem! Você encontrou um par!" : "Muito bem! Acertou, continue jogando!"
                : solo ? "Quase! Guarde onde estão essas cartas e tente de novo." : "Quase! Lembrem juntos onde estão essas cartas.");
        }
        /// <summary>
        /// Heard as the second card shows its face: a bright two-note chime that climbs the scale with each pair found
        /// in this challenge, or a soft "almost" (two gentle notes going down, never a buzzer).
        /// </summary>
        private void PlayPairSound(bool match)
        {
            float delay = (cards.Length > 0 && cards[0] != null ? cards[0].FlipSeconds : .25f) * .6f;
            if (match) MemoraAudio.Play(Sfx.PairFound, SoundSynth.MajorDegree(Mathf.Clamp(MatchedPairs - 1, 0, 7)), 1f, delay);
            else MemoraAudio.Play(Sfx.PairMissed, 0f, 1f, delay + .1f);
        }

        private void Update()
        {
            if (game == null || !game.IsPlaying || Session == null || completionSent) return;
            float dt = Time.unscaledDeltaTime;
            // Frozen with everything else while paused (this Update returns early when not playing).
            if (IsShuffling) StepShuffle(dt);
            if (specialRemaining > 0f)
            {
                specialRemaining = Mathf.Max(0f, specialRemaining - dt);
                if (specialRemaining <= 0f) SpecialRevealedEvent?.Invoke(SpecialType);
            }
            if (resolveRemaining <= 0f) return;
            resolveRemaining = Mathf.Max(0f, resolveRemaining - dt);
            if (resolveRemaining > 0f) return;
            if (Session.HasPendingMismatch && Session.TryHideMismatch())
            {
                MemoraAudio.Play(Sfx.CardFlipBack);
                MismatchHidden?.Invoke();
                return;
            }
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
