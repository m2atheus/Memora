using System;
using Memora.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// Main menu view. Behaviour lives here; MainMenuView.Skin.cs restyles the existing scene objects once at startup
    /// with the shared <see cref="GameplayTheme"/> (same card and button language as the gameplay pause).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class MainMenuView : MonoBehaviour
    {
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private TMP_Text feedbackLabel;
        [SerializeField] private GameObject confirmationPanel;
        [SerializeField] private TMP_Text confirmationTitle;
        [SerializeField] private TMP_Text confirmationMessage;
        [SerializeField] private TMP_Text confirmationAcceptLabel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private GameplayTheme theme;
        [Tooltip("Retratos dos personagens na tela \"Melhores tempos\".")]
        [SerializeField] private Memora.Models.CharacterCatalog catalog;
        private bool canContinue;
        /// <summary>"Recordes": opens "Melhores tempos" (built in code by the skin).</summary>
        private Button recordsButton;
        private RankingUI records;

        public event Action NewGameRequested;
        public event Action ContinueRequested;
        public event Action ExitRequested;
        public event Action RecordsRequested;
        public event Action Confirmed;
        public event Action Cancelled;

        public Button RecordsButton => recordsButton;
        public RankingUI Records => records;

        private void Awake() => ApplySkin();

        private void OnEnable()
        {
            newGameButton.onClick.AddListener(OnNewGame);
            continueButton.onClick.AddListener(OnContinue);
            exitButton.onClick.AddListener(OnExit);
            confirmButton.onClick.AddListener(OnConfirm);
            cancelButton.onClick.AddListener(OnCancel);
            if (recordsButton != null) recordsButton.onClick.AddListener(OnRecords);
            if (records != null) records.Closed += OnRecordsClosed;
        }

        private void OnDisable()
        {
            newGameButton.onClick.RemoveListener(OnNewGame);
            continueButton.onClick.RemoveListener(OnContinue);
            exitButton.onClick.RemoveListener(OnExit);
            confirmButton.onClick.RemoveListener(OnConfirm);
            cancelButton.onClick.RemoveListener(OnCancel);
            if (recordsButton != null) recordsButton.onClick.RemoveListener(OnRecords);
            if (records != null) records.Closed -= OnRecordsClosed;
        }

        private void OnRecords() => RecordsRequested?.Invoke();

        /// <summary>Opens "Melhores tempos" on a leaderboard; the menu waits behind it.</summary>
        public void ShowRecords(Memora.Core.RankingService service, Memora.Models.RankingMode mode, GameDifficulty difficulty)
        {
            if (records == null) return;
            SetBusy(true);
            records.Show(service, mode, difficulty);
        }

        public bool RecordsVisible => records != null && records.IsShown;

        private void OnRecordsClosed()
        {
            SetBusy(false);
            FocusDefault();
        }

        private void OnNewGame() => NewGameRequested?.Invoke();
        private void OnContinue() => ContinueRequested?.Invoke();
        private void OnExit() => ExitRequested?.Invoke();
        private void OnConfirm() => Confirmed?.Invoke();
        private void OnCancel() => Cancelled?.Invoke();

        public void SetContinueAvailable(bool available)
        {
            canContinue = available;
            continueButton.interactable = available;
            RefreshLabels();
        }

        public void SetBusy(bool busy)
        {
            newGameButton.interactable = !busy;
            continueButton.interactable = !busy && canContinue;
            exitButton.interactable = !busy;
            if (recordsButton != null) recordsButton.interactable = !busy;
            RefreshLabels();
        }

        public void ShowFeedback(string message) => feedbackLabel.text = message;

        public void ShowConfirmation(string title, string message, string accept)
        {
            SetBusy(true);
            confirmationTitle.text = title;
            confirmationMessage.text = message;
            confirmationAcceptLabel.text = accept;
            if (confirmationModal != null) confirmationModal.Show();
            else confirmationPanel.SetActive(true);
            // Measured once the panel is active: a closed (inactive) panel cannot measure its title, which let the
            // header sparkles land on the letters of "Começar de novo?".
            Memora.UI.MemoraPanelStyle.PlaceSparkles(confirmationTitle);
            Select(cancelButton);
        }

        public void HideConfirmation()
        {
            if (confirmationModal != null) confirmationModal.Hide();
            else confirmationPanel.SetActive(false);
            SetBusy(false);
            Select(newGameButton);
        }

        public void FocusDefault() => Select(newGameButton);

        /// <summary>
        /// A disabled button (e.g. "Continuar" without a save) also dims its label and its decorations (icon,
        /// sparkle), not only its capsule.
        /// </summary>
        private void RefreshLabels()
        {
            foreach (Button button in new[] { newGameButton, continueButton, exitButton })
            {
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.alpha = button.interactable ? 1f : .55f;
                foreach (Image decoration in button.GetComponentsInChildren<Image>(true))
                    if (decoration.gameObject != button.gameObject)
                        decoration.color = new Color(1f, 1f, 1f, button.interactable ? 1f : .5f);
            }
        }

        private static void Select(Button button)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
