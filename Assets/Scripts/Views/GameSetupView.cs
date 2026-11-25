using System;
using Memora.Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// "Preparar partida" view. Behaviour lives here; GameSetupView.Skin.cs and GameSetupView.Redesign.cs build the
    /// presentation once at startup with the shared <see cref="Memora.Gameplay.GameplayTheme"/> (the existing objects
    /// and references are kept and placed in the new layout), GameSetupView.Cards.cs lays out one card per player and
    /// GameSetupView.Difficulty.cs adds the difficulty choice (Fácil, Médio, Difícil) shared by the whole team.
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
        private bool busy;

        public int PlayerCount => playerCount;
        /// <summary>The line under the player-count buttons ("Você vai jogar sozinho.", "3 jogadores no mesmo dispositivo.").</summary>
        public string PlayerCountMessage => countLabel != null ? countLabel.text : string.Empty;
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
            BeginIntro();
        }
        private void OnDisable()
        {
            fewerButton.onClick.RemoveListener(Fewer);
            moreButton.onClick.RemoveListener(More);
            startButton.onClick.RemoveListener(StartGame);
            backButton.onClick.RemoveListener(Back);
        }

        private void Fewer() => SetPlayerCount(playerCount - 1);
        private void More() => SetPlayerCount(playerCount + 1);
        private void StartGame() => StartRequested?.Invoke();
        private void Back() => BackRequested?.Invoke();

        /// <summary>Chooses how many play (1 to 6, clamped). Names and pieces of the remaining players are kept.</summary>
        public void SetPlayerCount(int count)
        {
            int clamped = Mathf.Clamp(count, PlayerManager.MinimumPlayers, PlayerManager.MaximumPlayers);
            if (busy || clamped == playerCount) return;
            playerCount = clamped;
            Refresh();
        }

        /// <summary>
        /// "Você vai jogar sozinho." for one player, "N jogadores no mesmo dispositivo." otherwise ("dispositivo": the
        /// game runs on tablets and phones and may reach other platforms).
        /// </summary>
        public static string CountMessage(int count) => count <= 1 ? "Você vai jogar sozinho." : count + " jogadores no mesmo dispositivo.";

        private void Refresh()
        {
            countLabel.text = CountMessage(playerCount);
            fewerButton.interactable = !busy && playerCount > PlayerManager.MinimumPlayers;
            moreButton.interactable = !busy && playerCount < PlayerManager.MaximumPlayers;
            // Only the participants that play are shown: the hidden name fields keep their text, so a player
            // removed and added again gets the same name back.
            for (int i = 0; i < nameInputs.Length; i++)
                nameInputs[i].transform.parent.gameObject.SetActive(i < playerCount);
            RefreshCountButtons();
            LayoutPlayerCards(true);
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
        public void SetBusy(bool value)
        {
            busy = value;
            startButton.interactable = backButton.interactable = !busy;
            fewerButton.interactable = !busy && playerCount > PlayerManager.MinimumPlayers;
            moreButton.interactable = !busy && playerCount < PlayerManager.MaximumPlayers;
            foreach (TMP_InputField input in nameInputs) input.interactable = !busy;
            SetCountButtonsBusy(busy);
            SetCardButtonsBusy(busy);
            SetDifficultyBusy(busy);
        }
    }
}
