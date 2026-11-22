using System;
using Memora.Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// "Preparar partida" view. Behaviour lives here; GameSetupView.Skin.cs restyles the existing layout once at
    /// startup with the shared <see cref="Memora.Gameplay.GameplayTheme"/>, and GameSetupView.Difficulty.cs adds the
    /// difficulty choice (Fácil, Médio, Difícil) shared by the whole team.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class GameSetupView : MonoBehaviour
    {
        [SerializeField] private Memora.Gameplay.GameplayTheme theme;
        [SerializeField] private Button fewerButton;
        [SerializeField] private Button moreButton;
        [SerializeField] private Button startButton;
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text countLabel;
        [SerializeField] private TMP_Text feedbackLabel;
        [SerializeField] private TMP_InputField[] nameInputs;
        private int playerCount = PlayerManager.DefaultPlayers;

        public int PlayerCount => playerCount;
        public event Action StartRequested;
        public event Action BackRequested;
        public event Action<int> PlayerCountChanged;

        private void Awake() => ApplySkin();

        private void OnEnable()
        {
            fewerButton.onClick.AddListener(Fewer);
            moreButton.onClick.AddListener(More);
            startButton.onClick.AddListener(StartGame);
            backButton.onClick.AddListener(Back);
            Refresh();
        }
        private void OnDisable()
        {
            fewerButton.onClick.RemoveListener(Fewer);
            moreButton.onClick.RemoveListener(More);
            startButton.onClick.RemoveListener(StartGame);
            backButton.onClick.RemoveListener(Back);
        }

        private void Fewer() { playerCount = Mathf.Max(PlayerManager.MinimumPlayers, playerCount - 1); Refresh(); }
        private void More() { playerCount = Mathf.Min(PlayerManager.MaximumPlayers, playerCount + 1); Refresh(); }
        private void StartGame() => StartRequested?.Invoke();
        private void Back() => BackRequested?.Invoke();

        private void Refresh()
        {
            countLabel.text = playerCount == 1 ? "1 jogador" : $"{playerCount} jogadores";
            FitCountPill();
            fewerButton.interactable = playerCount > PlayerManager.MinimumPlayers;
            moreButton.interactable = playerCount < PlayerManager.MaximumPlayers;
            for (int i = 0; i < nameInputs.Length; i++)
                nameInputs[i].transform.parent.gameObject.SetActive(i < playerCount);
            PlayerCountChanged?.Invoke(playerCount);
        }

        public string GetPlayerName(int index)
        {
            string name = index >= 0 && index < nameInputs.Length ? nameInputs[index].text.Trim() : string.Empty;
            return string.IsNullOrWhiteSpace(name) ? $"Jogador {index + 1}" : name;
        }

        public string[] ReadNames()
        {
            var names = new string[playerCount];
            for (int i = 0; i < names.Length; i++) names[i] = nameInputs[i].text;
            return names;
        }

        public void ShowFeedback(string message) => feedbackLabel.text = message;
        public void SetBusy(bool busy)
        {
            startButton.interactable = backButton.interactable = !busy;
            fewerButton.interactable = !busy && playerCount > PlayerManager.MinimumPlayers;
            moreButton.interactable = !busy && playerCount < PlayerManager.MaximumPlayers;
            foreach (TMP_InputField input in nameInputs) input.interactable = !busy;
            SetDifficultyBusy(busy);
        }
    }
}
