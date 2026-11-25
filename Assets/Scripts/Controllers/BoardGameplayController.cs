using System.Collections;
using Memora.Audio;
using Memora.Core;
using Memora.Gameplay;
using Memora.Models;
using Memora.UI;
using UnityEngine;

namespace Memora.Controllers
{
    /// <summary>
    /// Scene flow with the classic memory-game turns. The active player plays their own challenge: a pair found keeps
    /// the turn; a wrong pair (or an empty card) passes it to the next player who has not arrived, once the cards are
    /// face down again; completing every pair moves only their piece one house (committed after the animation) and
    /// they keep playing at the new house. Each player's unfinished challenge is kept as it was and resumed when their
    /// turn comes back, also after save and continue. Solo is the same flow with nobody to pass the turn to.
    /// </summary>
    public sealed class BoardGameplayController : MonoBehaviour, IMenuScreen
    {
        private const float FirstRoundDelay = 1f;
        private const float NextRoundDelay = .25f;
        private const float TurnBannerSeconds = 1.6f;
        /// <summary>Short "Quase! Agora é a vez de..." beat between two players.</summary>
        private const float PassTurnBannerSeconds = 1.35f;
        /// <summary>Time to read "Nada por aqui!" before an empty card hands the turn over.</summary>
        private const float EmptyCardReadSeconds = .7f;
        /// <summary>How long a player's arrival card stays up (it can be closed earlier with "Continuar").</summary>
        private const float ArrivalCardSeconds = 3.2f;
        /// <summary>Time to read a special card's message before its effect plays out.</summary>
        private const float SpecialMessageSeconds = 1.9f;
        /// <summary>Shorter beat before a shuffle: the cards themselves show what is happening.</summary>
        private const float ShuffleMessageSeconds = .6f;
        [SerializeField] private BoardPathView boardView;
        [SerializeField] private MemoryChallenge challenge;
        [SerializeField] private GameplayUI ui;
        private MenuSession session;
        private bool transitioning;
        /// <summary>Player whose challenge is on the grid and still open (null once it is completed or discarded).</summary>
        private PlayerData challengeOwner;
        public BoardPathView BoardView => boardView;
        public MemoryChallenge Challenge => challenge;
        public GameplayUI UI => ui;
        public bool IsTransitioning => transitioning;
        /// <summary>The window is in focus and the app is not suspended (no time is counted otherwise).</summary>
        private bool appActive = true;

        // ---------- Individual play time ----------

        /// <summary>
        /// The active player is really playing right now: their own challenge is open on screen and accepts cards
        /// (choosing, solving, reading the question or the explanation, thinking). False during another player's
        /// turn, the pause menu and the withdrawal confirmation, a banner or arrival card, a special card or a
        /// shuffle, a piece walking, a scene load, the final screen, or with the window out of focus / suspended.
        /// </summary>
        public bool IsCountingTime
            => session != null && appActive && session.Game.IsPlaying && !session.Loader.IsLoading
                && challengeOwner != null && session.Game.Turns.ActivePlayer != null && challengeOwner.Id == session.Game.Turns.ActivePlayer.Id
                && !transitioning && ui.ChallengeVisible && !ui.PauseVisible && !ui.WithdrawConfirmVisible && !ui.CompletionVisible
                && !ui.TurnBannerVisible && !ui.ArrivalVisible && !challenge.IsLocked && !challenge.IsShuffling && !boardView.IsMoving;

        /// <summary>
        /// One step of the active player's own time per frame, from Unity's real (unscaled, monotonic) frame time,
        /// clamped by the tracker so a long frame (a hitch, a resumed app) never adds a jump.
        /// </summary>
        private void Update()
        {
            if (IsCountingTime) session.Game.AccumulateActiveTime(Time.unscaledDeltaTime);
        }

        /// <summary>The window lost (or got back) the focus: no time is counted while it is out of focus.</summary>
        private void OnApplicationFocus(bool focus) => appActive = focus;

        /// <summary>
        /// Suspended (mobile background, minimised): nothing is counted, and an ordinary moment of play (no transition
        /// under way) is saved, so the time played so far is kept even if the app is closed from the background.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            appActive = !paused;
            if (paused) SaveIfSteady();
        }

        private void OnApplicationQuit() => SaveIfSteady();

        /// <summary>Saves only in the same steady state a found pair is saved in (never in the middle of a transition).</summary>
        private void SaveIfSteady()
        {
            if (session == null || transitioning || challengeOwner == null) return;
            if (!session.Game.IsPlaying && session.Game.StateMachine.CurrentState != GameState.Paused) return;
            SaveProgress();
        }

