using System.Collections;
using Memora.Core;
using Memora.Gameplay;
using Memora.Models;
using Memora.UI;
using UnityEngine;

namespace Memora.Controllers
{
    /// <summary>
    /// Scene flow for individual turns: the active player solves their own challenge, only their piece moves,
    /// the logical advance is committed after the animation, then the turn passes to the next player who has
    /// not arrived. The same flow serves solo matches (a one-player turn list).
    /// </summary>
    public sealed class BoardGameplayController : MonoBehaviour, IMenuScreen
    {
        private const float FirstRoundDelay = 1f;
        private const float NextRoundDelay = .25f;
        private const float TurnBannerSeconds = 1.6f;
        /// <summary>Time to read a special card's message before its effect plays out.</summary>
        private const float SpecialMessageSeconds = 1.9f;
        /// <summary>Shorter beat before a shuffle: the cards themselves show what is happening.</summary>
        private const float ShuffleMessageSeconds = .6f;
        [SerializeField] private BoardPathView boardView;
        [SerializeField] private MemoryChallenge challenge;
        [SerializeField] private GameplayUI ui;
        private MenuSession session;
        private bool transitioning;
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
            challenge.SpecialRevealedEvent += OnSpecialRevealed;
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
            challenge.SpecialRevealedEvent -= OnSpecialRevealed;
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
            // Only one challenge at a time, always owned by the active player.
            if (!game.Turns.TryBeginChallenge()) { transitioning = false; yield break; }
            RefreshTurnVisuals();
            ui.HideTurnBanner();
            ui.SetBoardHint(game.Turns.IsSolo ? "Seu desafio está pronto!" : $"Vez de {game.Turns.ActivePlayer.DisplayName}. A equipe pode ajudar!");
            ui.SetRoundStatus("Desafio em andamento");
            ui.ShowChallenge(game);
            // The house's special card (if still unused) hides among the pairs; it is consumed only when revealed.
            // Houses 1-5 use the educational identical pairs; the house decides, not the player.
            challenge.Begin(game, game.Turns.ChallengePairCount, Random.Range(0, int.MaxValue), game.Turns.IsSolo, game.PendingSpecialCard, game.Turns.ChallengeHouse);
            ui.FitChallenge(challenge.GridSize);
            transitioning = false;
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
                transitioning = false;
                yield break;
            }
            yield return WaitWhilePlaying(SpecialMessageSeconds);

            if (outcome.Type == SpecialCardType.SkipTurn)
            {
                // The unfinished challenge is discarded; the next player starts a fresh one. No piece moves.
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
        private IEnumerator ShowTurnTransition(PlayerData mover, bool moverArrived)
        {
            GameManager game = session.Game;
            PlayerData next = game.Turns.ActivePlayer;
            RefreshTurnVisuals();
            ui.SetRoundStatus(game.Turns.IsSolo ? "Próximo desafio a caminho" : "Sua vez está chegando!");
            if (game.Turns.IsSolo)
                ui.ShowTurnBanner("Desafio concluído!", "Prepare-se para o próximo desafio!", next);
            else
                ui.ShowTurnBanner(moverArrived ? $"{mover.DisplayName} chegou ao fim!" : "Desafio concluído!",
                    $"Agora é a vez de {next.DisplayName}!", next);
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
            if (!session.TrySaveProgress(out string error)) { ShowError(error); return; }
            if (!session.TryReturnToMenu(out error)) ShowError(error);
        }
        public void ShowError(string message) => ui.ShowError(message);
    }
}
