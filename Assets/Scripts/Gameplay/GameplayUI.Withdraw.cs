using System;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// "Desistir" confirmation: a small card above the pause menu, framed in the colour of the player who is about to
    /// leave, with their portrait, the question, what will happen, and "Cancelar" / "Desistir". Nothing changes until
    /// "Desistir" is confirmed here.
    /// </summary>
    public sealed partial class GameplayUI
    {
        /// <summary>"Desistir" was pressed in the pause menu (the owner checks it is possible, then asks to confirm).</summary>
        public event Action WithdrawRequested;
        /// <summary>The player confirmed the withdrawal.</summary>
        public event Action WithdrawConfirmed;

        private static readonly Vector2 ConfirmSize = new Vector2(700f, 400f);
        private GameObject confirmOverlay;
        private ModalAnimator confirmModal;
        private Image confirmFrame, confirmRing, confirmHalo, confirmPortrait;
        private TMP_Text confirmTitle, confirmDetail;
        private Button confirmCancel, confirmAccept;
        public bool WithdrawConfirmVisible => confirmModal != null ? confirmModal.IsShown : confirmOverlay != null && confirmOverlay.activeSelf;
        public string WithdrawConfirmText => WithdrawConfirmVisible ? confirmTitle.text + " " + confirmDetail.text : string.Empty;

        /// <summary>Own overlay just above the pause overlay, so it covers the pause menu while it is open.</summary>
        private void BuildWithdrawConfirm(RectTransform content)
        {
            Transform parent = pauseOverlay.transform.parent;
            confirmOverlay = new GameObject("WithdrawConfirmOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var overlayRect = (RectTransform)confirmOverlay.transform;
            overlayRect.SetParent(parent, false);
            overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            overlayRect.SetSiblingIndex(pauseOverlay.transform.GetSiblingIndex() + 1);
            Color dimColor = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            confirmOverlay.GetComponent<Image>().color = new Color(dimColor.r, dimColor.g, dimColor.b, .35f);

            confirmFrame = Panel("Panel", overlayRect, Vector2.zero, ConfirmSize, CardHeader);
            RectTransform panel = confirmFrame.rectTransform;
            AddShadow(confirmFrame, new Vector2(0f, -14f), .3f);
            Panel("Body", panel, Vector2.zero, ConfirmSize - new Vector2(20f, 20f), Pick(t => t.skyBody, new Color32(251, 249, 244, 255)));
            float top = ConfirmSize.y * .5f;
            // The player's portrait in a halo on the top edge, like the arrival medal.
            confirmRing = Picture("Ring", panel, ProceduralSprites.Circle, new Vector2(0f, top - 4f), new Vector2(128f, 128f));
            confirmHalo = Picture("Halo", panel, ProceduralSprites.Circle, new Vector2(0f, top - 4f), new Vector2(114f, 114f));
            confirmPortrait = Picture("Portrait", panel, null, new Vector2(0f, top), new Vector2(76f, 106f));
            confirmTitle = Label("Question", panel, new Vector2(0f, 46f), new Vector2(600f, 96f), 36f, titleFont, Ink, TextAlignmentOptions.Center);
            confirmTitle.text = "Tem certeza que deseja desistir da partida?";
            confirmTitle.fontSizeMin = 28f;
            confirmDetail = Label("Detail", panel, new Vector2(0f, -32f), new Vector2(600f, 60f), 24f, bodyFont, MutedInk, TextAlignmentOptions.Center);
            confirmDetail.richText = true;

            Sprite silver = theme != null ? theme.menuSilver != null ? theme.menuSilver : theme.buttonSilver : null;
            confirmCancel = Instantiate(saveExitButton, panel);
            confirmCancel.name = "CancelWithdrawButton";
            confirmCancel.onClick.RemoveAllListeners();
            confirmCancel.onClick.AddListener(HideWithdrawConfirm);
            confirmAccept = Instantiate(saveExitButton, panel);
            confirmAccept.name = "ConfirmWithdrawButton";
            confirmAccept.onClick.RemoveAllListeners();
            confirmAccept.onClick.AddListener(() => WithdrawConfirmed?.Invoke());
            float height = PillHeight(silver, 250f);
            float buttonsY = -top + 34f + height * .5f;
            UISkin.PillButton(confirmCancel, silver, panel, new Vector2(-145f, buttonsY), 250f, "Cancelar", titleFont, 30f, Ink, null);
            UISkin.PillButton(confirmAccept, silver, panel, new Vector2(145f, buttonsY), 250f, "Desistir", titleFont, 30f, QuitInk, null);
            confirmAccept.GetComponent<Image>().color = QuitTint;

            // Inactive before the animator is configured, so it fades and pops in like the other modals.
            confirmOverlay.SetActive(false);
            confirmModal = Modal(confirmOverlay, panel, content, Vector2.zero);
        }

        /// <summary>
        /// Asks the active player to confirm. <paramref name="consequence"/> says what happens next (e.g. who wins).
        /// </summary>
        public void ShowWithdrawConfirm(PlayerData player, string consequence)
        {
            // Never withdraw without the confirmation (no skin: the button simply does nothing).
            if (confirmOverlay == null || player == null) return;
            Color band = FrameTone(player.Color);
            confirmFrame.color = band;
            confirmRing.color = band;
            confirmHalo.color = Color.Lerp(player.Color, Color.white, .75f);
            confirmPortrait.sprite = catalog.GetSprite(player.CharacterId);
            confirmPortrait.enabled = confirmPortrait.sprite != null;
            confirmTitle.text = "Tem certeza que deseja desistir da partida?";
            confirmDetail.text = consequence;
            confirmModal.Show();
            if (isActiveAndEnabled) StartCoroutine(UIMotion.Pop(confirmPortrait.transform, .1f, .35f));
        }

        public void HideWithdrawConfirm()
        {
            if (confirmModal != null && confirmModal.IsShown) confirmModal.Hide();
        }
    }
}