        private void OnEnable()
        {
            if (ui == null || challenge == null) return;
            ui.PauseRequested += Pause;
            ui.ResumeRequested += Resume;
            ui.ReturnRequested += ReturnToMenu;
            ui.PlayAgainRequested += PlayAgain;
            ui.WithdrawRequested += OnWithdrawRequested;
            ui.WithdrawConfirmed += OnWithdrawConfirmed;
            challenge.Completed += OnChallengeCompleted;
            challenge.FeedbackChanged += ui.SetChallengeFeedback;
            challenge.PairProgress += ui.SetPairProgress;
            challenge.PairProgress += OnPairProgress;
            challenge.SpecialRevealedEvent += OnSpecialRevealed;
            challenge.MismatchHidden += OnMismatchHidden;
            challenge.EmptyRevealed += OnEmptyRevealed;
            // "Memória das Conexões": the explanation of each connection found (presentation only, no rule involved).
            challenge.ConnectionFound += ui.ShowConnectionInsight;
            // "Perguntas e Respostas": reading aid for the revealed card (presentation only).
            challenge.QuizCardRevealed += ui.ShowQuizReading;
        }
        private void OnDisable()
        {
            StopAllCoroutines();
            if (ui == null || challenge == null) return;
            ui.PauseRequested -= Pause;
            ui.ResumeRequested -= Resume;
            ui.ReturnRequested -= ReturnToMenu;
            ui.PlayAgainRequested -= PlayAgain;
            ui.WithdrawRequested -= OnWithdrawRequested;
            ui.WithdrawConfirmed -= OnWithdrawConfirmed;
            challenge.Completed -= OnChallengeCompleted;
            challenge.FeedbackChanged -= ui.SetChallengeFeedback;
            challenge.PairProgress -= ui.SetPairProgress;
            challenge.PairProgress -= OnPairProgress;
            challenge.SpecialRevealedEvent -= OnSpecialRevealed;
            challenge.MismatchHidden -= OnMismatchHidden;
            challenge.EmptyRevealed -= OnEmptyRevealed;
            challenge.ConnectionFound -= ui.ShowConnectionInsight;
            challenge.QuizCardRevealed -= ui.ShowQuizReading;
        }
        public void Initialize(MenuSession source)
        {
            session = source;
            GameManager game = source.Game;
            boardView.SetTheme(ui.Theme);
            challenge.SetTheme(ui.Theme);
            // Before playing: the connection bank must let every player cross houses 6-10 without seeing a pair twice.
            ConnectionCardBank connections = challenge.ConnectionBank;
            if (connections != null && !connections.CoversPhase(game.Difficulty))
                Debug.LogWarning($"Memória das Conexões: o banco tem {connections.PlayableCount} pares válidos, mas a dificuldade " +
                    $"{GameDifficulties.Label(game.Difficulty)} usa {ConnectionCardBank.PairsNeededForPhase(game.Difficulty)} por jogador nas casas 6 a 10.");
            QuizCardBank questions = challenge.QuizBank;
            if (questions != null && !questions.CoversPhase(game.Difficulty))
                Debug.LogWarning($"Perguntas e Respostas: o banco tem {questions.PlayableCount} associações válidas, mas a dificuldade " +
                    $"{GameDifficulties.Label(game.Difficulty)} usa {QuizCardBank.PairsNeededForPhase(game.Difficulty)} por jogador nas casas 11 a 15.");
            boardView.Initialize(game.Players.Players, game.Journey.Houses);
            // Pieces of players who withdrew (a continued match) stay faded on their houses.
            boardView.SetWithdrawnPieces(game.WithdrawnIds);
            PlaceLogicalPieces();
            RefreshTurnVisuals();
            if (game.Journey.IsFinished)
            {
                game.StateMachine.TryTransitionTo(GameState.Finished);
                boardView.SetActivePiece(null);
                ui.SetRoundStatus(game.Turns.IsSolo ? "Chegou ao fim!" : "Todos chegaram!");
                ShowFinalResults();
            }
            else
            {
                ui.SetRoundStatus("Preparando o desafio...");
                ui.SetBoardHint(game.Turns.IsSolo ? "Seu desafio está pronto! Cada desafio leva sua peça uma casa adiante."
                    : "Cada um joga na sua vez. A equipe pode ajudar, e todos chegam juntos ao fim!");
                StartCoroutine(OpenNextRound(FirstRoundDelay));
            }
        }
        private IEnumerator WaitWhilePlaying(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                if (session.Game.IsPlaying) elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            while (!session.Game.IsPlaying) yield return null;
        }
        /// <summary>Real-time wait that also runs after the match finished (state Finished, not Playing).</summary>
        private static IEnumerator WaitWhilePlayingOrFinished(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }
        private IEnumerator OpenNextRound(float delay)
        {
            transitioning = true;
            yield return WaitWhilePlaying(delay);
            GameManager game = session.Game;
            PlayerData player = game.Turns.ActivePlayer;
            // The player's own unfinished challenge, if any, comes back exactly as it was left.
            SavedChallenge saved = null;
            bool resume = player != null && game.TryGetChallengeState(player.Id, out saved);
            // Only one challenge at a time, always owned by the active player.
            if (!game.Turns.TryBeginChallenge(resume ? saved.house : 0)) { transitioning = false; yield break; }
            challengeOwner = player;
            RefreshTurnVisuals();
            ui.HideTurnBanner();
            ui.SetRoundStatus("Desafio em andamento");
            ui.ShowChallenge(game);
            bool restored = resume && challenge.TryRestore(game, saved, game.Turns.IsSolo);
            if (!restored)
            {
                // A record that can no longer be rebuilt (e.g. a card removed from the game) gives way to a new deal.
                if (resume) game.ClearChallengeState(player.Id);
                // The player's own special card (if still unused) hides among the pairs; it is consumed only when
                // revealed. The match's difficulty and the player's own house decide the card count (never a phase
                // shared by the team); houses 1-5 use the educational identical pairs.
                // In every phase: never an image, connection or question this player has already been dealt (their own
                // history only; another player may get the same cards).
                challenge.Begin(game, game.Turns.ChallengePairCount, Random.Range(0, int.MaxValue), game.Turns.IsSolo, game.PendingSpecialCard,
                    game.Turns.ChallengeHouse, game.Difficulty, game.ConnectionHistoryOf(player.Id));
                if (challenge.RepeatedConnections > 0)
                    Debug.LogWarning($"{(challenge.IsQuizChallenge ? ChallengeMechanics.QuizTitle : challenge.IsConnectionChallenge ? ChallengeMechanics.ConnectionsTitle : "Cartas educativas")}: " +
                        $"{player.DisplayName} já recebeu todos os pares disponíveis; {challenge.RepeatedConnections} par(es) " +
                        "vistos há mais tempo voltaram neste desafio. Cadastre mais pares no banco para evitar repetições.");
            }
            // A connection pair counts as used from the moment it enters a challenge, found or not (a challenge resumed
            // from an older save is added too). The deal is saved at once, so leaving the game never undoes it.
            // Same for the images of houses 1-5 and the questions of "Perguntas e Respostas": each player's own
            // history, never a team list.
            if (challenge.TracksPairHistory && game.RecordConnections(player.Id, challenge.ConnectionPairIds) > 0) SaveProgressAfterDeal();
            ui.SetBoardHint(game.Turns.IsSolo ? (restored ? "Continue o seu desafio!" : "Seu desafio está pronto!")
                : restored ? $"{player.DisplayName}, continue de onde parou! Acertou, continua jogando."
                : $"Vez de {player.DisplayName}. Acertou, continua jogando!");
            ui.FitChallenge(challenge.GridSize, challenge.IsConnectionChallenge || challenge.IsQuizChallenge);
            // The cards are dealt on the table.
            MemoraAudio.Play(Sfx.CardDeal, 0f, 1f, .08f);
            // Kept at once, so this exact grid is what the player finds after the turn comes back or a continue.
            StoreActiveChallenge();
            transitioning = false;
        }

