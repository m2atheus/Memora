using Memora.Core;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Controllers
{
    [DisallowMultipleComponent]
    public sealed class GameplayPrototypeController : MonoBehaviour, IMenuScreen
    {
        [SerializeField] private UIManager hud;
        [SerializeField] private TMP_Text playersLabel;
        [SerializeField] private TMP_Text feedbackLabel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private Button backButton;
        private MenuSession session;

        private void OnEnable() => backButton.onClick.AddListener(Back);
        private void OnDisable() => backButton.onClick.RemoveListener(Back);

        public void Initialize(MenuSession source)
        {
            session = source;
            hud.Bind(source.Game);
            hud.enabled = true;
            var names = new System.Collections.Generic.List<string>();
            foreach (var player in source.Game.Players.Players)
                names.Add($"{names.Count + 1}. {player.DisplayName}");
            playersLabel.text = string.Join("\n", names);
            titleLabel.text = "Sua equipe\nestá pronta!";
            feedbackLabel.text = "Sua equipe foi salva. Use Continuar no menu para retomá-la depois.";
        }

        private void Back()
        {
            if (session == null) return;
            if (session.TryReturnToMenu(out string error)) backButton.interactable = false;
            else ShowError(error);
        }
        public void ShowError(string message) { backButton.interactable = true; feedbackLabel.text = message; }
    }
}
