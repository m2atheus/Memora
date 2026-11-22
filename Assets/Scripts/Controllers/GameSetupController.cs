using Memora.Core;
using Memora.UI;
using Memora.Views;
using UnityEngine;

namespace Memora.Controllers
{
    [DisallowMultipleComponent]
    public sealed class GameSetupController : MonoBehaviour, IMenuScreen
    {
        [SerializeField] private GameSetupView view;
        [SerializeField] private PlayerSelectionUI characterSelection;
        private MenuSession session;
        private void OnEnable() { view.StartRequested += StartGame; view.BackRequested += Back; }
        private void OnDisable() { view.StartRequested -= StartGame; view.BackRequested -= Back; }
        public void Initialize(MenuSession source) { session = source; view.SetBusy(false); }
        private void StartGame()
        {
            if (session == null) return;
            var selected = characterSelection != null ? characterSelection.ReadSelections() : Memora.Multiplayer.PlayerCharacters.Ids;
            // One difficulty for the whole team, chosen on this screen.
            if (session.TryStartNewGame(view.PlayerCount, view.ReadNames(), selected, view.Difficulty, out string error)) view.SetBusy(true);
            else ShowError(error);
        }
        private void Back()
        {
            if (session == null) return;
            if (session.TryReturnToMenu(out string error)) view.SetBusy(true);
            else ShowError(error);
        }
        public void ShowError(string message) { view.SetBusy(false); view.ShowFeedback(message); }
    }
}