        /// <summary>A connections challenge was dealt: its grid and the player's updated history are written together.</summary>
        private void SaveProgressAfterDeal()
        {
            StoreActiveChallenge();
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
        }

        /// <summary>Keeps the open challenge of its owner (grid, found pairs, used extra cards) in the match state.</summary>
        private void StoreActiveChallenge()
        {
            if (session == null || challengeOwner == null || challenge.Session == null) return;
            session.Game.StoreChallengeState(challenge.Capture(challengeOwner.Id));
        }

        /// <summary>Stores the open challenge, then writes the checkpoint.</summary>
        private void SaveProgress()
        {
            StoreActiveChallenge();
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
        }

        /// <summary>Every pair found is saved right away (the last one is saved by the completion itself).</summary>
        private void OnPairProgress(int found, int total, bool? match)
        {
            if (match == true && found < total && session != null && !transitioning && challengeOwner != null) SaveProgress();
        }

        /// <summary>
        /// A wrong pair is face down again: with another player able to play, the turn passes (the found pairs stay);
        /// alone (solo, or everyone else arrived) the player simply tries again.
        /// </summary>
        private void OnMismatchHidden()
        {
            if (transitioning || session == null || !session.Game.IsPlaying || challenge.IsLocked || challengeOwner == null) return;
            if (!session.Game.Turns.CanPassTurn) return;
            StartCoroutine(PassTurnAfterAttempt(false));
        }

        /// <summary>
        /// An empty card ends the attempt at once, like a wrong pair but with a single card: no pair, no movement, and
        /// the turn passes to the next player who has not arrived. The end of the turn is committed in this same call
        /// (as special cards do): input stops, the challenge is stored with the empty card used and the pairs found,
        /// the turn passes and the match is saved. Only the presentation comes afterwards, so pausing and leaving while
        /// "Nada por aqui!" is shown can neither give the turn back nor make the card act again. With nobody to pass
        /// the turn to (solo, or everyone else arrived) the player just reads the message and keeps trying.
        /// </summary>
        private void OnEmptyRevealed(int slot)
        {
            if (transitioning || session == null || challengeOwner == null) return;
            GameManager game = session.Game;
            if (!game.IsPlaying || !game.Turns.CanPassTurn) return;
            transitioning = true;
            challenge.Suspend();
            PlayerData owner = challengeOwner;
            StoreActiveChallenge();
            challengeOwner = null;
            if (!game.TryEndTurn())
            {
                // Should not happen (the challenge is open and someone else can play): keep playing as before.
                challengeOwner = owner;
                transitioning = false;
                challenge.ResumeAfterSpecial();
                return;
            }
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
            ui.SetChallengeFeedback($"Nada por aqui! Agora é a vez de {game.Turns.ActivePlayer.DisplayName}.");
            StartCoroutine(PassTurnAfterAttempt(true));
        }

