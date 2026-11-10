using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memora.Views
{
    [DisallowMultipleComponent]
    public sealed class MainMenuView : MonoBehaviour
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
        private bool canContinue;

        public event Action NewGameRequested;
        public event Action ContinueRequested;
        public event Action ExitRequested;
        public event Action Confirmed;
        public event Action Cancelled;

        private void OnEnable()
        {
            newGameButton.onClick.AddListener(OnNewGame);
            continueButton.onClick.AddListener(OnContinue);
            exitButton.onClick.AddListener(OnExit);
            confirmButton.onClick.AddListener(OnConfirm);
            cancelButton.onClick.AddListener(OnCancel);
        }

        private void OnDisable()
        {
            newGameButton.onClick.RemoveListener(OnNewGame);
            continueButton.onClick.RemoveListener(OnContinue);
            exitButton.onClick.RemoveListener(OnExit);
            confirmButton.onClick.RemoveListener(OnConfirm);
            cancelButton.onClick.RemoveListener(OnCancel);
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
        }

        public void SetBusy(bool busy)
        {
            newGameButton.interactable = !busy;
            continueButton.interactable = !busy && canContinue;
            exitButton.interactable = !busy;
        }

        public void ShowFeedback(string message) => feedbackLabel.text = message;

        public void ShowConfirmation(string title, string message, string accept)
        {
            SetBusy(true);
            confirmationTitle.text = title;
            confirmationMessage.text = message;
            confirmationAcceptLabel.text = accept;
            confirmationPanel.SetActive(true);
            Select(cancelButton);
        }

        public void HideConfirmation()
        {
            confirmationPanel.SetActive(false);
            SetBusy(false);
            Select(newGameButton);
        }

        public void FocusDefault() => Select(newGameButton);

        private static void Select(Button button)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
