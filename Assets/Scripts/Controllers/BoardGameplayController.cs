using System.Collections;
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

        private void OnEnable()
        {
            if (ui == null || challenge == null) return;
            ui.PauseRequested += Pause;
            ui.ResumeRequested += Resume;
            ui.ReturnRequested += ReturnToMenu;
            challenge.Completed += OnChallengeCompleted;
            challenge.FeedbackChanged += ui.SetChallengeFeedback;
            challenge.PairProgress += ui.SetPairProgress;
            challenge.PairProgress += OnPairProgress;
            challenge.SpecialRevealedEvent += OnSpecialRevealed;
            challenge.MismatchHidden += OnMismatchHidden;
            challenge.EmptyRevealed += OnEmptyRevealed;
        }
        private void OnDisable()
        {
            StopAllCoroutines();
            if (ui == null || challenge == null) return;
            ui.PauseRequested -= Pause;
            ui.ResumeRequested -= Resume;
            ui.ReturnRequested -= ReturnToMenu;
            challenge.Completed -= OnChallengeCompleted;
            challenge.FeedbackChanged -= ui.SetChallengeFeedback;
            challenge.PairProgress -= ui.SetPairProgress;
            challenge.PairProgress -= OnPairProgress;
            challenge.SpecialRevealedEvent -= OnSpecialRevealed;
            challenge.MismatchHidden -= OnMismatchHidden;
            challenge.EmptyRevealed -= OnEmptyRevealed;
        }
        public void Initialize(MenuSession source)
        {
            session = source;
            GameManager game = source.Game;
            boardView.SetTheme(ui.Theme);
            challenge.SetTheme(ui.Theme);
            boardView.Initialize(game.Players.Players, game.Journey.Houses);
            PlaceLogicalPieces();
            RefreshTurnVisuals();
            if (game.Journey.IsFinished)
            {
                game.StateMachine.TryTransitionTo(GameState.Finished);
                boardView.SetActivePiece(null);
                ui.SetRoundStatus(game.Turns.IsSolo ? "Chegou ao fim!" : "Todos chegaram!");
                ui.ShowCompletion(game.Players.Players);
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
                // revealed. Houses 1-5 use the educational identical pairs; the house decides, not the player.
                challenge.Begin(game, game.Turns.ChallengePairCount, Random.Range(0, int.MaxValue), game.Turns.IsSolo, game.PendingSpecialCard, game.Turns.ChallengeHouse);
            }
            ui.SetBoardHint(game.Turns.IsSolo ? (restored ? "Continue o seu desafio!" : "Seu desafio está pronto!")
                : restored ? $"{player.DisplayName}, continue de onde parou! Acertou, continua jogando."
                : $"Vez de {player.DisplayName}. Acertou, continua jogando!");
            ui.FitChallenge(challenge.GridSize);
            // Kept at once, so this exact grid is what the player finds after the turn comes back or a continue.
            StoreActiveChallenge();
            transitioning = false;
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

        /// <summary>An empty card ends the attempt: the turn passes when someone else can play (solo keeps trying).</summary>
        private void OnEmptyRevealed(int slot)
        {
            if (transitioning || session == null || challengeOwner == null || !session.Game.Turns.CanPassTurn) return;
            PlayerData next = session.Game.Players.Players[session.Game.Turns.NextUnfinished(session.Game.Turns.ActiveIndex)];
            ui.SetChallengeFeedback($"Nada por aqui! Agora é a vez de {next.DisplayName}.");
            StartCoroutine(PassTurnAfterAttempt(true));
        }

        /// <summary>
        /// Ends the active turn without any advance. Input stops at once; the challenge is stored exactly as it is
        /// (a single waiting card is turned back first) and the next player's own challenge opens after a short
        /// "Quase! Agora é a vez de ..." banner with their character.
        /// </summary>
        private IEnumerator PassTurnAfterAttempt(bool emptyCard)
        {
            transitioning = true;
            challenge.Suspend();
            GameManager game = session.Game;
            if (emptyCard)
            {
                // Let the empty card finish flipping and be read; a normal card waiting for its pair goes face down.
                while (challenge.IsResolving) yield return null;
                yield return WaitWhilePlaying(EmptyCardReadSeconds);
                if (challenge.CancelPendingSelection())
                    while (challenge.IsResolving) yield return null;
            }
            StoreActiveChallenge();
            challengeOwner = null;
            if (!game.TryEndTurn()) { transitioning = false; yield break; }
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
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
                    ui.ShowCompletion(game.Players.Players);
                    yield break;
                }
                yield return ShowTurnTransition(mover, true);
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
                // A short beat so the arrival hop and its sparkles are seen before the celebration panel.
                yield return WaitWhilePlayingOrFinished(.8f);
                ui.ShowCompletion(game.Players.Players);
                yield break;
            }
            yield return ShowTurnTransition(mover, game.Journey.IsPlayerFinished(moverIndex));
            yield return OpenNextRound(NextRoundDelay);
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
            if (session != null && session.Game.TryPause()) ui.ShowPaused(true);
        }
        public void Resume()
        {
            if (session != null && session.Game.TryResume()) ui.ShowPaused(false);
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