        /// <summary>
        /// Ends the active turn without any advance. Input stops at once; the challenge is stored exactly as it is
        /// (a single waiting card is turned back first) and the next player's own challenge opens after a short
        /// "Quase! Agora é a vez de ..." banner with their character. For an empty card the turn was already
        /// committed and saved by <see cref="OnEmptyRevealed"/>; only the presentation remains.
        /// </summary>
        private IEnumerator PassTurnAfterAttempt(bool emptyCard)
        {
            transitioning = true;
            challenge.Suspend();
            GameManager game = session.Game;
            if (emptyCard)
            {
                // Let the empty card finish flipping and be read; a normal card waiting for its pair goes face down
                // before the grid is put away (the stored record never keeps a card waiting for its partner).
                while (challenge.IsResolving) yield return null;
                yield return WaitWhilePlaying(EmptyCardReadSeconds);
                if (challenge.CancelPendingSelection())
                    while (challenge.IsResolving) yield return null;
            }
            else
            {
                StoreActiveChallenge();
                challengeOwner = null;
                if (!game.TryEndTurn()) { transitioning = false; yield break; }
                if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
            }
            PlayerData next = game.Turns.ActivePlayer;
            ui.HideChallenge();
            RefreshTurnVisuals();
            ui.SetRoundStatus("Sua vez está chegando!");
            ui.SetBoardHint($"Agora é a vez de {next.DisplayName}!");
            ui.ShowTurnBanner(emptyCard ? "Nada por aqui!" : "Quase!", $"Agora é a vez de {next.DisplayName}!", next);
            yield return WaitWhilePlaying(PassTurnBannerSeconds);
            ui.HideTurnBanner();
            yield return OpenNextRound(NextRoundDelay);
        }

        /// <summary>
        /// The special card finished flipping. The effect is committed and the card consumed in one call, then saved
        /// at once, so leaving the game cannot replay it. The challenge stays locked until the effect is shown.
        /// </summary>
        private void OnSpecialRevealed(SpecialCardType shown)
        {
            if (session == null) return;
            GameManager game = session.Game;
            if (transitioning || !game.TryActivateSpecialCard(out SpecialCardOutcome outcome))
            {
                // Nothing to apply (should not happen): the card simply stays revealed and the challenge goes on.
                challenge.ResumeAfterSpecial("Continue procurando os pares!");
                return;
            }
            transitioning = true;
            // "Passar a vez" keeps the challenge for the player's next turn, like the effects that let them go on;
            // "Volte uma casa" (or an arrival) ends it, and the rules already dropped it.
            if (outcome.Type == SpecialCardType.SkipTurn || !outcome.EndsChallenge) StoreActiveChallenge();
            if (outcome.EndsChallenge) challengeOwner = null;
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
            StartCoroutine(ResolveSpecial(outcome));
        }

