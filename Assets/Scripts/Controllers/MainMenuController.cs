using Memora.Core;
using Memora.UI;
using Memora.Views;
using UnityEngine;

namespace Memora.Controllers
{
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour, IMenuScreen
    {
        private enum Confirmation { None, NewGame, Exit }
        [SerializeField] private MainMenuView view;
        private MenuSession session;
        private Confirmation pending;

        private void OnEnable()
        {
            view.NewGameRequested += NewGame;
            view.ContinueRequested += Continue;
            view.ExitRequested += Exit;
            view.RecordsRequested += ShowRecords;
            view.Confirmed += Confirm;
            view.Cancelled += Cancel;
            if (session != null && session.Saves != null) session.Saves.SaveChanged += Refresh;
        }
        private void OnDisable()
        {
            view.NewGameRequested -= NewGame;
            view.ContinueRequested -= Continue;
            view.ExitRequested -= Exit;
            view.RecordsRequested -= ShowRecords;
            view.Confirmed -= Confirm;
            view.Cancelled -= Cancel;
            if (session != null && session.Saves != null) session.Saves.SaveChanged -= Refresh;
        }

        public void Initialize(MenuSession source)
        {
            if (session != null && session.Saves != null) session.Saves.SaveChanged -= Refresh;
            session = source;
            if (isActiveAndEnabled) session.Saves.SaveChanged += Refresh;
            pending = Confirmation.None;
            view.HideConfirmation();
            view.SetBusy(false);
            Refresh();
            view.FocusDefault();
        }

        private void Refresh()
        {
            SaveLoadResult result = session.ReadAvailableSave();
            view.SetContinueAvailable(result.IsValid);
            view.ShowFeedback(result.Message);
        }

        private void NewGame()
        {
            if (session == null || session.Loader.IsLoading || pending != Confirmation.None) return;
            if (session.Saves.Load().Status != SaveStatus.Missing)
            {
                pending = Confirmation.NewGame;
                view.ShowConfirmation("Começar de novo?", "Já existe uma partida salva. Ao iniciar a nova equipe, ela será substituída.", "Novo jogo");
            }
            else BeginNewGame(false);
        }

        private void BeginNewGame(bool overwrite)
        {
            if (session.TryBeginNewGame(overwrite, out string error)) view.SetBusy(true);
            else ShowError(error);
        }

        private void Continue()
        {
            if (session == null || pending != Confirmation.None) return;
            if (session.TryContinue(out string error)) view.SetBusy(true);
            else { Refresh(); ShowError(error); }
        }

        /// <summary>
        /// "Recordes": the local best times. Opens on the leaderboard viewed last in this session (Solo and the
        /// default difficulty the first time).
        /// </summary>
        private void ShowRecords()
        {
            if (session == null || session.Records == null || session.Loader.IsLoading || pending != Confirmation.None || view.RecordsVisible) return;
            RankingUI records = view.Records;
            view.ShowRecords(session.Records, records != null ? records.Mode : Memora.Models.RankingMode.Solo,
                records != null ? records.Difficulty : Memora.Gameplay.ChallengePhases.DefaultDifficulty);
        }

        private void Exit()
        {
            if (session == null || session.Loader.IsLoading || pending != Confirmation.None) return;
            pending = Confirmation.Exit;
            view.ShowConfirmation("Já vai sair?", "Seu último ponto salvo espera por vocês. Até a próxima aventura!", "Sair");
        }

        private void Confirm()
        {
            Confirmation action = pending;
            pending = Confirmation.None;
            view.HideConfirmation();
            if (action == Confirmation.NewGame) BeginNewGame(true);
            else if (action == Confirmation.Exit)
            {
                if (Application.isEditor) view.ShowFeedback("No Editor, use o botão Play para encerrar o teste. O projeto continua aberto.");
                else Application.Quit();
            }
        }

        private void Cancel() { pending = Confirmation.None; view.HideConfirmation(); }
        public void ShowError(string message) { view.SetBusy(false); view.ShowFeedback(message); }
    }
}
