using Memora.Core;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// One-time restyle of the existing BoardGameplay hierarchy: floating HUD chips, a single pause button above
    /// the challenge dim, illustrated modal panels, a player-coloured challenge header and a feedback pill.
    /// Existing objects, names and serialized references are kept; only presentation changes.
    /// </summary>
    public sealed partial class GameplayUI
    {
        // Layout in the 1760x960 content space (1:1 with the 1920x1080 reference).
        private static readonly Vector2 ChallengePanelPosition = new Vector2(0f, -32f);
        private static readonly Vector2 ChallengePanelSize = new Vector2(1180f, 760f);
        private static readonly Vector2 PauseCardSize = new Vector2(680f, 540f);
        private const float PauseHeader = 112f;
        private Image pausePortrait;
        // The pause card follows the same deep-blue palette as the main menu and the setup screen.
        private Color CardHeader => Pick(t => t.skyFrame, new Color32(36, 99, 196, 255));
        private Color CardHeaderDeep => Pick(t => t.skyTitleOutline, new Color32(16, 46, 112, 255));

        private ModalAnimator challengeModal, pauseModal, completionModal;
        private AmbientDecor ambience;
        private RectTransform playerChip, houseBadge, teamChip, progressFillRect, completionPanel;
        private Image playerAccent, challengeFrame, ribbon, ribbonPortrait, feedbackPill, hintPill, bannerFrame;
        private Image[] pairDots, teamPortraits, teamStars;
        private TMP_Text statusLabel, houseNumber, houseRemaining, pairLabel, pauseStatusLabel;
        private Vector2 hintBasePosition, bannerBasePosition;
        private Sprite rounded;
        private TMP_FontAsset titleFont, bodyFont;

        private Color Ink => Pick(t => t.ink, new Color32(36, 70, 108, 255));
        private Color MutedInk => Pick(t => t.mutedInk, new Color32(91, 123, 160, 255));

        private void ApplySkin()
        {
            var hud = (RectTransform)activePlayerLabel.transform.parent;
            var content = (RectTransform)boardHint.transform.parent;
            Canvas canvas = activePlayerLabel.canvas != null ? activePlayerLabel.canvas.rootCanvas : null;
            if (canvas == null) return;
            var canvasRect = (RectTransform)canvas.transform;
            Image hudImage = hud.GetComponent<Image>();
            rounded = theme != null && theme.roundedPanel != null ? theme.roundedPanel : hudImage != null ? hudImage.sprite : null;
            titleFont = theme != null && theme.titleFont != null ? theme.titleFont : boardHint.font;
            bodyFont = theme != null && theme.bodyFont != null ? theme.bodyFont : boardHint.font;

            BuildAmbience(canvasRect, content);
            Transform board = content.Find("BoardArtwork");
            if (board != null && board.TryGetComponent(out Image boardImage)) AddShadow(boardImage, new Vector2(0f, -12f), .28f);
            BuildHud(hud, hudImage, content, canvasRect);
            BuildHint();
            BuildChallenge(content);
            BuildPause(content);
            BuildCompletion(content);
        }

        private void BuildAmbience(RectTransform canvas, RectTransform content)
        {
            var layer = NewRect("Ambience", canvas, Vector2.zero, Vector2.zero);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.SetSiblingIndex(content.GetSiblingIndex());
            ambience = layer.gameObject.AddComponent<AmbientDecor>();
            ambience.Build(theme, null);
        }

        private void BuildHud(RectTransform hud, Image hudImage, RectTransform content, RectTransform canvas)
        {
            // The HUD lives in its own layer above the challenge dim, so whose turn it is stays readable and the
            // single pause button is always reachable; pause and completion modals still cover it.
            var layer = NewRect("HudLayer", canvas, Vector2.zero, content.sizeDelta);
            layer.gameObject.AddComponent<FollowRect>().Follow(content);
            layer.SetSiblingIndex(challengeOverlay.transform.GetSiblingIndex() + 1);
            hud.SetParent(layer, false);
            if (hudImage != null) hudImage.color = Color.clear;

            // Player chip: portrait badge in the player's colour, "Vez de", name and the round status.
            Image chip = Chip("PlayerChip", hud, new Vector2(-605f, 0f), new Vector2(480f, 92f));
            playerChip = chip.rectTransform;
            playerAccent = Panel("PortraitBadge", playerChip, new Vector2(-180f, 0f), new Vector2(92f, 82f), new Color(.08f, .44f, .92f));
            Place(activePortrait.rectTransform, playerChip, new Vector2(-180f, 8f), new Vector2(66f, 100f));
            activePortrait.preserveAspect = true;
            if (activeHeading != null)
            {
                Place(activeHeading.rectTransform, playerChip, new Vector2(42f, 27f), new Vector2(300f, 24f));
                Style(activeHeading, bodyFont, 19f, MutedInk, TextAlignmentOptions.MidlineLeft);
            }
            Place(activePlayerLabel.rectTransform, playerChip, new Vector2(42f, 1f), new Vector2(300f, 40f));
            Style(activePlayerLabel, titleFont, 33f, Ink, TextAlignmentOptions.MidlineLeft);
            statusLabel = Label("RoundStatus", playerChip, new Vector2(42f, -28f), new Vector2(300f, 24f), 18f, bodyFont, Pick(t => t.frameDeep, new Color32(29, 78, 158, 255)), TextAlignmentOptions.MidlineLeft);
            statusLabel.text = string.Empty;

            // House chip: big number badge plus distance to the arrival.
            Image houseChip = Chip("HouseChip", hud, new Vector2(-135f, 0f), new Vector2(300f, 92f));
            Image badgeRim = Picture("HouseBadge", houseChip.rectTransform, ProceduralSprites.Circle, new Vector2(-88f, 0f), new Vector2(84f, 84f));
            badgeRim.color = new Color32(224, 160, 31, 255);
            houseBadge = badgeRim.rectTransform;
            Image badge = Picture("Fill", houseBadge, ProceduralSprites.Circle, Vector2.zero, new Vector2(74f, 74f));
            badge.color = Gold;
            Place(houseLabel.rectTransform, houseBadge, new Vector2(0f, 2f), new Vector2(70f, 56f));
            Style(houseLabel, titleFont, 40f, Ink, TextAlignmentOptions.Center);
            houseNumber = Label("HouseOf", houseChip.rectTransform, new Vector2(48f, 22f), new Vector2(180f, 28f), 20f, bodyFont, MutedInk, TextAlignmentOptions.MidlineLeft);
            houseRemaining = Label("HouseRemaining", houseChip.rectTransform, new Vector2(48f, -12f), new Vector2(180f, 34f), 24f, titleFont, Ink, TextAlignmentOptions.MidlineLeft);

            // Team chip: arrivals, a rounded progress bar and the team's mini portraits.
            Image team = Chip("TeamChip", hud, new Vector2(335f, 0f), new Vector2(480f, 92f));
            teamChip = team.rectTransform;
            Place(progressLabel.rectTransform, teamChip, new Vector2(-92f, 20f), new Vector2(260f, 30f));
            Style(progressLabel, bodyFont, 21f, Ink, TextAlignmentOptions.MidlineLeft);
            RectTransform track = (RectTransform)progressFill.transform.parent;
            Place(track, teamChip, new Vector2(-92f, -18f), new Vector2(260f, 18f));
            if (track.TryGetComponent(out Image trackImage)) { trackImage.sprite = rounded; trackImage.type = Image.Type.Sliced; trackImage.color = new Color32(214, 230, 245, 255); trackImage.pixelsPerUnitMultiplier = 3f; }
            progressFillRect = progressFill.rectTransform;
            progressFillRect.anchorMin = Vector2.zero; progressFillRect.anchorMax = new Vector2(.04f, 1f);
            progressFillRect.offsetMin = progressFillRect.offsetMax = Vector2.zero;
            progressFill.sprite = rounded; progressFill.type = Image.Type.Sliced; progressFill.pixelsPerUnitMultiplier = 3f;
            progressFill.color = Pick(t => t.success, new Color32(61, 190, 106, 255));
            teamPortraits = new Image[6]; teamStars = new Image[6];
            for (int i = 0; i < teamPortraits.Length; i++)
            {
                teamPortraits[i] = Picture("TeamPortrait" + i, teamChip, null, new Vector2(80f + i * 28f, -2f), new Vector2(40f, 58f));
                teamStars[i] = Picture("Arrived", teamPortraits[i].rectTransform, theme != null ? theme.starYellow : ProceduralSprites.Circle, new Vector2(13f, 24f), new Vector2(20f, 20f));
            }

            // Single pause button: the main menu's blue pill with a pause glyph, same family as the menu buttons.
            var pauseRect = (RectTransform)pauseButton.transform;
            Sprite pauseSprite = theme != null ? theme.menuBlue != null ? theme.menuBlue : theme.buttonBlue : null;
            TMP_Text pauseLabel = UISkin.PillButton(pauseButton, pauseSprite, hud, new Vector2(740f, 0f), 220f, "Pausa", titleFont, 28f, Color.white, Pick(t => t.navyOutline, new Color32(20, 48, 120, 255)));
            if (pauseSprite == null) pauseButton.GetComponent<Image>().color = Pick(t => t.frame, new Color32(47, 123, 224, 255));
            if (pauseLabel != null) Place(pauseLabel.rectTransform, pauseRect, new Vector2(20f, 2f), new Vector2(120f, 40f));
            for (int i = 0; i < 2; i++)
                Panel("PauseGlyph" + i, pauseRect, new Vector2(-58f + i * 13f, 2f), new Vector2(9f, 24f), Color.white).pixelsPerUnitMultiplier = 8f;
            // The challenge keeps its old button object (hidden) so nothing else breaks, but only the HUD one is shown.
            challengePauseButton.gameObject.SetActive(false);
        }

        private void BuildHint()
        {
            var hint = boardHint.rectTransform;
            hintBasePosition = hint.anchoredPosition;
            hintPill = Panel("HintPill", hint.parent, hintBasePosition, new Vector2(900f, 52f), new Color(1f, 1f, 1f, .9f));
            hintPill.transform.SetSiblingIndex(hint.GetSiblingIndex());
            AddShadow(hintPill, new Vector2(0f, -4f), .2f);
            Style(boardHint, bodyFont, 23f, Ink, TextAlignmentOptions.Center);
            hint.sizeDelta = new Vector2(1300f, 46f);
            FitHint();
        }

        private void FitHint()
        {
            if (hintPill == null) return;
            float width = Mathf.Clamp(boardHint.GetPreferredValues(boardHint.text, 1300f, 46f).x + 70f, 320f, 1360f);
            hintPill.rectTransform.sizeDelta = new Vector2(width, 52f);
            hintPill.gameObject.SetActive(!string.IsNullOrEmpty(boardHint.text));
        }

        private void BuildChallenge(RectTransform content)
        {
            RectTransform panel = PreparePanel(challengeOverlay, ChallengePanelSize, out challengeFrame);
            challengeModal = Modal(challengeOverlay, panel, content, ChallengePanelPosition);

            ribbon = Panel("TitleRibbon", panel, new Vector2(0f, 312f), new Vector2(660f, 88f), new Color(.08f, .44f, .92f));
            AddShadow(ribbon, new Vector2(0f, -5f), .25f);
            Panel("Gloss", ribbon.rectTransform, new Vector2(0f, 18f), new Vector2(630f, 38f), new Color(1f, 1f, 1f, .16f));
            ribbonPortrait = Picture("Portrait", ribbon.rectTransform, null, new Vector2(-268f, 14f), new Vector2(72f, 104f));
            Place(challengeTitle.rectTransform, ribbon.rectTransform, new Vector2(40f, 1f), new Vector2(520f, 70f));
            Style(challengeTitle, titleFont, 40f, Color.white, TextAlignmentOptions.Center);
            Outline(challengeTitle, new Color32(20, 45, 80, 255), .24f);

            Place(challengeInstructions.rectTransform, panel, new Vector2(0f, 238f), new Vector2(1040f, 44f));
            Style(challengeInstructions, bodyFont, 25f, Ink, TextAlignmentOptions.Center);

            pairLabel = Label("PairsLabel", panel, new Vector2(-90f, 198f), new Vector2(120f, 30f), 20f, bodyFont, MutedInk, TextAlignmentOptions.MidlineRight);
            pairLabel.text = "Pares";
            pairDots = new Image[4];
            for (int i = 0; i < pairDots.Length; i++)
            {
                pairDots[i] = Picture("PairDot" + i, panel, ProceduralSprites.Circle, new Vector2(i * 36f, 198f), new Vector2(26f, 26f));
                pairDots[i].color = new Color(.82f, .87f, .93f, 1f);
            }

            Transform grid = panel.Find("MemoryCards");
            if (grid != null) ((RectTransform)grid).anchoredPosition = new Vector2(0f, -52f);

            feedbackPill = Panel("FeedbackPill", panel, new Vector2(0f, -326f), new Vector2(940f, 64f), Pick(t => t.softBlue, new Color(.9f, .95f, 1f)));
            Place(challengeFeedback.rectTransform, feedbackPill.rectTransform, Vector2.zero, new Vector2(900f, 58f));
            Style(challengeFeedback, bodyFont, 24f, Ink, TextAlignmentOptions.Center);
        }

        /// <summary>
        /// Pause card in the same language as the main menu: white rim, blue title band with an integrated pause icon,
        /// light body, a discreet "whose turn" chip, a primary green "Continuar" and a secondary silver button.
        /// </summary>
        private void BuildPause(RectTransform content)
        {
            if (pauseOverlay.TryGetComponent(out Image dim)) dim.color = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            var panel = (RectTransform)pauseOverlay.transform.Find("Panel");
            UISkin.HeaderCard(panel, rounded, PauseCardSize, PauseHeader, CardHeader, Pick(t => t.skyBody, new Color32(251, 249, 244, 255)),
                Pick(t => t.skyRim, new Color32(236, 244, 255, 255)));
            pauseModal = Modal(pauseOverlay, panel, content, Vector2.zero);
            float header = UISkin.HeaderCenter(PauseCardSize, PauseHeader);

            Image icon = Picture("PauseIcon", panel, ProceduralSprites.Circle, new Vector2(-112f, header + 2f), new Vector2(54f, 54f));
            icon.color = Color.white;
            for (int i = 0; i < 2; i++)
                Panel("Bar" + i, icon.rectTransform, new Vector2(-7f + i * 14f, 0f), new Vector2(9f, 24f), CardHeader).pixelsPerUnitMultiplier = 8f;
            TMP_Text title = FindLabel(panel, "PauseTitle");
            if (title != null)
            {
                title.text = "Pausa";
                Place(title.rectTransform, panel, new Vector2(30f, header + 2f), new Vector2(240f, 72f));
                Style(title, titleFont, 54f, Color.white, TextAlignmentOptions.Center);
                Outline(title, CardHeaderDeep, .2f);
            }

            Place(pauseFeedback.rectTransform, panel, new Vector2(0f, 110f), new Vector2(580f, 84f));
            Style(pauseFeedback, bodyFont, 27f, Ink, TextAlignmentOptions.Center);
            Image chip = Panel("ContextChip", panel, new Vector2(0f, 46f), new Vector2(460f, 52f), Pick(t => t.skyChip, new Color32(222, 234, 251, 255)));
            pausePortrait = Picture("Portrait", chip.rectTransform, null, new Vector2(-196f, 4f), new Vector2(38f, 52f));
            pauseStatusLabel = Label("PauseStatus", chip.rectTransform, new Vector2(18f, 0f), new Vector2(390f, 44f), 23f, bodyFont, Ink, TextAlignmentOptions.Center);
            pauseStatusLabel.richText = true;

            Sprite green = theme != null ? theme.menuGreen != null ? theme.menuGreen : theme.buttonGreen : null;
            Sprite silver = theme != null ? theme.menuSilver != null ? theme.menuSilver : theme.buttonSilver : null;
            UISkin.PillButton(resumeButton, green, panel, new Vector2(0f, -64f), 400f, "Continuar", titleFont, 44f, Color.white, Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
            UISkin.PillButton(saveExitButton, silver, panel, new Vector2(0f, -184f), 380f, "Salvar e voltar ao menu", titleFont, 25f, Ink, null);
        }

        private void BuildCompletion(RectTransform content)
        {
            completionPanel = PreparePanel(completionOverlay, new Vector2(1100f, 810f), out Image frame);
            frame.color = Gold;
            completionModal = Modal(completionOverlay, completionPanel, content, Vector2.zero);
            if (theme != null && theme.rays != null)
            {
                Image rays = Picture("Rays", completionPanel, theme.rays, new Vector2(0f, 352f), new Vector2(150f, 92f));
                rays.transform.SetSiblingIndex(1);
            }
            if (completionTitle != null)
            {
                Style(completionTitle, titleFont, 54f, Ink, TextAlignmentOptions.Center);
                completionTitle.rectTransform.anchoredPosition = new Vector2(0f, 284f);
            }
            if (completionMessage != null)
            {
                Style(completionMessage, bodyFont, 27f, Ink, TextAlignmentOptions.Center);
                completionMessage.rectTransform.anchoredPosition = new Vector2(0f, 210f);
            }
            foreach (Image portrait in completionPortraits)
            {
                var row = (RectTransform)portrait.transform.parent;
                Image chip = Panel("Chip", row, Vector2.zero, row.sizeDelta - new Vector2(10f, 6f), Pick(t => t.softBlue, new Color(.9f, .95f, 1f)));
                chip.transform.SetAsFirstSibling();
            }
            foreach (TMP_Text name in completionNames) Style(name, titleFont, 28f, Ink, TextAlignmentOptions.MidlineLeft);
            Sprite green = theme != null ? theme.menuGreen != null ? theme.menuGreen : theme.buttonGreen : null;
            UISkin.PillButton(finishExitButton, green, completionPanel, new Vector2(0f, -318f), 420f, "Voltar ao menu", titleFont, 42f, Color.white, Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
        }

        /// <summary>Turn panel with the HUD's look: player-coloured frame, warm body, portrait and two lines.</summary>
        private void CreateTurnBanner()
        {
            Transform parent = boardHint.transform.parent;
            var root = new GameObject("TurnBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            bannerBasePosition = new Vector2(0f, -10f);
            rect.anchoredPosition = bannerBasePosition;
            rect.sizeDelta = new Vector2(800f, 184f);
            bannerFrame = root.GetComponent<Image>();
            bannerFrame.sprite = rounded; bannerFrame.type = Image.Type.Sliced;
            bannerFrame.color = Pick(t => t.frame, new Color32(47, 123, 224, 255));
            bannerFrame.raycastTarget = false;
            AddShadow(bannerFrame, new Vector2(0f, -8f), .3f);
            Panel("Body", rect, Vector2.zero, new Vector2(784f, 168f), Pick(t => t.panelBody, Color.white));
            turnBanner = root.GetComponent<CanvasGroup>();
            turnBanner.interactable = turnBanner.blocksRaycasts = false;
            turnBannerPortrait = Picture("NextPortrait", rect, null, new Vector2(-300f, 6f), new Vector2(104f, 150f));
            turnBannerTitle = Label("TurnTitle", rect, new Vector2(60f, 34f), new Vector2(600f, 58f), 38f, titleFont, Ink, TextAlignmentOptions.Center);
            turnBannerMessage = Label("TurnMessage", rect, new Vector2(60f, -32f), new Vector2(600f, 52f), 29f, bodyFont, Ink, TextAlignmentOptions.Center);
        }

        /// <summary>Centres the team rows between the message and the button; an odd last row is centred too.</summary>
        private void LayoutCompletionRows(int count)
        {
            int rows = (count + 1) / 2;
            float top = -20f + (rows - 1) * 115f * .5f;
            for (int i = 0; i < completionPortraits.Length && i < count; i++)
            {
                var row = (RectTransform)completionPortraits[i].transform.parent;
                bool alone = i == count - 1 && count % 2 == 1;
                row.anchoredPosition = new Vector2(alone ? 0f : i % 2 == 0 ? -250f : 250f, top - i / 2 * 115f);
            }
        }

        private void RefreshTeam(GameManager game)
        {
            if (teamPortraits == null) return;
            var players = game.Players.Players;
            float spacing = players.Count > 1 ? Mathf.Min(34f, 150f / (players.Count - 1)) : 0f;
            float start = 145f - (players.Count - 1) * spacing * .5f;
            for (int i = 0; i < teamPortraits.Length; i++)
            {
                Image portrait = teamPortraits[i];
                portrait.gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                bool arrived = game.Journey.IsPlayerFinished(i);
                bool active = i == game.Turns.ActiveIndex && !game.Journey.IsFinished;
                portrait.sprite = catalog.GetSprite(players[i].CharacterId);
                portrait.color = arrived || active ? Color.white : new Color(1f, 1f, 1f, .55f);
                portrait.rectTransform.anchoredPosition = new Vector2(start + i * spacing, active ? 2f : -4f);
                portrait.rectTransform.localScale = Vector3.one * (active ? 1.15f : 1f);
                if (active) portrait.transform.SetAsLastSibling();
                teamStars[i].gameObject.SetActive(arrived);
            }
        }

        // ---------- helpers ----------

        private RectTransform PreparePanel(GameObject overlay, Vector2 size, out Image frame)
        {
            if (overlay.TryGetComponent(out Image dim)) dim.color = Pick(t => t.dim, new Color32(16, 43, 73, 165));
            var panel = (RectTransform)overlay.transform.Find("Panel");
            panel.sizeDelta = size;
            frame = panel.GetComponent<Image>();
            frame.sprite = rounded; frame.type = Image.Type.Sliced;
            frame.color = Pick(t => t.frame, new Color32(47, 123, 224, 255));
            AddShadow(frame, new Vector2(0f, -14f), .3f);
            Image body = Panel("Body", panel, Vector2.zero, size - new Vector2(20f, 20f), Pick(t => t.panelBody, Color.white));
            body.transform.SetAsFirstSibling();
            return panel;
        }

        private ModalAnimator Modal(GameObject overlay, RectTransform panel, RectTransform content, Vector2 position)
        {
            ModalAnimator modal = overlay.GetComponent<ModalAnimator>();
            if (modal == null) modal = overlay.AddComponent<ModalAnimator>();
            panel.anchoredPosition = position;
            modal.Configure(panel, content, theme != null ? theme.modalSeconds : .24f);
            return modal;
        }

        private Image Chip(string name, RectTransform parent, Vector2 position, Vector2 size)
        {
            Image chip = Panel(name, parent, position, size, Pick(t => t.chipBody, new Color(1f, 1f, 1f, .95f)));
            AddShadow(chip, new Vector2(0f, -5f), .22f);
            return chip;
        }

        private Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = rounded; image.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color; image.raycastTarget = false;
            return image;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        private TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, TMP_FontAsset font, Color color, TextAlignmentOptions alignment)
        {
            var label = NewRect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            Style(label, font, fontSize, color, alignment);
            label.raycastTarget = false;
            return label;
        }

        private static void Style(TMP_Text label, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment)
        {
            if (font != null && label.font != font) { label.font = font; label.fontSharedMaterial = font.material; }
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = Mathf.Max(12f, size - 8f);
            label.enableAutoSizing = true;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private static void Outline(TMP_Text label, Color color, float width)
        {
            label.outlineColor = color;
            label.outlineWidth = width;
        }

        private static void AddShadow(Graphic graphic, Vector2 distance, float alpha)
        {
            Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.06f, .17f, .29f, alpha);
            shadow.effectDistance = distance;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            Place(rect, parent, position, size);
            return rect;
        }
    }
}