        private IEnumerator ResolveSpecial(SpecialCardOutcome outcome)
        {
            GameManager game = session.Game;
            PlayerData mover = game.Players.Players[outcome.PlayerIndex];
            PlayerData next = game.Players.Players[outcome.NextPlayerIndex];
            bool solo = game.Turns.IsSolo;
            // A challenge ended by the card takes no more clicks from here on (it was already ended in the rules).
            if (outcome.EndsChallenge) challenge.Abort();
            PlaySpecialSound(outcome.Type);
            ui.ShowSpecialFeedback(outcome.Type, SpecialCardPresentation.Message(outcome, next, solo));
            ui.SetRoundStatus(SpecialCardPresentation.Title(outcome.Type));

            if (outcome.Type == SpecialCardType.Shuffle)
            {
                // The message is read, the cards still in play swap places, then the same challenge goes on.
                yield return WaitWhilePlaying(ShuffleMessageSeconds);
                ui.SetRoundStatus("Embaralhando...");
                challenge.BeginShuffle(Random.Range(0, int.MaxValue));
                while (challenge.IsShuffling) yield return null;
                ui.SetRoundStatus("Desafio em andamento");
                challenge.ResumeAfterSpecial("As cartas mudaram de lugar! Continue procurando os pares.");
                // The new places are what the player finds later, too.
                SaveProgress();
                transitioning = false;
                yield break;
            }
            yield return WaitWhilePlaying(SpecialMessageSeconds);

            if (outcome.Type == SpecialCardType.SkipTurn)
            {
                // The turn ends; the challenge (with its found pairs) waits for this player's next turn. No piece moves.
                ui.HideChallenge();
                RefreshTurnVisuals();
                ui.SetRoundStatus("Sua vez está chegando!");
                ui.SetBoardHint($"{mover.DisplayName} passou a vez. Agora é a vez de {next.DisplayName}!");
                ui.ShowTurnBanner("Ops! Sua vez passou!", $"Agora é a vez de {next.DisplayName}!", next);
                yield return WaitWhilePlaying(TurnBannerSeconds);
                ui.HideTurnBanner();
                yield return OpenNextRound(NextRoundDelay);
                yield break;
            }

            // Forward/back: the challenge steps aside so the piece can be seen moving. Forward then brings the same
            // challenge back; back (a penalty) ends it and the turn goes on as committed by the rules.
            ui.HideChallenge();
            ui.SetRoundStatus(outcome.Type == SpecialCardType.BackOneHouse ? "Peça voltando..." : "Peça avançando...");
            ui.SetBoardHint(SpecialCardPresentation.MoveHint(outcome, mover, solo));
            yield return WaitWhilePlaying(.3f);
            // Only the active piece moves; others sharing a house reorganize. No event triggers on the way.
            yield return boardView.MovePieceTo(mover.Id, outcome.ToHouse, () => game.IsPlaying);
            while (!game.IsPlaying) yield return null;
            boardView.SetPieceHouse(mover.Id, game.Journey.HouseOf(outcome.PlayerIndex));
            PlaceLogicalPieces();
            ui.Refresh(game);

            if (outcome.Type == SpecialCardType.BackOneHouse)
            {
                // Penalty: the challenge is over without any advance. Multiplayer: the next player's turn begins.
                // Solo: a new challenge opens at the house the piece went back to (never the whole match).
                yield return ShowPenaltyTransition(mover, outcome.ToHouse);
                yield return OpenNextRound(NextRoundDelay);
                yield break;
            }

            if (outcome.EndsChallenge)
            {
                // "Avance uma casa" reached the arrival: the usual individual arrival applies.
                if (game.Journey.IsFinished)
                {
                    game.StateMachine.TryTransitionTo(GameState.Finished);
                    if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
                    boardView.SetActivePiece(null);
                    transitioning = false;
                    ui.SetRoundStatus(solo ? "Chegou ao fim!" : "Todos chegaram!");
                    ui.SetBoardHint(solo ? "Você chegou à casa 15!" : "A equipe inteira chegou à casa 15!");
                    yield return WaitWhilePlayingOrFinished(.8f);
                    ShowFinalResults();
                    yield break;
                }
                // Someone is still on the way: this player's placement is celebrated, then the match goes on.
                yield return ShowArrival(mover, outcome.PlayerIndex);
                yield return OpenNextRound(NextRoundDelay);
                yield break;
            }

            ui.SetRoundStatus("Desafio em andamento");
            ui.SetBoardHint(solo ? "Agora continue o seu desafio!" : $"{mover.DisplayName}, continue o desafio. A equipe pode ajudar!");
            ui.ReturnToChallenge();
            yield return WaitWhilePlaying(.25f);
            challenge.ResumeAfterSpecial("Continue procurando os pares!");
            transitioning = false;
        }
        /// <summary>
        /// Each effect has its own sound when its message appears: a rising slide whistle (forward), a falling one
        /// (back), a cartoon "boing" (skip). The shuffle is heard when the cards actually move (MemoryChallenge).
        /// </summary>
        private static void PlaySpecialSound(SpecialCardType type)
        {
            switch (type)
            {
                case SpecialCardType.ForwardOneHouse: MemoraAudio.Play(Sfx.SpecialForward); break;
                case SpecialCardType.BackOneHouse: MemoraAudio.Play(Sfx.SpecialBack); break;
                case SpecialCardType.SkipTurn: MemoraAudio.Play(Sfx.SpecialSkip); break;
            }
        }

