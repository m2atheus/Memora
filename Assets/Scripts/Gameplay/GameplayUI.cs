using System;
using System.Collections.Generic;
using Memora.Core;
using Memora.Models;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    public sealed class GameplayUI : MonoBehaviour
    {
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private TMP_Text activePlayerLabel, houseLabel, progressLabel, boardHint;
        [SerializeField] private Image activePortrait, progressFill;
        [SerializeField] private GameObject challengeOverlay, pauseOverlay, completionOverlay;
        [SerializeField] private TMP_Text challengeTitle, challengeInstructions, challengeFeedback, pauseFeedback;
        [SerializeField] private Button pauseButton, challengePauseButton, resumeButton, saveExitButton, finishExitButton;
        [SerializeField] private Image[] completionPortraits;
        [SerializeField] private TMP_Text[] completionNames;
        public event Action PauseRequested, ResumeRequested, ReturnRequested;
        public bool ChallengeVisible => challengeOverlay.activeSelf;
        public bool PauseVisible => pauseOverlay.activeSelf;
        public bool CompletionVisible => completionOverlay.activeSelf;
        private void Awake()
        {
            pauseButton.onClick.AddListener(() => PauseRequested?.Invoke());
            challengePauseButton.onClick.AddListener(() => PauseRequested?.Invoke());
            resumeButton.onClick.AddListener(() => ResumeRequested?.Invoke());
            saveExitButton.onClick.AddListener(() => ReturnRequested?.Invoke());
            finishExitButton.onClick.AddListener(() => ReturnRequested?.Invoke());
        }
        public void Refresh(GameManager game)
        {
            activePlayerLabel.text = game.Players.CurrentPlayer.DisplayName;
            activePortrait.sprite = catalog.GetSprite(game.Players.CurrentPlayer.CharacterId);
            houseLabel.text = $"Casa {game.Journey.CurrentHouse} de 15";
            progressLabel.text = $"{game.Journey.CompletedChallenges} de 15 desafios";
            progressFill.fillAmount = game.Journey.Progress;
        }
        public void ShowChallenge(GameManager game)
        {
            challengeTitle.text = "Desafio da casa " + game.Journey.CurrentHouse;
            challengeInstructions.text = game.Players.CurrentPlayer.DisplayName + ", encontre " + game.Journey.PairCount + " pares com a ajuda da equipe.";
            challengeOverlay.SetActive(true);
        }
        public void HideChallenge() => challengeOverlay.SetActive(false);
        public void ShowPaused(bool paused)
        {
            pauseOverlay.SetActive(paused);
            if (paused) pauseFeedback.text = "A equipe pode descansar. O desafio continua ao voltar.";
        }
        public void SetChallengeFeedback(string text) => challengeFeedback.text = text;
        public void SetBoardHint(string text) => boardHint.text = text;
        public void ShowError(string text)
        {
            pauseFeedback.text = text;
            boardHint.text = text;
            if (ChallengeVisible) challengeFeedback.text = text;
        }
        public void ShowCompletion(IReadOnlyList<PlayerData> players)
        {
            HideChallenge();
            ShowPaused(false);
            completionOverlay.SetActive(true);
            for (int i = 0; i < completionPortraits.Length; i++)
            {
                completionPortraits[i].transform.parent.gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                completionPortraits[i].sprite = catalog.GetSprite(players[i].CharacterId);
                completionNames[i].text = players[i].DisplayName;
            }
        }
    }
}
