using Memora.Models;
using Memora.Multiplayer;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Pause menu ("Pausa"), built once at startup from Unity components and the individual sprites of
    /// <see cref="CelebrationSprites"/>:
    ///
    ///   PauseOverlay (soft dim, the board stays visible)
    ///   └ Panel ─ soft shadow, two-tone frame IN THE ACTIVE PIECE'S COLOUR, cream body
    ///     ├ HeaderClip ─ blue band (gradient + gloss) integrated into the panel's rounded top, pause icon + "Pausa"
    ///     ├ PauseFeedback ─ "Hora de respirar fundo! ..."
    ///     ├ PlayerCapsule ─ light-blue capsule: active character, "Vez de Nome" (or the name in solo), "Casa 4 de 15"
    ///     └ ResumeButton "Continuar" (green, play), SaveExitButton "Salvar e voltar ao menu" (light blue, save),
    ///       WithdrawButton "Desistir" (soft red, flag) ─ same width, height, radius, edge and shadow
    ///
    /// Only the outer frame follows the piece colour (<see cref="SetPausePlayer"/>, from the piece id chosen in the
    /// setup); the header stays blue and the buttons keep their own colours. One menu, tinted at every opening.
    /// The buttons keep their behaviour; the overlay fades and the panel pops in and out (ModalAnimator, unscaled
    /// time, so it animates while the match is paused).
    /// </summary>
    public sealed partial class GameplayUI
    {
        private const float PauseWidth = 640f, PauseFrame = 12f, PauseHeaderHeight = 96f;
        private const float PauseButtonWidth = 460f, PauseButtonHeight = 76f, PauseButtonGap = 14f, PauseButtonShadow = 10f;
        private const float PauseMessageHeight = 64f, PauseCapsuleWidth = 440f, PauseCapsuleHeight = 84f;
        /// <summary>Soft coral used by the "Desistir" confirmation's accept button.</summary>
        private static readonly Color QuitTint = new Color32(255, 205, 196, 255);
        private static readonly Color QuitInk = new Color32(168, 58, 48, 255);

        private Image pauseFrame, pauseFrameLight;
        private Button withdrawButton;
        /// <summary>Untouched copy of the scene's plain button, cloned by the other modals (arrival card, confirmation).</summary>
        private Button plainButtonTemplate;
        private TMP_Text pauseNameLabel, pauseHouseLabel;
        private string pauseNameText = string.Empty, pauseHouseText = string.Empty;

        /// <summary>Current colour of the pause card's outer frame (for checks and previews).</summary>
        public Color PauseFrameColor => pauseFrame != null ? pauseFrame.color : Color.clear;
        /// <summary>Frame colour used for a piece colour (light colours slightly deepened for contrast).</summary>
        public static Color PauseFrameTone(Color color) => FrameTone(color);
        /// <summary>The two lines of the player capsule ("Vez de Ana", "Casa 4 de 15").</summary>
        public string PausePlayerText => pauseNameLabel != null ? pauseNameLabel.text + " " + pauseHouseLabel.text : string.Empty;

        /// <summary>Height a pill button gets at <paramref name="width"/> (it keeps the sprite's proportions).</summary>
        private static float PillHeight(Sprite sprite, float width) => width / (sprite != null ? sprite.rect.width / sprite.rect.height : 4f);

        private static Color FrameTone(Color color)
        {
            float luminance = .2126f * color.r + .7152f * color.g + .0722f * color.b;
            return luminance > .6f ? Color.Lerp(color, Color.black, .16f) : color;
        }

        /// <summary>A fresh, plain button for other modals (active, no listeners).</summary>
        private Button ClonePlainButton(Transform parent)
        {
            Button button = Instantiate(plainButtonTemplate != null ? plainButtonTemplate : saveExitButton, parent);
            button.gameObject.SetActive(true);
            button.onClick.RemoveAllListeners();
            return button;
        }

        // =====================================================================================================
        // Build
        // =====================================================================================================

        private void BuildPause(RectTransform content)
        {
            // A soft dim: the board stays visible behind the menu.
            if (pauseOverlay.TryGetComponent(out Image dim)) dim.color = new Color32(16, 43, 73, 135);
            var panel = (RectTransform)pauseOverlay.transform.Find("Panel");
            plainButtonTemplate = Instantiate(saveExitButton, pauseOverlay.transform);
            plainButtonTemplate.name = "PlainButtonTemplate";
            plainButtonTemplate.gameObject.SetActive(false);

            if (panel.TryGetComponent(out Image own)) own.enabled = false;
            foreach (Shadow effect in panel.GetComponents<Shadow>()) effect.enabled = false;
            // Heights from the top: frame, header, message, capsule, three buttons, bottom margin, frame.
            const float pad = 20f, gapAfterMessage = 12f, gapAfterCapsule = 22f, bottom = 28f;
            float buttons = 3f * PauseButtonHeight + 2f * PauseButtonGap;
            float height = PauseFrame + PauseHeaderHeight + pad + PauseMessageHeight + gapAfterMessage + PauseCapsuleHeight
                + gapAfterCapsule + buttons + bottom + PauseFrame;
            panel.sizeDelta = new Vector2(PauseWidth, height);

            // Panel: a subtle soft shadow, the dynamic two-tone frame, the cream body.
            Layer("Shadow", panel, CelebrationSprites.SoftShadow, new Color(.05f, .1f, .22f, .28f), -20f, new Vector2(0f, -10f), 1f);
            pauseFrame = Layer("Frame", panel, CelebrationSprites.Rounded, CardHeader, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(46f));
            pauseFrameLight = Layer("FrameLight", panel, CelebrationSprites.Rounded, Color.Lerp(CardHeader, Color.white, .35f), 4f, Vector2.zero, CelebrationSprites.CornerMultiplier(42f));
            Layer("Body", panel, CelebrationSprites.Rounded, new Color32(255, 250, 238, 255), PauseFrame, Vector2.zero, CelebrationSprites.CornerMultiplier(34f));
            foreach (string layer in new[] { "Body", "FrameLight", "Frame", "Shadow" }) panel.Find(layer).SetAsFirstSibling();

            BuildPauseHeader(panel);
            float y = height * .5f - PauseFrame - PauseHeaderHeight - pad;

            Place(pauseFeedback.rectTransform, panel, new Vector2(0f, y - PauseMessageHeight * .5f), new Vector2(540f, PauseMessageHeight));
            Style(pauseFeedback, bodyFont, 25f, new Color32(30, 56, 110, 255), TextAlignmentOptions.Center);
            pauseFeedback.fontSizeMin = 20f;
            y -= PauseMessageHeight + gapAfterMessage;

            BuildPlayerCapsule(panel, y - PauseCapsuleHeight * .5f);
            y -= PauseCapsuleHeight + gapAfterCapsule;

            // The scene's old status label is not used any more (the capsule replaces it).
            withdrawButton = ClonePlainButton(panel);
            withdrawButton.name = "WithdrawButton";
            withdrawButton.onClick.AddListener(() => WithdrawRequested?.Invoke());
            Button[] order = { resumeButton, saveExitButton, withdrawButton };
            for (int i = 0; i < order.Length; i++)
            {
                Vector2 position = new Vector2(0f, y - PauseButtonHeight * .5f - i * (PauseButtonHeight + PauseButtonGap));
                switch (i)
                {
                    case 0:
                        StylePauseButton(order[i], panel, position, "Continuar", CelebrationSprites.Play, new Color32(28, 128, 40, 255),
                            new Color32(96, 210, 84, 255), true, Color.white, new Color32(22, 95, 18, 255), Color.white, new Color(1f, 1f, 1f, .55f), 36f);
                        break;
                    case 1:
                        StylePauseButton(order[i], panel, position, "Salvar e voltar ao menu", CelebrationSprites.Save, new Color32(52, 120, 222, 255),
                            new Color32(230, 241, 255, 255), false, new Color32(22, 52, 120, 255), null, new Color32(31, 63, 143, 255), new Color32(157, 185, 232, 255), 30f);
                        break;
                    default:
                        StylePauseButton(order[i], panel, position, "Desistir", CelebrationSprites.Flag, new Color32(200, 72, 66, 255),
                            new Color32(244, 128, 118, 255), true, Color.white, new Color32(150, 40, 36, 255), Color.white, new Color(1f, 1f, 1f, .5f), 32f);
                        break;
                }
            }

            pauseModal = Modal(pauseOverlay, panel, content, Vector2.zero);
        }

        /// <summary>
        /// Blue band clipped to the panel's rounded top (its lower corners are cut square by a RectMask2D, so it reads as
        /// part of the panel, not a sticker), a light gloss and a thin darker line underneath; a white pause badge and
        /// the white "Pausa" title, centred together.
        /// </summary>
        private void BuildPauseHeader(RectTransform panel)
        {
            RectTransform clip = NewRect("HeaderClip", panel, Vector2.zero, Vector2.zero);
            clip.anchorMin = new Vector2(0f, 1f); clip.anchorMax = new Vector2(1f, 1f);
            clip.offsetMin = new Vector2(PauseFrame, -PauseFrame - PauseHeaderHeight);
            clip.offsetMax = new Vector2(-PauseFrame, -PauseFrame);
            clip.gameObject.AddComponent<RectMask2D>();
            Image band = Layer("Band", clip, CelebrationSprites.RoundedGradient, new Color32(66, 146, 255, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(34f));
            band.rectTransform.offsetMin = new Vector2(0f, -40f);
            Image gloss = Layer("Gloss", clip, CelebrationSprites.RoundedGloss, Color.white, 4f, Vector2.zero, CelebrationSprites.CornerMultiplier(30f));
            gloss.rectTransform.offsetMin = new Vector2(4f, -40f);
            gloss.color = new Color(1f, 1f, 1f, .8f);
            Image line = Panel("Line", clip, Vector2.zero, Vector2.zero, new Color32(25, 78, 178, 110));
            line.sprite = null; line.type = Image.Type.Simple;
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(.5f, 0f);
            line.rectTransform.anchoredPosition = Vector2.zero; line.rectTransform.sizeDelta = new Vector2(0f, 3f);

            TMP_Text title = FindLabel(panel, "PauseTitle");
            float titleWidth = 150f;
            if (title != null)
            {
                title.text = "Pausa";
                Style(title, titleFont, 54f, Color.white, TextAlignmentOptions.Center);
                title.textWrappingMode = TextWrappingModes.NoWrap;
                Outline(title, new Color32(14, 46, 120, 255), .24f);
                MemoraPanelStyle.Underlay(title, new Color32(8, 30, 95, 200));
                titleWidth = Mathf.Min(260f, title.GetPreferredValues("Pausa").x + 8f);
            }
            // Badge + title centred as one group, with 16 units between them.
            const float badge = 52f, gap = 16f;
            float groupLeft = -(badge + gap + titleWidth) * .5f;
            float centerY = -PauseHeaderHeight * .5f + 2f;
            Image icon = Picture("PauseIcon", clip, ProceduralSprites.Circle, Vector2.zero, new Vector2(badge, badge));
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(groupLeft + badge * .5f, centerY);
            icon.color = Color.white;
            for (int i = 0; i < 2; i++)
            {
                Image bar = Panel("Bar" + i, icon.rectTransform, new Vector2(-7f + i * 14f, 0f), new Vector2(9f, 24f), new Color32(40, 112, 226, 255));
                bar.sprite = CelebrationSprites.Rounded; bar.type = Image.Type.Sliced;
                bar.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(4.5f);
            }
            if (title != null)
            {
                Place(title.rectTransform, clip, Vector2.zero, new Vector2(titleWidth + 20f, 70f));
                title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f, 1f);
                title.rectTransform.anchoredPosition = new Vector2(groupLeft + badge + gap + titleWidth * .5f, centerY + 2f);
            }
        }

        /// <summary>Light-blue capsule: the active character (original colours and proportions), the name and the house.</summary>
        private void BuildPlayerCapsule(RectTransform panel, float centerY)
        {
            RectTransform capsule = NewRect("PlayerCapsule", panel, new Vector2(0f, centerY), new Vector2(PauseCapsuleWidth, PauseCapsuleHeight));
            float radius = PauseCapsuleHeight * .5f;
            Layer("Edge", capsule, CelebrationSprites.Rounded, new Color32(178, 206, 240, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            Layer("Fill", capsule, CelebrationSprites.Rounded, new Color32(226, 238, 252, 255), 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - 2.5f));
            Image gloss = Layer("Gloss", capsule, CelebrationSprites.RoundedGloss, Color.white, 2.5f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - 2.5f));
            gloss.color = new Color(1f, 1f, 1f, .5f);
            float left = -PauseCapsuleWidth * .5f;
            pausePortrait = Picture("Portrait", capsule, null, new Vector2(left + 58f, 2f), new Vector2(50f, 70f));
            Image divider = Panel("Divider", capsule, new Vector2(left + 102f, 0f), new Vector2(3f, 48f), new Color32(170, 196, 232, 255));
            divider.sprite = null; divider.type = Image.Type.Simple;
            float textLeft = left + 120f, textRight = PauseCapsuleWidth * .5f - 28f;
            float textX = (textLeft + textRight) * .5f, textWidth = textRight - textLeft;
            pauseNameLabel = Label("PlayerName", capsule, new Vector2(textX, 13f), new Vector2(textWidth, 38f), 30f, titleFont, new Color32(22, 52, 120, 255), TextAlignmentOptions.MidlineLeft);
            pauseNameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            pauseNameLabel.fontSizeMin = 22f;
            pauseHouseLabel = Label("PlayerHouse", capsule, new Vector2(textX, -18f), new Vector2(textWidth, 30f), 22f, bodyFont, new Color32(52, 92, 168, 255), TextAlignmentOptions.MidlineLeft);
            pauseHouseLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>
        /// One construction for the three buttons (same width, height, radius, edge and shadow): a soft shadow in the
        /// edge colour (the button's own image, which also keeps the click area), the coloured edge, the fill (a gentle
        /// gradient for the saturated ones), a gloss, the icon, a thin divider and the label. Pressed/disabled tints act
        /// on the fill; the menu's hover/press scale gives the micro-interaction.
        /// </summary>
        private void StylePauseButton(Button button, RectTransform parent, Vector2 position, string text, Sprite icon, Color edge, Color fill,
            bool gradient, Color ink, Color? inkOutline, Color iconColor, Color dividerColor, float fontSize)
            => StyleLayeredButton(button, parent, position, new Vector2(PauseButtonWidth, PauseButtonHeight), text, icon, edge, fill, gradient,
                ink, inkOutline, iconColor, dividerColor, fontSize);

        /// <summary>
        /// The layered button of the pause menu at any size (<paramref name="size"/> is the visible pill; the button's
        /// rect adds the shadow margin around it). Used by the pause menu and the "Desistir" confirmation.
        /// </summary>
        private void StyleLayeredButton(Button button, RectTransform parent, Vector2 position, Vector2 size, string text, Sprite icon, Color edge,
            Color fill, bool gradient, Color ink, Color? inkOutline, Color iconColor, Color dividerColor, float fontSize)
        {
            var rect = (RectTransform)button.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            float m = PauseButtonShadow;
            rect.sizeDelta = size + Vector2.one * m * 2f;
            rect.anchoredPosition = position;
            rect.localScale = Vector3.one;
            if (button.TryGetComponent(out LayoutElement element)) element.ignoreLayout = true;
            // Flat uGUI shadows/outlines copy the whole mesh in one dark colour: never used here.
            foreach (Shadow effect in button.GetComponents<Shadow>()) Destroy(effect);
            Image image = button.GetComponent<Image>();
            image.sprite = CelebrationSprites.SoftShadow; image.type = Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = 2f;
            image.color = new Color(edge.r * .55f, edge.g * .55f, edge.b * .55f, .28f);
            image.raycastTarget = true;
            float radius = size.y * .5f;
            Image edgeImage = Layer("Edge", rect, CelebrationSprites.Rounded, edge, m, new Vector2(0f, 2f), CelebrationSprites.CornerMultiplier(radius));
            Image fillImage = Layer("Fill", rect, gradient ? CelebrationSprites.RoundedGradient : CelebrationSprites.Rounded, fill, m + 3f, new Vector2(0f, 2f), CelebrationSprites.CornerMultiplier(radius - 3f));
            Image gloss = Layer("Gloss", rect, CelebrationSprites.RoundedGloss, Color.white, m + 3f, new Vector2(0f, 2f), CelebrationSprites.CornerMultiplier(radius - 3f));
            gloss.color = new Color(1f, 1f, 1f, gradient ? .7f : .85f);
            edgeImage.transform.SetSiblingIndex(0);
            fillImage.transform.SetSiblingIndex(1);
            gloss.transform.SetSiblingIndex(2);
            float left = -size.x * .5f;
            Image iconImage = Picture("Icon", rect, icon, new Vector2(left + 52f, 3f), new Vector2(40f, 40f));
            iconImage.color = iconColor;
            Image divider = Panel("Divider", rect, new Vector2(left + 90f, 2f), new Vector2(3f, 40f), dividerColor);
            divider.sprite = null; divider.type = Image.Type.Simple;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = text;
                float textLeft = left + 90f + 18f, textRight = size.x * .5f - 26f;
                Place(label.rectTransform, rect, new Vector2((textLeft + textRight) * .5f, 4f), new Vector2(textRight - textLeft, 54f));
                Style(label, titleFont, fontSize, ink, TextAlignmentOptions.Center);
                label.fontSizeMin = 22f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                foreach (Shadow legacy in label.GetComponents<Shadow>()) legacy.enabled = false;
                if (inkOutline.HasValue)
                {
                    Outline(label, inkOutline.Value, .24f);
                    MemoraPanelStyle.Underlay(label, Color.Lerp(inkOutline.Value, Color.black, .3f));
                }
                else Outline(label, Color.clear, 0f);
                label.transform.SetAsLastSibling();
            }
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.86f, .89f, .93f);
            colors.disabledColor = new Color(.74f, .76f, .8f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = .08f;
            button.colors = colors;
            button.transition = Selectable.Transition.ColorTint;
            button.targetGraphic = fillImage;
            if (button.GetComponent<MenuButtonFeedback>() == null) button.gameObject.AddComponent<MenuButtonFeedback>();
        }

        // =====================================================================================================
        // Data
        // =====================================================================================================

        /// <summary>
        /// Colours the OUTER FRAME after the piece of the player whose turn it is, read from the piece id chosen in the
        /// setup (very light colours such as yellow are deepened a little; the inner rim is a lighter tone of it). The
        /// header stays blue and the buttons keep their colours. Null (no player) restores the default blue.
        /// </summary>
        public void SetPausePlayer(PlayerData player)
        {
            Color piece = player == null ? CardHeader
                : PlayerCharacters.IsValid(player.CharacterId) ? PlayerCharacters.Color(player.CharacterId) : player.Color;
            Color tone = FrameTone(piece);
            if (pauseFrame != null) pauseFrame.color = tone;
            if (pauseFrameLight != null) pauseFrameLight.color = Color.Lerp(tone, Color.white, .35f);
        }

        /// <summary>"Desistir" is enabled only when the active player can leave right now (e.g. not while a piece walks).</summary>
        public void SetWithdrawAvailable(bool available)
        {
            if (withdrawButton != null) withdrawButton.interactable = available;
        }

        /// <summary>Fills the player capsule with the HUD's active player (portrait, name line and house line).</summary>
        private void RefreshPauseCapsule()
        {
            if (pauseNameLabel != null) pauseNameLabel.text = pauseNameText;
            if (pauseHouseLabel != null) pauseHouseLabel.text = pauseHouseText;
            if (pausePortrait != null) { pausePortrait.sprite = activePortrait.sprite; pausePortrait.enabled = pausePortrait.sprite != null; }
        }
    }
}
