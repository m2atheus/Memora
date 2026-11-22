using System;
using System.Collections;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// "Desistir" confirmation, a friendly alert above the pause menu, built from Unity components and the sprites of
    /// <see cref="CelebrationSprites"/> (no image of the reference, no text in any sprite):
    ///
    ///   WithdrawConfirmOverlay (soft dim over the paused game)
    ///   └ Panel ─ soft shadow, two-tone coral frame, cream body
    ///     ├ Medallion ─ white halo, coral ring, pale-pink disc and the leaving player's own character, with a
    ///     │             little yellow burst on each side
    ///     ├ Question ─ "Tem certeza que deseja desistir da partida?" (navy, two lines, a burst on each side)
    ///     ├ Consequence ─ pale-pink capsule with what happens next (dynamic: who wins, the others go on, solo ends)
    ///     └ CancelWithdrawButton "Cancelar" (light blue, X) | ConfirmWithdrawButton "Desistir" (coral red, flag)
    ///       ─ same size and construction as the pause menu buttons
    ///
    /// Nothing changes until "Desistir" is pressed here; "Cancelar" just closes it and the pause menu is back.
    /// </summary>
    public sealed partial class GameplayUI
    {
        /// <summary>"Desistir" was pressed in the pause menu (the owner checks it is possible, then asks to confirm).</summary>
        public event Action WithdrawRequested;
        /// <summary>The player confirmed the withdrawal.</summary>
        public event Action WithdrawConfirmed;

        private const float ConfirmWidth = 760f, ConfirmFrame = 14f, ConfirmMedallion = 156f;
        private const float ConfirmButtonWidth = 300f, ConfirmButtonHeight = 76f, ConfirmButtonGap = 24f;
        private static readonly Color ConfirmCoral = new Color32(238, 82, 82, 255);
        private static readonly Color ConfirmCoralLight = new Color32(255, 150, 146, 255);
        private static readonly Color ConfirmNavy = new Color32(22, 52, 120, 255);

        private GameObject confirmOverlay;
        private ModalAnimator confirmModal;
        private RectTransform confirmMedallion;
        private Image confirmPortrait, confirmFrame, confirmFrameLight, confirmRing, confirmInner;
        private TMP_Text confirmTitle, confirmDetail;
        private Button confirmCancel, confirmAccept;
        private Coroutine confirmMotion;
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
            // A soft dim on top of the pause's own dim: the board stays visible behind.
            confirmOverlay.GetComponent<Image>().color = new Color32(16, 43, 73, 80);

            // Heights from the top edge: question, consequence capsule, buttons.
            const float questionCenter = 130f, questionHeight = 100f, capsuleCenter = 238f, capsuleHeight = 80f;
            float buttonsCenter = capsuleCenter + capsuleHeight * .5f + 26f + ConfirmButtonHeight * .5f;
            float height = buttonsCenter + ConfirmButtonHeight * .5f + 30f + ConfirmFrame;
            float top = height * .5f;
            RectTransform panel = NewRect("Panel", overlayRect, Vector2.zero, new Vector2(ConfirmWidth, height));

            // Panel: soft shadow, coral frame with a lighter inner rim, cream body.
            Layer("Shadow", panel, CelebrationSprites.SoftShadow, new Color(.35f, .05f, .08f, .25f), -20f, new Vector2(0f, -10f), 1f);
            // Frame colours are set when the modal opens: the leaving player's piece colour (coral until then).
            confirmFrame = Layer("Frame", panel, CelebrationSprites.Rounded, ConfirmCoral, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(50f));
            confirmFrameLight = Layer("FrameLight", panel, CelebrationSprites.Rounded, ConfirmCoralLight, 4f, Vector2.zero, CelebrationSprites.CornerMultiplier(46f));
            Layer("Body", panel, CelebrationSprites.Rounded, new Color32(255, 250, 240, 255), ConfirmFrame, Vector2.zero, CelebrationSprites.CornerMultiplier(36f));

            // Medallion on the top edge: white halo, coral ring, pale-pink disc, the player's character.
            confirmMedallion = NewRect("Medallion", panel, new Vector2(0f, top + 4f), new Vector2(ConfirmMedallion, ConfirmMedallion));
            Picture("Halo", confirmMedallion, ProceduralSprites.Glow, Vector2.zero, Vector2.one * (ConfirmMedallion + 70f)).color = new Color(1f, .86f, .5f, .45f);
            Picture("Rim", confirmMedallion, ProceduralSprites.Circle, Vector2.zero, Vector2.one * ConfirmMedallion).color = Color.white;
            confirmRing = Picture("Ring", confirmMedallion, ProceduralSprites.Circle, Vector2.zero, Vector2.one * (ConfirmMedallion - 8f));
            confirmRing.color = ConfirmCoral;
            confirmInner = Picture("Inner", confirmMedallion, ProceduralSprites.Circle, Vector2.zero, Vector2.one * (ConfirmMedallion - 26f));
            confirmInner.color = new Color32(255, 228, 228, 255);
            confirmPortrait = Picture("Portrait", confirmMedallion, null, new Vector2(0f, 4f), new Vector2(84f, 116f));
            for (int side = -1; side <= 1; side += 2)
            {
                Image burst = Picture(side < 0 ? "BurstLeft" : "BurstRight", confirmMedallion, CelebrationSprites.Burst,
                    new Vector2(side * (ConfirmMedallion * .5f + 40f), 6f), new Vector2(64f, 64f));
                burst.rectTransform.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
            }

            // The question: strong, navy, centred on two lines, with a small burst on each side.
            confirmTitle = Label("Question", panel, new Vector2(0f, top - questionCenter), new Vector2(560f, questionHeight), 40f, titleFont, ConfirmNavy, TextAlignmentOptions.Center);
            confirmTitle.text = "Tem certeza que deseja desistir da partida?";
            confirmTitle.fontSizeMin = 30f;
            confirmTitle.textWrappingMode = TextWrappingModes.Normal;
            confirmTitle.lineSpacing = -6f;
            for (int side = -1; side <= 1; side += 2)
            {
                Image burst = Picture(side < 0 ? "QuestionBurstLeft" : "QuestionBurstRight", panel, CelebrationSprites.Burst,
                    new Vector2(side * 316f, top - questionCenter), new Vector2(50f, 50f));
                burst.rectTransform.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
            }

            // Consequence capsule (pale pink, soft edge), text set when the modal opens.
            RectTransform capsule = NewRect("Consequence", panel, new Vector2(0f, top - capsuleCenter), new Vector2(640f, capsuleHeight));
            float radius = capsuleHeight * .5f;
            Layer("Edge", capsule, CelebrationSprites.Rounded, new Color32(248, 200, 200, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            Layer("Fill", capsule, CelebrationSprites.Rounded, new Color32(255, 230, 230, 255), 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - 2.5f));
            confirmDetail = Label("Detail", capsule, new Vector2(0f, 1f), new Vector2(580f, capsuleHeight - 12f), 26f, bodyFont, ConfirmNavy, TextAlignmentOptions.Center);
            confirmDetail.fontSizeMin = 20f;
            confirmDetail.richText = true;
            confirmDetail.textWrappingMode = TextWrappingModes.Normal;

            // Buttons: same construction as the pause menu's, side by side, same size.
            confirmCancel = ClonePlainButton(panel);
            confirmCancel.name = "CancelWithdrawButton";
            confirmCancel.onClick.AddListener(HideWithdrawConfirm);
            confirmAccept = ClonePlainButton(panel);
            confirmAccept.name = "ConfirmWithdrawButton";
            confirmAccept.onClick.AddListener(() => WithdrawConfirmed?.Invoke());
            var size = new Vector2(ConfirmButtonWidth, ConfirmButtonHeight);
            float x = (ConfirmButtonWidth + ConfirmButtonGap) * .5f, y = top - buttonsCenter;
            StyleLayeredButton(confirmCancel, panel, new Vector2(-x, y), size, "Cancelar", CelebrationSprites.Close, new Color32(52, 120, 222, 255),
                new Color32(230, 241, 255, 255), false, ConfirmNavy, null, new Color32(31, 63, 143, 255), new Color32(157, 185, 232, 255), 32f);
            StyleLayeredButton(confirmAccept, panel, new Vector2(x, y), size, "Desistir", CelebrationSprites.Flag, new Color32(196, 52, 52, 255),
                new Color32(244, 92, 88, 255), true, Color.white, new Color32(140, 28, 28, 255), Color.white, new Color(1f, 1f, 1f, .55f), 32f);

            // Inactive before the animator is configured, so it fades and pops in like the other modals. The medallion
            // rises above the panel, so the whole card sits a little lower to stay centred.
            confirmOverlay.SetActive(false);
            confirmModal = Modal(confirmOverlay, panel, content, new Vector2(0f, -ConfirmMedallion * .25f));
        }

        /// <summary>
        /// Asks the active player to confirm. <paramref name="consequence"/> says what happens next (rich text: the
        /// winner's name in bold). The medallion shows the leaving player's own character.
        /// </summary>
        public void ShowWithdrawConfirm(PlayerData player, string consequence)
        {
            // Never withdraw without the confirmation (no skin: the button simply does nothing).
            if (confirmOverlay == null || player == null) return;
            confirmPortrait.sprite = catalog.GetSprite(player.CharacterId);
            confirmPortrait.enabled = confirmPortrait.sprite != null;
            // Outline in the colour of the leaving player's piece (from its id, as in the pause menu): the outer frame
            // and the medallion ring in the piece tone (light colours slightly deepened), the inner rim a lighter tone,
            // the medallion's disc a pale tint. Buttons and texts keep their colours.
            Color piece = Memora.Multiplayer.PlayerCharacters.IsValid(player.CharacterId)
                ? Memora.Multiplayer.PlayerCharacters.Color(player.CharacterId) : player.Color;
            Color tone = FrameTone(piece);
            confirmFrame.color = tone;
            confirmFrameLight.color = Color.Lerp(tone, Color.white, .35f);
            confirmRing.color = tone;
            confirmInner.color = Color.Lerp(piece, Color.white, .84f);
            confirmTitle.text = "Tem certeza que deseja desistir da partida?";
            confirmDetail.text = consequence;
            confirmModal.Show();
            if (confirmMotion != null) StopCoroutine(confirmMotion);
            if (isActiveAndEnabled) confirmMotion = StartCoroutine(AnimateConfirm());
        }

        public void HideWithdrawConfirm()
        {
            if (confirmModal != null && confirmModal.IsShown) confirmModal.Hide();
        }

        /// <summary>The medallion drops in with a small bounce; the bursts beside it pulse gently while the card is up.</summary>
        private IEnumerator AnimateConfirm()
        {
            confirmMedallion.localScale = Vector3.one * .6f;
            yield return UIMotion.Tween(.38f, t => confirmMedallion.localScale = Vector3.one * Mathf.LerpUnclamped(.6f, 1f, UIMotion.EaseOutBack(t, 1.8f)));
            Transform left = confirmMedallion.Find("BurstLeft"), right = confirmMedallion.Find("BurstRight");
            for (float time = 0f; WithdrawConfirmVisible; time += Time.unscaledDeltaTime)
            {
                float pulse = 1f + .08f * Mathf.Sin(time * 4f);
                if (left != null) left.localScale = new Vector3(pulse, pulse, 1f);
                if (right != null) right.localScale = new Vector3(-pulse, pulse, 1f);
                yield return null;
            }
            confirmMotion = null;
        }
    }
}
