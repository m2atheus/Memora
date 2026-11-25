using System.Collections.Generic;
using Memora.Models;
using Memora.Multiplayer;
using Memora.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.UI
{
    public sealed class PlayerSelectionUI : MonoBehaviour
    {
        [SerializeField] private GameSetupView view;
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField] private Button[] playerButtons;
        [SerializeField] private Image[] playerPortraits;
        [SerializeField] private GameObject picker;
        [SerializeField] private TMP_Text pickerTitle;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] choices;
        [SerializeField] private TMP_Text[] availability;
        [SerializeField] private Outline[] selectedOutlines;
        private readonly PieceSelection selection = new PieceSelection();
        /// <summary>
        /// Last piece of each slot, kept when the slot is removed: if the player is added back and that piece is
        /// still free, it is restored (exclusivity is still decided by <see cref="PieceSelection"/>).
        /// </summary>
        private readonly string[] remembered = new string[PlayerManager.MaximumPlayers];
        private int editingPlayer;
        private bool bound;
        public PieceSelection Selection => selection;
        public bool IsPickerOpen => picker != null && picker.activeSelf;
        public IReadOnlyList<string> ReadSelections() => selection.Selected;

        private void OnEnable()
        {
            if (view == null || catalog == null) return;
            view.PlayerCountChanged += OnCountChanged;
            if (!bound)
            {
                for (int i = 0; i < playerButtons.Length; i++)
                {
                    int player = i;
                    playerButtons[i].onClick.AddListener(() => Open(player));
                }
                for (int i = 0; i < choices.Length; i++)
                {
                    string character = PlayerCharacters.Ids[i];
                    choices[i].onClick.AddListener(() => Choose(character));
                }
                closeButton.onClick.AddListener(Close);
                bound = true;
            }
            OnCountChanged(view.PlayerCount);
            Close();
        }
        private void OnDisable() { if (view != null) view.PlayerCountChanged -= OnCountChanged; Close(); }
        private void OnCountChanged(int count)
        {
            // Players added back get their previous piece when nobody else has it.
            selection.SetPlayerCount(count, slot => slot < remembered.Length ? remembered[slot] : null);
            for (int i = 0; i < count; i++) Show(i);
            if (IsPickerOpen && editingPlayer >= count) Close();
            else if (IsPickerOpen) RefreshChoices();
        }

        /// <summary>Portrait and card colours of player <paramref name="player"/> from the current selection.</summary>
        private void Show(int player)
        {
            string character = selection.Selected[player];
            remembered[player] = character;
            playerPortraits[player].sprite = catalog.GetSprite(character);
            view.SetPlayerCharacter(player, character);
        }
        public void Open(int player)
        {
            if (player < 0 || player >= selection.Selected.Count) return;
            editingPlayer = player;
            pickerTitle.text = "Peça de " + view.GetPlayerName(player);
            picker.SetActive(true);
            RefreshChoices();
        }
        public bool Choose(string character)
        {
            if (!IsPickerOpen || !selection.TrySelect(editingPlayer, character)) return false;
            Memora.Audio.MemoraAudio.Play(Memora.Audio.Sfx.PiecePick);
            Show(editingPlayer);
            Close();
            return true;
        }
        public void Close() { if (picker != null) picker.SetActive(false); }
        private void RefreshChoices()
        {
            for (int i = 0; i < choices.Length; i++)
            {
                int owner = selection.OwnerOf(PlayerCharacters.Ids[i]);
                bool selected = owner == editingPlayer;
                choices[i].interactable = owner < 0 || selected;
                selectedOutlines[i].enabled = selected;
                availability[i].text = selected ? "Sua peça" : owner < 0 ? "Disponível" : "Com " + view.GetPlayerName(owner);
            }
        }
    }
}
