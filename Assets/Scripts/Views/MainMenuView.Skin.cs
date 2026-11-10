using System.Collections;
using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// One-time restyle of the existing MainMenu objects (no new scene structure): the dark block becomes a light
    /// title card matching the gameplay pause, buttons keep their sprite proportions, the logo gets a tagline and a
    /// gentle float, and the panel slides in. Every object, name and reference used by the flow is preserved.
    /// </summary>
    public sealed partial class MainMenuView
    {
        // Content space of the menu canvas (1672x941 reference).
        private static readonly Vector2 CardSize = new Vector2(600f, 720f);
        private const float CardHeader = 116f;
        private static readonly Vector2 ConfirmSize = new Vector2(760f, 470f);
        private const float ConfirmHeader = 108f;

        private ModalAnimator confirmationModal;
        private RectTransform menuCard, logo, tagline;
        private Vector2 menuCardPosition, logoPosition;

        private void ApplySkin()
        {
            var card = feedbackLabel.transform.parent as RectTransform;
            Canvas canvas = feedbackLabel.canvas != null ? feedbackLabel.canvas.rootCanvas : null;
            if (card == null || canvas == null) return;
            var content = (RectTransform)card.parent;
            Sprite rounded = theme != null && theme.roundedPanel != null ? theme.roundedPanel
                : card.TryGetComponent(out Image cardImage) ? cardImage.sprite : null;
            TMP_FontAsset title = theme != null && theme.titleFont != null ? theme.titleFont : feedbackLabel.font;
            TMP_FontAsset body = theme != null && theme.bodyFont != null ? theme.bodyFont : feedbackLabel.font;
            Color ink = Pick(t => t.ink, new Color32(36, 70, 108, 255));
            Color chip = Pick(t => t.cardChip, new Color32(226, 239, 255, 255));
            Color greenOutline = Pick(t => t.greenOutline, new Color32(25, 110, 30, 255));
            Color navy = Pick(t => t.navyOutline, new Color32(20, 48, 120, 255));
            Color secondary = Pick(t => t.secondaryInk, new Color32(62, 96, 128, 255));

            // Light ambience behind the content: a few slow clouds and twinkles.
            var ambience = UISkin.NewRect("Ambience", canvas.transform, Vector2.zero, Vector2.zero);
            ambience.anchorMin = Vector2.zero; ambience.anchorMax = Vector2.one;
            ambience.SetSiblingIndex(content.GetSiblingIndex());
            ambience.gameObject.AddComponent<AmbientDecor>().Build(theme, null);

            // ---- Menu card: white rim, blue title band "Vamos jogar?", light body. ----
            menuCard = card;
            // Sky outline: same frame area as before (600x720) plus the blue stroke and white rim around it.
            card.sizeDelta = CardSize + Vector2.one * UISkin.SkyFrameInset * 2f;
            UISkin.SkyFrame(card, rounded, UISkin.SkyFrameInset + CardHeader, Pick(t => t.skyBody, new Color32(251, 249, 244, 255)),
                Pick(t => t.skyFrame, new Color32(36, 99, 196, 255)), Pick(t => t.skyFrameStroke, new Color32(20, 58, 135, 255)),
                theme != null ? theme.skyFrameShine : .2f, theme != null ? theme.starYellow : null, theme != null ? theme.starSmall : null, true,
                235f, Pick(t => t.skyRim, new Color32(236, 244, 255, 255)));
            chip = Pick(t => t.skyChip, new Color32(222, 234, 251, 255));
            Color skyOutline = Pick(t => t.skyTitleOutline, new Color32(16, 46, 112, 255));
            card.anchoredPosition = new Vector2(-82f, -6f);
            menuCardPosition = card.anchoredPosition;
            float band = UISkin.HeaderCenter(CardSize, CardHeader);
            TMP_Text heading = FindLabel(card, "MenuHeading");
            if (heading != null)
            {
                heading.gameObject.SetActive(true);
                heading.text = "Vamos jogar?";
                UISkin.Place(heading.rectTransform, card, new Vector2(0f, band + 2f), new Vector2(520f, 76f));
                UISkin.Style(heading, title, 48f, Color.white, TextAlignmentOptions.Center);
                UISkin.SetOutline(heading, skyOutline, .2f);
            }

            // Players chip replaces the small floating line above the buttons.
            Transform players = card.Find("LocalPlayers");
            if (players != null)
            {
                var playersRect = (RectTransform)players;
                UISkin.Place(playersRect, card, new Vector2(0f, 192f), new Vector2(500f, 52f));
                Image playersImage = players.GetComponent<Image>();
                if (playersImage != null)
                {
                    // The original strip artwork has "2 a 6" baked in, so only its shape is replaced.
                    playersImage.sprite = rounded; playersImage.type = Image.Type.Sliced; playersImage.preserveAspect = false;
                    playersImage.color = chip; playersImage.enabled = true;
                }
                TMP_Text playersLabel = players.GetComponentInChildren<TMP_Text>(true);
                if (playersLabel != null)
                {
                    UISkin.Place(playersLabel.rectTransform, playersRect, Vector2.zero, new Vector2(480f, 44f));
                    UISkin.Style(playersLabel, body, 22f, ink, TextAlignmentOptions.Center);
                }
            }

            // Buttons: pills at their own proportions, primary first, placed in the card (layout group off).
            var buttons = (RectTransform)newGameButton.transform.parent;
            if (buttons.TryGetComponent(out LayoutGroup layout)) layout.enabled = false;
            buttons.anchorMin = buttons.anchorMax = buttons.pivot = new Vector2(.5f, .5f);
            buttons.anchoredPosition = Vector2.zero; buttons.sizeDelta = CardSize;
            UISkin.PillButton(newGameButton, theme != null ? theme.menuGreen : null, buttons, new Vector2(0f, 82f), 452f, null, title, 50f, Color.white, greenOutline);
            UISkin.PillButton(continueButton, theme != null ? theme.menuBlue : null, buttons, new Vector2(0f, -52f), 452f, null, title, 50f, Color.white, navy);
            UISkin.PillButton(exitButton, theme != null ? theme.menuSilver : null, buttons, new Vector2(0f, -184f), 452f, null, title, 46f, ink, null);
            RefreshLabels();

            UISkin.Place(feedbackLabel.rectTransform, card, new Vector2(0f, -296f), new Vector2(520f, 44f));
            UISkin.Style(feedbackLabel, body, 22f, secondary, TextAlignmentOptions.Center);

            // ---- Logo + tagline on the left. ----
            Transform left = content.Find("LeftContent");
            Transform logoTransform = left != null ? left.Find("PackageMemoraLogo") : null;
            if (logoTransform != null)
            {
                logo = (RectTransform)logoTransform;
                logo.anchoredPosition = new Vector2(0f, 92f);
                logoPosition = logo.anchoredPosition;
                TMP_Text hint = FindLabel(card, "MenuHint");
                if (hint != null)
                {
                    hint.gameObject.SetActive(true);
                    hint.text = "Uma equipe. Muitas descobertas.";
                    UISkin.Place(hint.rectTransform, left, new Vector2(0f, -100f), new Vector2(760f, 60f));
                    UISkin.Style(hint, title, 34f, Color.white, TextAlignmentOptions.Center);
                    UISkin.SetOutline(hint, navy, .22f);
                    tagline = hint.rectTransform;
                }
            }

            // ---- Confirmation: same title card, buttons side by side. ----
            if (confirmationPanel.TryGetComponent(out Image dim)) dim.color = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            var confirmCard = (RectTransform)confirmationTitle.transform.parent;
            // Same deep-blue palette as the menu card it opens over.
            UISkin.HeaderCard(confirmCard, rounded, ConfirmSize, ConfirmHeader, Pick(t => t.skyFrame, new Color32(36, 99, 196, 255)),
                Pick(t => t.skyBody, new Color32(251, 249, 244, 255)), Pick(t => t.skyRim, new Color32(236, 244, 255, 255)));
            UISkin.Place(confirmationTitle.rectTransform, confirmCard, new Vector2(0f, UISkin.HeaderCenter(ConfirmSize, ConfirmHeader) + 2f), new Vector2(680f, 70f));
            UISkin.Style(confirmationTitle, title, 44f, Color.white, TextAlignmentOptions.Center);
            UISkin.SetOutline(confirmationTitle, skyOutline, .2f);
            UISkin.Place(confirmationMessage.rectTransform, confirmCard, new Vector2(0f, 18f), new Vector2(640f, 110f));
            UISkin.Style(confirmationMessage, body, 27f, ink, TextAlignmentOptions.Center);
            var actions = (RectTransform)cancelButton.transform.parent;
            if (actions.TryGetComponent(out LayoutGroup actionLayout)) actionLayout.enabled = false;
            UISkin.Place(actions, confirmCard, Vector2.zero, ConfirmSize);
            UISkin.PillButton(cancelButton, theme != null ? theme.menuSilver : null, actions, new Vector2(-170f, -142f), 300f, null, title, 32f, ink, null);
            UISkin.PillButton(confirmButton, theme != null ? theme.menuGreen : null, actions, new Vector2(170f, -142f), 300f, null, title, 34f, Color.white, greenOutline);
            confirmationModal = confirmationPanel.GetComponent<ModalAnimator>();
            if (confirmationModal == null) confirmationModal = confirmationPanel.AddComponent<ModalAnimator>();
            // The card is already scaled by the panel's own layout fitter, so the modal only fades.
            confirmationModal.Configure(null, null, theme != null ? theme.modalSeconds * .8f : .2f);
        }

        private IEnumerator Start()
        {
            if (menuCard == null) yield break;
            // The whole content already fades in (MenuEntrance); the card slides in and the logo pops gently.
            float seconds = .55f;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / seconds;
                menuCard.anchoredPosition = menuCardPosition + Vector2.right * (1f - UIMotion.EaseOutCubic(t)) * 70f;
                if (logo != null) logo.localScale = Vector3.one * Mathf.LerpUnclamped(.9f, 1f, UIMotion.EaseOutBack(Mathf.Clamp01(t * 1.2f)));
                if (tagline != null) tagline.anchoredPosition = new Vector2(0f, -100f - (1f - UIMotion.EaseOutCubic(Mathf.Clamp01((t - .25f) / .75f))) * 18f);
                yield return null;
            }
            menuCard.anchoredPosition = menuCardPosition;
            if (logo != null)
            {
                logo.localScale = Vector3.one;
                logo.anchoredPosition = logoPosition;
                logo.gameObject.AddComponent<IdleFloat>().Configure(6f, 4.2f, .008f);
            }
            if (tagline != null) tagline.anchoredPosition = new Vector2(0f, -100f);
        }

        private Color Pick(System.Func<GameplayTheme, Color> pick, Color fallback) => theme != null ? pick(theme) : fallback;

        private static TMP_Text FindLabel(Transform root, string name)
        {
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
                if (label.name == name) return label;
            return null;
        }
    }
}
