using System.Collections;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Individual arrival card (multiplayer, someone still on the way): a short medal card over the board, with the
    /// player's portrait, their placement ("Você chegou em 1º lugar!") and who plays next. It closes by itself after a
    /// few seconds (or with "Continuar"), and the match goes on. The end-of-match screen lives in GameplayUI.EndGame.cs.
    /// The fonts' static atlases have no "º", so ordinals are written as 1<sup>o</sup> (same look, existing glyphs).
    /// </summary>
    public sealed partial class GameplayUI
    {
        public static string Ordinal(int placement) => placement + "<sup>o</sup>";
        public static string PlacementText(int placement) => Ordinal(placement) + " lugar";
        // ---------- individual arrival ----------
        private static readonly Vector2 ArrivalSize = new Vector2(800f, 440f);
        private GameObject arrivalOverlay;
        private ModalAnimator arrivalModal;
        private RectTransform arrivalPanel;
        private Image arrivalFrame, arrivalHalo, arrivalRing, arrivalPortrait, arrivalGlow;
        private Medal arrivalMedal;
        private TMP_Text arrivalTitle, arrivalMessage, arrivalNote;
        private Button arrivalContinue;
        private Coroutine arrivalMotion;
        public bool ArrivalVisible => arrivalModal != null ? arrivalModal.IsShown : arrivalOverlay != null && arrivalOverlay.activeSelf;
        /// <summary>Title and message of the arrival card (placements in rich text).</summary>
        public string ArrivalText => ArrivalVisible ? arrivalTitle.text + " " + arrivalMessage.text : string.Empty;
        /// <summary>Placement shown by the arrival card, 0 when it is closed.</summary>
        public int ArrivalPlacement { get; private set; }

        private sealed class Medal
        {
            public RectTransform root;
            public Image rim, disc, shine, icon;
            public TMP_Text label;
        }

        // ---------- palette ----------
        private Color SoftGold => new Color32(255, 244, 212, 255);
        private Color DeepInk => Pick(t => t.frameDeep, new Color32(29, 78, 158, 255));
        private Color RibbonBlue => Pick(t => t.frame, new Color32(47, 123, 224, 255));

        private Color MedalColor(int placement)
        {
            switch (placement)
            {
                case 1: return Gold;
                case 2: return new Color32(196, 208, 224, 255);
                case 3: return new Color32(226, 150, 92, 255);
                case 0: return new Color32(178, 187, 201, 255); // withdrew: a quiet grey medal
                default: return Pick(t => t.skyAccent, new Color32(43, 112, 206, 255));
            }
        }

        /// <summary>Round medal: darker rim, coloured disc with a soft shine, and the placement (or an icon).</summary>
        private Medal BuildMedal(string name, Transform parent, float size)
        {
            var medal = new Medal();
            medal.rim = Picture(name, parent, ProceduralSprites.Circle, Vector2.zero, new Vector2(size, size));
            medal.root = medal.rim.rectTransform;
            AddShadow(medal.rim, new Vector2(0f, -3f), .25f);
            medal.disc = Picture("Disc", medal.root, ProceduralSprites.Circle, Vector2.zero, new Vector2(size - 8f, size - 8f));
            medal.shine = Picture("Shine", medal.root, ProceduralSprites.Circle, new Vector2(-size * .16f, size * .17f), new Vector2(size * .34f, size * .22f));
            medal.shine.color = new Color(1f, 1f, 1f, .38f);
            medal.icon = Picture("Icon", medal.root, theme != null ? theme.starWhite != null ? theme.starWhite : theme.starYellow : null, Vector2.zero, new Vector2(size * .58f, size * .58f));
            medal.icon.gameObject.SetActive(false);
            medal.label = Label("Placement", medal.root, new Vector2(0f, 1f), new Vector2(size, size * .7f), size * .44f, titleFont, Color.white, TextAlignmentOptions.Center);
            medal.label.richText = true;
            medal.label.textWrappingMode = TextWrappingModes.NoWrap;
            return medal;
        }

        private void SetMedal(Medal medal, int placement, bool icon)
        {
            Color color = MedalColor(placement);
            medal.disc.color = color;
            medal.rim.color = Color.Lerp(color, Color.black, .22f);
            bool useIcon = icon && medal.icon.sprite != null;
            medal.icon.gameObject.SetActive(useIcon);
            medal.label.gameObject.SetActive(!useIcon);
            medal.label.text = placement > 0 ? Ordinal(placement) : "-";
            Outline(medal.label, Color.Lerp(color, Color.black, .55f), .26f);
        }

        /// <summary>
        /// Arrival card, its own overlay: a light dim (the board stays visible behind), placed just under the pause
        /// overlay so pausing still covers it.
        /// </summary>
        private void BuildArrival(RectTransform content)
        {
            Transform parent = completionOverlay.transform.parent;
            arrivalOverlay = new GameObject("ArrivalOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var overlayRect = (RectTransform)arrivalOverlay.transform;
            overlayRect.SetParent(parent, false);
            overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            overlayRect.SetSiblingIndex(pauseOverlay.transform.parent == parent ? pauseOverlay.transform.GetSiblingIndex() : parent.childCount - 1);
            Image dim = arrivalOverlay.GetComponent<Image>();
            Color dimColor = Pick(t => t.dim, new Color32(16, 43, 73, 165));
            dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, .42f);

            arrivalFrame = Panel("Panel", overlayRect, Vector2.zero, ArrivalSize, RibbonBlue);
            arrivalPanel = arrivalFrame.rectTransform;
            AddShadow(arrivalFrame, new Vector2(0f, -14f), .3f);
            Panel("Body", arrivalPanel, Vector2.zero, ArrivalSize - new Vector2(20f, 20f), Pick(t => t.panelBody, Color.white));
            float top = ArrivalSize.y * .5f;
            if (theme != null && theme.rays != null)
                Picture("Rays", arrivalPanel, theme.rays, new Vector2(0f, top + 34f), new Vector2(300f, 184f)).color = new Color(1f, 1f, 1f, .9f);
            arrivalGlow = Picture("Glow", arrivalPanel, ProceduralSprites.Glow, new Vector2(0f, top), new Vector2(230f, 230f));
            arrivalGlow.color = new Color(1f, .86f, .36f, .6f);
            arrivalMedal = BuildMedal("Medal", arrivalPanel, 118f);
            arrivalMedal.root.anchoredPosition = new Vector2(0f, top - 4f);

            // Portrait in a halo of the player's colour on the left, the words on the right.
            arrivalRing = Picture("Ring", arrivalPanel, ProceduralSprites.Circle, new Vector2(-240f, -32f), new Vector2(196f, 196f));
            arrivalHalo = Picture("Halo", arrivalPanel, ProceduralSprites.Circle, new Vector2(-240f, -32f), new Vector2(180f, 180f));
            arrivalPortrait = Picture("Portrait", arrivalPanel, null, new Vector2(-240f, -26f), new Vector2(120f, 166f));
            arrivalTitle = Label("Title", arrivalPanel, new Vector2(92f, 58f), new Vector2(520f, 62f), 44f, titleFont, Ink, TextAlignmentOptions.Center);
            arrivalTitle.textWrappingMode = TextWrappingModes.NoWrap;
            arrivalTitle.fontSizeMin = 30f;
            arrivalMessage = Label("Message", arrivalPanel, new Vector2(92f, -6f), new Vector2(520f, 76f), 31f, bodyFont, DeepInk, TextAlignmentOptions.Center);
            arrivalMessage.richText = true;
            arrivalNote = Label("Note", arrivalPanel, new Vector2(92f, -74f), new Vector2(520f, 40f), 23f, bodyFont, MutedInk, TextAlignmentOptions.Center);
            arrivalNote.richText = true;

            // A copy of the pause's plain pill button (the end-screen buttons carry their own layers).
            arrivalContinue = ClonePlainButton(arrivalPanel);
            arrivalContinue.name = "ArrivalContinueButton";
            arrivalContinue.onClick.AddListener(() => HideArrival());
            Sprite green = theme != null ? theme.menuGreen != null ? theme.menuGreen : theme.buttonGreen : null;
            UISkin.PillButton(arrivalContinue, green, arrivalPanel, Vector2.zero, 250f, "Continuar", titleFont, 32f, Color.white,
                Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
            float buttonHeight = ((RectTransform)arrivalContinue.transform).sizeDelta.y;
            ((RectTransform)arrivalContinue.transform).anchoredPosition = new Vector2(92f, -top + 30f + buttonHeight * .5f);

            // Inactive before the animator is configured, so the first Show fades and pops in like the other modals.
            arrivalOverlay.SetActive(false);
            arrivalModal = Modal(arrivalOverlay, arrivalPanel, content, new Vector2(0f, -20f));
        }

        // =====================================================================================================
        // Individual arrival
        // =====================================================================================================

        /// <summary>
        /// Short celebration when a player arrives while others are still on the way: placement, portrait and who
        /// plays next. The match state is already committed and saved; this is presentation only.
        /// </summary>
        public void ShowArrival(PlayerData player, int placement, int remaining, PlayerData next)
        {
            if (player == null || placement < 1) return;
            ArrivalPlacement = placement;
            HideTurnBanner();
            string name = player.DisplayName;
            string title = placement == 1 ? $"Parabéns, {name}!" : $"Muito bem, {name}!";
            string message = placement == 1 ? $"Você chegou em <b>{PlacementText(1)}</b>!" : $"Você terminou o percurso em <b>{PlacementText(placement)}</b>!";
            string waiting = remaining == 1 ? "Falta 1 jogador." : $"Faltam {remaining} jogadores.";
            string note = next != null ? $"{waiting} Agora é a vez de <b>{next.DisplayName}</b>!" : waiting;
            if (arrivalOverlay == null)
            {
                // No skin (unexpected layout): the regular turn banner still tells it.
                ShowTurnBanner(title, $"{name} terminou em {PlacementText(placement)}! {(next != null ? "Agora é a vez de " + next.DisplayName + "!" : string.Empty)}", next);
                return;
            }
            arrivalTitle.text = title;
            arrivalMessage.text = message;
            arrivalNote.text = note;
            arrivalFrame.color = player.Color;
            arrivalRing.color = player.Color;
            arrivalHalo.color = Color.Lerp(player.Color, Color.white, .7f);
            arrivalPortrait.sprite = catalog.GetSprite(player.CharacterId);
            arrivalPortrait.enabled = arrivalPortrait.sprite != null;
            SetMedal(arrivalMedal, placement, false);
            arrivalModal.Show();
            // A little fanfare for the player who reached the arrival.
            Memora.Audio.MemoraAudio.Play(Memora.Audio.Sfx.Arrival);
            if (arrivalMotion != null) StopCoroutine(arrivalMotion);
            if (isActiveAndEnabled) arrivalMotion = StartCoroutine(AnimateArrival(placement));
        }

        public void HideArrival()
        {
            ArrivalPlacement = 0;
            if (arrivalModal != null && arrivalModal.IsShown) arrivalModal.Hide();
            else if (arrivalModal == null && TurnBannerVisible) HideTurnBanner();
        }

        /// <summary>Medal drops in with a little bounce, the portrait hops, the words fade in, then a few stars.</summary>
        private IEnumerator AnimateArrival(int placement)
        {
            RectTransform medal = arrivalMedal.root;
            Vector2 medalRest = new Vector2(0f, ArrivalSize.y * .5f - 4f);
            var portrait = arrivalPortrait.rectTransform;
            Vector2 portraitRest = new Vector2(-240f, -26f);
            TMP_Text[] words = { arrivalTitle, arrivalMessage, arrivalNote };
            foreach (TMP_Text word in words) word.alpha = 0f;
            medal.localScale = Vector3.one * .3f;
            yield return UIMotion.Tween(.45f, t =>
            {
                medal.localScale = Vector3.one * Mathf.LerpUnclamped(.3f, 1f, UIMotion.EaseOutBack(t, 1.7f));
                medal.anchoredPosition = medalRest + Vector2.up * (1f - UIMotion.EaseOutCubic(t)) * 50f;
                arrivalGlow.color = new Color(1f, .86f, .36f, .6f * t);
            });
            UIEffects.Sparkles(arrivalPanel, medalRest, theme != null ? theme.starYellow : null, placement == 1 ? 9 : 6, 34f, 160f);
            for (int i = 0; i < words.Length; i++)
            {
                TMP_Text word = words[i];
                StartCoroutine(UIMotion.Tween(.3f, t => word.alpha = UIMotion.EaseOutCubic(t)));
                if (i == 0) StartCoroutine(UIMotion.Tween(.4f, t => portrait.anchoredPosition = portraitRest + Vector2.up * UIMotion.Bump(t) * 16f));
                yield return new WaitForSecondsRealtime(.12f);
            }
            // A slow, gentle glow pulse while the card is up.
            for (float time = 0f; ArrivalVisible; time += Time.unscaledDeltaTime)
            {
                arrivalGlow.color = new Color(1f, .86f, .36f, .45f + .15f * Mathf.Sin(time * 3f));
                yield return null;
            }
            arrivalMotion = null;
        }
    }
}
