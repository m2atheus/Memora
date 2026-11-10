using Memora.Core;
using Memora.Levels;
using Memora.Models;
using TMPro;
using UnityEngine;

namespace Memora.UI
{
    /// <summary>Optional HUD labels. Subscribe on enable, unsubscribe on disable, refresh on return.</summary>
    [DisallowMultipleComponent]
    public sealed class UIManager : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private TMP_Text scoreLabel;
        [SerializeField] private TMP_Text stateLabel;
        [SerializeField] private TMP_Text levelLabel;
        [SerializeField] private TMP_Text currentPlayerLabel;

        public void Bind(GameManager source)
        {
            if (source == null) throw new System.ArgumentNullException(nameof(source));
            bool wasEnabled = enabled;
            enabled = false;
            gameManager = source;
            enabled = wasEnabled;
        }

        private void OnEnable()
        {
            if (gameManager == null)
            {
                Debug.LogError("UIManager requer uma referência a GameManager.", this);
                return;
            }
            gameManager.Scores.ScoreChanged += OnScoreChanged;
            gameManager.StateMachine.StateChanged += OnStateChanged;
            gameManager.Levels.LevelChanged += OnLevelChanged;
            gameManager.Players.TurnChanged += OnTurnChanged;
            OnScoreChanged(gameManager.Scores.Score);
            OnStateChanged(gameManager.StateMachine.CurrentState, gameManager.StateMachine.CurrentState);
            OnLevelChanged(gameManager.Levels.CurrentLevel, gameManager.Levels.CurrentIndex);
            OnTurnChanged(gameManager.Players.CurrentPlayer);
        }

        private void OnDisable()
        {
            if (gameManager == null)
                return;
            gameManager.Scores.ScoreChanged -= OnScoreChanged;
            gameManager.StateMachine.StateChanged -= OnStateChanged;
            gameManager.Levels.LevelChanged -= OnLevelChanged;
            gameManager.Players.TurnChanged -= OnTurnChanged;
        }

        private void OnScoreChanged(int score)
        {
            if (scoreLabel != null)
                scoreLabel.text = $"Pontos da equipe: {score}";
        }

        private void OnStateChanged(GameState previous, GameState current)
        {
            if (stateLabel == null)
                return;
            switch (current)
            {
                case GameState.MainMenu: stateLabel.text = "Menu"; break;
                case GameState.Preparing: stateLabel.text = "Preparação"; break;
                case GameState.Playing: stateLabel.text = "Em equipe!"; break;
                case GameState.Paused: stateLabel.text = "Pausa"; break;
                case GameState.Finished: stateLabel.text = "Concluído"; break;
            }
        }

        private void OnLevelChanged(LevelDefinition level, int index)
        {
            if (levelLabel != null)
                levelLabel.text = level != null ? $"Nível {index + 1}: {level.DisplayName}" : string.Empty;
        }

        private void OnTurnChanged(PlayerData player)
        {
            if (currentPlayerLabel != null)
                currentPlayerLabel.text = player != null ? $"Vez de {player.DisplayName}" : string.Empty;
        }
    }
}