        private void OnChallengeCompleted()
        {
            if (transitioning || challenge.IsLocked || session == null || !session.Game.IsPlaying) return;
            // The phase guard rejects repeated completion events: a solved challenge advances exactly once.
            if (!session.Game.Turns.TryCompleteChallenge(out int destination)) return;
            transitioning = true;
            StartCoroutine(CompleteRound(destination));
        }
        private IEnumerator CompleteRound(int destination)
        {
            GameManager game = session.Game;
            int moverIndex = game.Turns.ActiveIndex;
            PlayerData mover = game.Turns.ActivePlayer;
            // Completed: nothing to keep (the rules drop it on commit and deal the next house's challenge).
            challengeOwner = null;
            MemoraAudio.Play(Sfx.ChallengeComplete);
            ui.HideChallenge();
            ui.SetRoundStatus("Peça avançando...");
            ui.SetBoardHint(game.Turns.IsSolo ? "Desafio concluído! Sua peça avança." : $"Desafio concluído! {mover.DisplayName} avança uma casa.");
            // Only the active piece walks; pieces sharing a house reorganize around it.
            yield return boardView.MovePieceTo(mover.Id, destination, () => game.IsPlaying);
            while (!game.IsPlaying) yield return null;
            // Commit after the animation. A pending advance may already have been committed by "save and exit".
            if (game.Turns.Phase == TurnPhase.Advancing && !game.TryCompleteBoardChallenge()) { transitioning = false; yield break; }
            if (game.Journey.IsFinished && game.IsPlaying) game.StateMachine.TryTransitionTo(GameState.Finished);
            // Visual and logical positions always agree, even if the animation was cut short.
            boardView.SetPieceHouse(mover.Id, game.Journey.HouseOf(moverIndex));
            PlaceLogicalPieces();
            ui.Refresh(game);
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
            if (game.Journey.IsFinished)
            {
                boardView.SetActivePiece(null);
                transitioning = false;
                ui.SetRoundStatus(game.Turns.IsSolo ? "Chegou ao fim!" : "Todos chegaram!");
                ui.SetBoardHint(game.Turns.IsSolo ? "Você chegou à casa 15!" : "A equipe inteira chegou à casa 15!");
                // A short beat so the arrival hop and its sparkles are seen before the celebration panel. Only now
                // (everyone arrived, or the solo player arrived) the match ends, with the final ranking.
                yield return WaitWhilePlayingOrFinished(.8f);
                ShowFinalResults();
                yield break;
            }
            // An arrival with others still on the way: the player's placement, then the next player who has not
            // arrived goes on (arrived players never get a turn again).
            if (game.Journey.IsPlayerFinished(moverIndex)) yield return ShowArrival(mover, moverIndex);
            else yield return ShowTurnTransition(mover, false);
            yield return OpenNextRound(NextRoundDelay);
        }

