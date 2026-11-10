using System.Collections;
using Memora.Core;
using Memora.Gameplay;
using Memora.Models;
using Memora.UI;
using UnityEngine;

namespace Memora.Controllers
{
    public sealed class BoardGameplayController : MonoBehaviour, IMenuScreen
    {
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
        }
        public void Initialize(MenuSession source)
        {
            session = source;
            GameManager game = source.Game;
            boardView.Initialize(game.Players.Players, game.Journey.CurrentHouse);
            PlaceLogicalPieces(game.Journey.CurrentHouse);
            ui.Refresh(game);
            ui.SetBoardHint("Uma equipe, uma aventura. Cada desafio faz todos avançarem!");
            if (game.Journey.IsFinished)
            {
                game.StateMachine.TryTransitionTo(GameState.Finished);
                ui.ShowCompletion(game.Players.Players);
            }
            else StartCoroutine(OpenNextRound());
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
        private IEnumerator OpenNextRound()
        {
            transitioning = true;
            yield return WaitWhilePlaying(1f);
            ui.ShowChallenge(session.Game);
            challenge.Begin(session.Game, session.Game.Journey.PairCount, Random.Range(0, int.MaxValue));
            transitioning = false;
        }
        private void OnChallengeCompleted()
        {
            if (transitioning || session == null || !session.Game.IsPlaying) return;
            transitioning = true;
            StartCoroutine(CompleteRound());
        }
        private IEnumerator CompleteRound()
        {
            GameManager game = session.Game;
            ui.HideChallenge();
            ui.SetBoardHint("Desafio concluído! A equipe avança junta.");
            if (game.Journey.CurrentHouse < BoardJourney.HouseCount)
                yield return boardView.MoveTo(game.Journey.CurrentHouse + 1, () => game.IsPlaying, PlaceLogicalPieces);
            while (!game.IsPlaying) yield return null;
            if (!game.TryCompleteBoardChallenge()) { transitioning = false; yield break; }
            ui.Refresh(game);
            if (!session.TrySaveProgress(out string error)) ui.ShowError(error);
            if (game.Journey.IsFinished)
            {
                transitioning = false;
                ui.ShowCompletion(game.Players.Players);
            }
            else yield return OpenNextRound();
        }
        private void PlaceLogicalPieces(int house)
        {
            foreach (PlayerData player in session.Game.Players.Players)
                session.Game.TryPlacePlayer(player.Id, new BoardPosition(house - 1, 0));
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
            if (!session.TrySaveProgress(out string error)) { ShowError(error); return; }
            if (!session.TryReturnToMenu(out error)) ShowError(error);
        }
        public void ShowError(string message) => ui.ShowError(message);
    }
}