        /// <summary>
        /// Individual arrival card ("Parabéns, Maria! Você chegou em 1º lugar!"), shown while the others go on. The
        /// placement, the turn change and the save were already committed; this only celebrates. It closes after a
        /// few seconds (frozen while paused) or earlier with "Continuar".
        /// </summary>
        private IEnumerator ShowArrival(PlayerData mover, int moverIndex)
        {
            GameManager game = session.Game;
            PlayerData next = game.Turns.ActivePlayer;
            int placement = game.Journey.PlacementOf(moverIndex);
            RefreshTurnVisuals();
            ui.SetRoundStatus($"{mover.DisplayName}: {GameplayUI.PlacementText(placement)}!");
            ui.SetBoardHint($"{mover.DisplayName} chegou à casa 15! Agora é a vez de {next.DisplayName}.");
            ui.ShowArrival(mover, placement, game.Journey.UnfinishedCount, next);
            float elapsed = 0f;
            while (elapsed < ArrivalCardSeconds && (ui.ArrivalVisible || ui.TurnBannerVisible))
            {
                if (game.IsPlaying) elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            while (!game.IsPlaying) yield return null;
            ui.HideArrival();
            // A short breath so the card is gone before the next challenge opens.
            yield return WaitWhilePlaying(.2f);
        }

        /// <summary>"Jogar novamente" on the final panel: a new match is prepared (the finished one stays as it is).</summary>
        public void PlayAgain()
        {
            if (session == null || session.Loader.IsLoading) return;
            if (!session.TryBeginNewGame(true, out string error)) ShowError(error);
        }
        /// <summary>
        /// After a completed challenge: the same player goes on at the new house (success keeps the turn), unless
        /// they arrived, in which case the next player who has not arrived takes over.
        /// </summary>
        private IEnumerator ShowTurnTransition(PlayerData mover, bool moverArrived)
        {
            GameManager game = session.Game;
            PlayerData next = game.Turns.ActivePlayer;
            bool keepsTurn = next != null && next.Id == mover.Id;
            RefreshTurnVisuals();
            if (keepsTurn)
            {
                int house = game.Turns.ActiveHouse;
                ui.SetRoundStatus("Próximo desafio a caminho");
                ui.SetBoardHint(game.Turns.IsSolo ? $"Desafio concluído! Agora, o desafio da casa {house}."
                    : $"Desafio concluído! {mover.DisplayName} continua jogando na casa {house}.");
                ui.ShowTurnBanner("Desafio concluído!", game.Turns.IsSolo ? $"Continue: desafio da casa {house}!"
                    : $"{mover.DisplayName}, continue jogando na casa {house}!", next);
            }
            else
            {
                ui.SetRoundStatus("Sua vez está chegando!");
                ui.ShowTurnBanner(moverArrived ? $"{mover.DisplayName} chegou ao fim!" : "Desafio concluído!",
                    $"Agora é a vez de {next.DisplayName}!", next);
            }
            yield return WaitWhilePlaying(TurnBannerSeconds);
            ui.HideTurnBanner();
        }
        /// <summary>After "Volte uma casa": who plays next (multiplayer) or the new challenge at the destination (solo).</summary>
        private IEnumerator ShowPenaltyTransition(PlayerData mover, int house)
        {
            GameManager game = session.Game;
            PlayerData next = game.Turns.ActivePlayer;
            RefreshTurnVisuals();
            if (game.Turns.IsSolo)
            {
                ui.SetRoundStatus("Novo desafio a caminho");
                ui.SetBoardHint($"Sua peça voltou para a casa {house}. Um novo desafio vai começar!");
                ui.ShowTurnBanner("Você voltou uma casa!", $"Novo desafio na casa {house}!", next);
            }
            else
            {
                ui.SetRoundStatus("Sua vez está chegando!");
                ui.SetBoardHint($"{mover.DisplayName} voltou para a casa {house}. Agora é a vez de {next.DisplayName}!");
                ui.ShowTurnBanner($"{mover.DisplayName} voltou uma casa!", $"Agora é a vez de {next.DisplayName}!", next);
            }
            yield return WaitWhilePlaying(TurnBannerSeconds);
            ui.HideTurnBanner();
        }

        private void RefreshTurnVisuals()
        {
            GameManager game = session.Game;
            ui.Refresh(game);
            // The marker only helps when several pieces share the board.
            boardView.SetActivePiece(game.Turns.IsSolo || game.Journey.IsFinished ? null : game.Turns.ActivePlayer.Id);
        }
        /// <summary>Mirrors each player's own house (Journey) into the logical board, including the final arrival.</summary>
        private void PlaceLogicalPieces()
        {
            GameManager game = session.Game;
            for (int i = 0; i < game.Players.Players.Count; i++)
                game.Board.TryPlacePiece(game.Players.Players[i].Id, new BoardPosition(game.Journey.HouseOf(i) - 1, 0));
        }
        public void Pause()
        {
            if (session == null || !session.Game.TryPause()) return;
            GameManager game = session.Game;
            // The card takes the colour of the piece whose turn it is right now.
            ui.SetPausePlayer(game.Journey.IsFinished ? null : game.Turns.ActivePlayer);
            ui.SetWithdrawAvailable(CanWithdrawNow());
            ui.ShowPaused(true);
            MemoraAudio.Play(Sfx.Pause);
        }

        // ---------- "Desistir" ----------

        /// <summary>
        /// The active player may withdraw now: the match is paused (the choice is made in the pause menu), the player is
        /// still in the race, no solved challenge is waiting for its advance and no piece is walking (a move can never be
        /// cut in half). Any other transition of the turn (banners, a special card's message, the next deal) is simply
        /// stopped.
        /// </summary>
        private bool CanWithdrawNow()
            => session != null && session.Game.StateMachine.CurrentState == GameState.Paused && session.Game.CanWithdrawActivePlayer
                && !boardView.IsMoving && !ui.CompletionVisible;

        private void OnWithdrawRequested()
        {
            if (!CanWithdrawNow()) { ui.SetWithdrawAvailable(false); return; }
            GameManager game = session.Game;
            PlayerData player = game.Turns.ActivePlayer;
            ui.ShowWithdrawConfirm(player, WithdrawConsequence(game, player));
        }

        /// <summary>
        /// What the confirmation tells, from the real state of the match (the rules decide, this only describes):
        ///   solo                                  → the match ends;
        ///   one other player left in the race     → that player wins as the last one (or takes the next placement
        ///                                           when someone already arrived) and the match ends;
        ///   nobody else left in the race          → the match ends with the final ranking (the others arrived);
        ///   two or more others still in the race  → this player leaves and the others go on.
        /// </summary>
        private static string WithdrawConsequence(GameManager game, PlayerData player)
        {
            if (game.Turns.IsSolo) return "Ao desistir, sua partida será encerrada.";
            int racing = game.Journey.RaceCount;
            if (racing == 2)
            {
                PlayerData other = null;
                for (int i = 0; i < game.Players.Players.Count; i++)
                    if (game.Journey.IsInRace(i) && game.Players.Players[i].Id != player.Id) other = game.Players.Players[i];
                if (other == null) return "Ao desistir, a partida será encerrada.";
                return game.Ranking.Count == 0
                    ? $"<b>{other.DisplayName}</b> vence a partida por desistência!"
                    : $"<b>{other.DisplayName}</b> fica em {GameplayUI.PlacementText(game.Ranking.Count + 1)} e a partida termina.";
            }
            if (racing <= 1) return "Você sairá da partida, e a classificação final será mostrada.";
            return "Você sairá da partida, e os outros jogadores continuarão normalmente.";
        }

        /// <summary>
        /// Confirmed: the withdrawal is committed first (rules + save), and only then whatever the turn was doing is
        /// stopped, in the same frame, so nothing of the turn being left can run afterwards. The match goes on with the
        /// next player still in the race, or ends with the final results.
        /// </summary>
        private void OnWithdrawConfirmed()
        {
            ui.HideWithdrawConfirm();
            if (!CanWithdrawNow()) { ui.SetWithdrawAvailable(false); return; }
            GameManager game = session.Game;
            PlayerData quitter = game.Turns.ActivePlayer;
            if (!game.TryWithdrawActivePlayer(out WithdrawalOutcome outcome)) { ui.SetWithdrawAvailable(false); return; }
            MemoraAudio.Play(Sfx.Withdraw);
            StopAllCoroutines();
            challenge.Abort();
            challengeOwner = null;
            transitioning = true;
            ui.HideChallenge();
            ui.HideTurnBanner();
            ui.HideArrival();
            ui.ShowPaused(false);
            // Visual and logical positions agree again (an effect may have been committed before its animation).
            for (int i = 0; i < game.Players.Players.Count; i++)
                boardView.SetPieceHouse(game.Players.Players[i].Id, game.Journey.HouseOf(i), false);
            PlaceLogicalPieces();
            boardView.SetWithdrawnPieces(game.WithdrawnIds);
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
            StartCoroutine(ResolveWithdrawal(quitter, outcome));
        }

        private IEnumerator ResolveWithdrawal(PlayerData quitter, WithdrawalOutcome outcome)
        {
            GameManager game = session.Game;
            RefreshTurnVisuals();
            if (outcome.EndsMatch)
            {
                transitioning = false;
                // The player left in the race wins only when nobody had arrived before; otherwise they take the next
                // placement (the final screen tells the same, see GameplayUI.DescribeEnd).
                PlayerData last = game.LastStandingPlayer;
                int lastPlacement = last != null ? game.PlacementOf(last.Id) : 0;
                ui.SetRoundStatus(lastPlacement == 1 ? "Vitória por desistência!" : "Partida encerrada");
                ui.SetBoardHint(last == null ? $"{quitter.DisplayName} desistiu da partida."
                    : lastPlacement == 1 ? $"{quitter.DisplayName} desistiu. {last.DisplayName} venceu a partida!"
                    : $"{quitter.DisplayName} desistiu. {last.DisplayName} fica em {GameplayUI.PlacementText(lastPlacement)} e a partida termina.");
                yield return WaitWhilePlayingOrFinished(.7f);
                ShowFinalResults();
                yield break;
            }
            PlayerData next = game.Turns.ActivePlayer;
            ui.SetRoundStatus("Sua vez está chegando!");
            ui.SetBoardHint($"{quitter.DisplayName} desistiu. Agora é a vez de {next.DisplayName}!");
            ui.ShowTurnBanner($"{quitter.DisplayName} desistiu da partida", $"Agora é a vez de {next.DisplayName}!", next);
            yield return WaitWhilePlaying(TurnBannerSeconds);
            ui.HideTurnBanner();
            yield return OpenNextRound(NextRoundDelay);
        }

        /// <summary>Final panel: placements in arrival order (the last standing included), then who withdrew.</summary>
        private void ShowFinalResults()
        {
            GameManager game = session.Game;
            // Results not yet in the records (e.g. a save that failed) get another chance before they are shown.
            session.RecordFinishedTimes();
            ui.ShowCompletion(game.Ranking, game.WithdrawnPlayers, game.LastStandingPlayer, EndTimes(game));
        }

        /// <summary>
        /// Each participant's time for the final screen. Only times tracked from the start of the match are shown
        /// (a match continued from an older save shows the placements as before); "Novo recorde!" is shown for the
        /// result that is the best of its leaderboard right now.
        /// </summary>
        private System.Collections.Generic.Dictionary<string, GameplayUI.EndTime> EndTimes(GameManager game)
        {
            var times = new System.Collections.Generic.Dictionary<string, GameplayUI.EndTime>(System.StringComparer.Ordinal);
            foreach (PlayerTimeTracker.PlayerTime time in game.Times.Times)
            {
                if (!time.TrackedFromStart) continue;
                bool newRecord = time.Recorded && time.NewRecord && session.Records != null && session.Records.IsBest(time.ResultId);
                times[time.PlayerId] = new GameplayUI.EndTime(time.Seconds, time.Completed, newRecord);
            }
            return times;
        }
        public void Resume()
        {
            if (session != null && session.Game.TryResume())
            {
                ui.ShowPaused(false);
                MemoraAudio.Play(Sfx.Resume);
            }
        }
        public void ReturnToMenu()
        {
            if (session == null || session.Loader.IsLoading) return;
            // A solved challenge whose piece is still walking keeps its advance instead of losing it.
            session.Game.TryCommitPendingAdvance();
            // The open challenge (found pairs, card places) is resumed exactly as it is when the match continues.
            StoreActiveChallenge();
            if (!session.TrySaveProgress(out string error)) { ShowError(error); return; }
            if (!session.TryReturnToMenu(out error)) ShowError(error);
        }
        public void ShowError(string message) => ui.ShowError(message);
    }
}
