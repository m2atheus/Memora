using System.Collections;
using Memora.Core;
using Memora.Models;
using Memora.Multiplayer;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Gameplay
{
    /// <summary>
    /// Top HUD row of the gameplay, four rounded pieces side by side (all 84 units tall, the existing HUD height):
    ///
    ///   HUD (HorizontalLayoutGroup, centred)
    ///   ├ InfoBar (transparent container, dimmed while a challenge is open)
    ///   │ ├ PlayerSegment ─ pill tinted with the active piece's colour: avatar in a round frame, "Sua vez" tag, name
    ///   │ ├ HouseSegment  ─ cream pill: "Casa 3 / 15" between two little stars, the player's own progress bar
    ///   │ └ TeamSegment   ─ cream pill: "Equipe: 1/3 chegaram" and compact mini portraits of the team
    ///   └ PauseButton     ─ blue pill with a pause glyph and "Pausa"
    ///
    /// Everything is built from Unity components and the 9-sliced sprites of <see cref="CelebrationSprites"/>; no
    /// text, name, character or value is baked into an image. The data still comes from <see cref="Refresh"/> (turns,
    /// houses, arrivals and withdrawals), unchanged.
    /// </summary>
    public sealed partial class GameplayUI
    {
        private const float HudSpacing = 14f;
        private const float PlayerSegmentWidth = 500f, HouseSegmentWidth = 420f, TeamSegmentWidth = 440f, HudPauseWidth = 200f;
        private const float HudBarWidth = PlayerSegmentWidth + HouseSegmentWidth + TeamSegmentWidth + 2f * HudSpacing;
        private const float TrackWidth = 340f, TrackHeight = 18f;

        private static readonly Color HudNavy = new Color32(22, 52, 120, 255);
        private static readonly Color HudCream = new Color32(255, 250, 238, 255);
        private static readonly Color HudCreamEdge = new Color32(226, 213, 184, 255);
        /// <summary>Opacity of every HUD drop shadow (pills and the pause button alike).</summary>
        private const float HudShadowAlpha = .22f;

        private Image hudPlayerEdge, hudPlayerFill, hudAvatarRing, turnPill;
        private RectTransform hudAvatar;
        private Coroutine hudColorTween;
        private Color hudPlayerColor = new Color32(20, 111, 235, 255);
        private bool hudColorSet;

        /// <summary>"Equipe: 1/3 chegaram" (rich text) or, in solo, how many houses are left.</summary>
        public string TeamProgressText => progressLabel != null ? progressLabel.text : string.Empty;
        /// <summary>Piece colour the player pill is painted with (its edge uses <see cref="PauseFrameTone"/> of it).</summary>
        public Color HudPlayerColor => hudPlayerColor;

        private void BuildHud(RectTransform hud, Image hudImage, RectTransform content, RectTransform canvas)
        {
            // The HUD lives in its own layer above the challenge dim, so whose turn it is stays readable and the
            // single pause button is always reachable; pause and completion modals still cover it.
            var layer = NewRect("HudLayer", canvas, Vector2.zero, content.sizeDelta);
            layer.gameObject.AddComponent<FollowRect>().Follow(content);
            layer.SetSiblingIndex(challengeOverlay.transform.GetSiblingIndex() + 1);
            hud.SetParent(layer, false);
            hud.anchorMin = new Vector2(0f, 1f); hud.anchorMax = new Vector2(1f, 1f); hud.pivot = new Vector2(.5f, 1f);
            hud.anchoredPosition = new Vector2(0f, -ChallengePanelLayout.HudTop);
            hud.sizeDelta = new Vector2(0f, ChallengePanelLayout.HudHeight);
            if (hudImage != null) { hudImage.color = Color.clear; hudImage.raycastTarget = false; }
            float height = ChallengePanelLayout.HudHeight;

            // Transparent container of the three information pieces (dimmed as one while a challenge is open).
            RectTransform bar = NewRect("InfoBar", hud, Vector2.zero, new Vector2(HudBarWidth, height));
            Fixed(bar.gameObject, HudBarWidth, height);
            hudInfo = bar.gameObject.AddComponent<CanvasGroup>();
            hudInfo.interactable = hudInfo.blocksRaycasts = false;
            var row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = HudSpacing;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            BuildPlayerSegment(bar, height);
            BuildHouseSegment(bar, height);
            BuildTeamSegment(bar, height);
            BuildPauseButton(hud, height);

            var hudRow = hud.gameObject.AddComponent<HorizontalLayoutGroup>();
            hudRow.spacing = HudSpacing;
            hudRow.childAlignment = TextAnchor.MiddleCenter;
            hudRow.childControlWidth = hudRow.childControlHeight = true;
            hudRow.childForceExpandWidth = hudRow.childForceExpandHeight = false;
            // The challenge keeps its old button object (hidden) so nothing else breaks, but only the HUD one is shown.
            challengePauseButton.gameObject.SetActive(false);
        }

        /// <summary>A rounded HUD pill: soft shadow, edge, fill (optionally a gentle gradient) and a light gloss.</summary>
        private RectTransform HudPill(string name, RectTransform parent, float width, float height, Color edge, Color fill, bool gradient,
            out Image edgeImage, out Image fillImage)
        {
            RectTransform pill = NewRect(name, parent, Vector2.zero, new Vector2(width, height));
            Fixed(pill.gameObject, width, height);
            float radius = height * .5f;
            // A light shadow in the pill's own rounded shape (navy, never a grey band; the old rectangular-core shadow
            // showed little square tips under the round corners) and a slightly thicker bottom lip for depth.
            RoundedShadow("Shadow", pill, 0f, radius, ShadowNavy, HudShadowAlpha, new Vector2(0f, -3f));
            edgeImage = Layer("Edge", pill, CelebrationSprites.Rounded, edge, 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            fillImage = Layer("Fill", pill, gradient ? CelebrationSprites.RoundedGradient : CelebrationSprites.Rounded, fill, 3.5f, new Vector2(0f, .75f),
                CelebrationSprites.CornerMultiplier(radius - 3.5f));
            Image gloss = Layer("Gloss", pill, CelebrationSprites.RoundedGloss, Color.white, 3.5f, new Vector2(0f, .75f), CelebrationSprites.CornerMultiplier(radius - 3.5f));
            gloss.color = new Color(1f, 1f, 1f, .55f);
            return pill;
        }

        /// <summary>
        /// Active player: a pill tinted with a soft tone of their piece (edge in the piece colour), the avatar in a white
        /// round frame with a ring of the piece colour, a small "Sua vez" tag with a little burst, and the name.
        /// </summary>
        private void BuildPlayerSegment(RectTransform bar, float height)
        {
            playerChip = HudPill("PlayerSegment", bar, PlayerSegmentWidth, height, hudPlayerColor, HudCream, true, out hudPlayerEdge, out hudPlayerFill);
            float left = -PlayerSegmentWidth * .5f;
            hudAvatar = NewRect("Avatar", playerChip, new Vector2(left + 44f, 0f), new Vector2(76f, 76f));
            Picture("Frame", hudAvatar, ProceduralSprites.Circle, Vector2.zero, new Vector2(76f, 76f)).color = Color.white;
            hudAvatarRing = Picture("Ring", hudAvatar, ProceduralSprites.Circle, Vector2.zero, new Vector2(68f, 68f));
            playerAccent = Picture("Inner", hudAvatar, ProceduralSprites.Circle, Vector2.zero, new Vector2(62f, 62f));
            Place(activePortrait.rectTransform, hudAvatar, new Vector2(0f, 3f), new Vector2(48f, 68f));
            activePortrait.preserveAspect = true;

            // Two clearly separate lines inside the 77-unit inner height (no overlap, 7 units of air between them):
            //   "Sua vez" tag  +8 .. +32 (secondary: small, in the piece colour)
            //   name          -33 .. +1 (primary: the largest text of the HUD)
            // Both start 22 units right of the avatar frame.
            const float textLeft = 104f, tagWidth = 104f, tagHeight = 24f, tagY = 20f;
            turnPill = Panel("TurnPill", playerChip, new Vector2(left + textLeft + tagWidth * .5f, tagY), new Vector2(tagWidth, tagHeight), hudPlayerColor);
            turnPill.sprite = CelebrationSprites.Rounded; turnPill.type = Image.Type.Sliced;
            turnPill.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(tagHeight * .5f);
            if (activeHeading != null)
            {
                Place(activeHeading.rectTransform, turnPill.rectTransform, new Vector2(0f, 1f), new Vector2(tagWidth - 12f, tagHeight - 4f));
                Style(activeHeading, titleFont, 17f, Color.white, TextAlignmentOptions.Center);
                activeHeading.fontSizeMin = 14f;
                activeHeading.textWrappingMode = TextWrappingModes.NoWrap;
            }
            Image burst = Picture("Burst", playerChip, CelebrationSprites.Burst, new Vector2(left + textLeft + tagWidth + 16f, tagY + 1f), new Vector2(24f, 24f));
            burst.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

            // The name: the strongest text of the HUD, navy on the light tint; long names shrink a little, then end in "…".
            float nameLeft = left + textLeft, nameRight = PlayerSegmentWidth * .5f - 26f;
            Place(activePlayerLabel.rectTransform, playerChip, new Vector2((nameLeft + nameRight) * .5f, -16f), new Vector2(nameRight - nameLeft, 34f));
            Style(activePlayerLabel, titleFont, 34f, HudNavy, TextAlignmentOptions.MidlineLeft);
            activePlayerLabel.fontSizeMin = 24f;
            // Line spacing never pushes the glyphs out of the box.
            activePlayerLabel.margin = Vector4.zero;
            activePlayerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            activePlayerLabel.overflowMode = TextOverflowModes.Ellipsis;

            // The round status keeps its API (RoundStatusText) but no longer crowds the HUD: the board hint tells it.
            statusLabel = Label("RoundStatus", playerChip, Vector2.zero, new Vector2(10f, 10f), 18f, bodyFont, Ink, TextAlignmentOptions.Center);
            statusLabel.text = string.Empty;
            statusLabel.gameObject.SetActive(false);
            ApplyHudPlayerColor(hudPlayerColor, false);
        }

        /// <summary>The player's own progress: "Casa 3 / 15" between two little stars, and a rounded gold bar.</summary>
        private void BuildHouseSegment(RectTransform bar, float height)
        {
            RectTransform house = HudPill("HouseSegment", bar, HouseSegmentWidth, height, HudCreamEdge, HudCream, false, out _, out _);
            // Title -4..+32, bar -29..-11: 7 units of air between them, the pair centred in the pill.
            Place(houseLabel.rectTransform, house, new Vector2(0f, 14f), new Vector2(260f, 36f));
            Style(houseLabel, titleFont, 34f, HudNavy, TextAlignmentOptions.Center);
            houseLabel.fontSizeMin = 26f;
            houseLabel.textWrappingMode = TextWrappingModes.NoWrap;
            houseLabel.richText = true;
            houseBadge = houseLabel.rectTransform;
            for (int side = -1; side <= 1; side += 2)
                Picture(side < 0 ? "StarLeft" : "StarRight", house, CelebrationSprites.Sparkle, new Vector2(side * 150f, 14f), new Vector2(24f, 24f));

            // Track: a light-blue rounded groove with a thin edge; fill: a gold rounded bar with a gloss.
            RectTransform track = (RectTransform)progressFill.transform.parent;
            Place(track, house, new Vector2(0f, -20f), new Vector2(TrackWidth, TrackHeight));
            if (track.TryGetComponent(out Image trackImage))
            {
                trackImage.sprite = CelebrationSprites.Rounded; trackImage.type = Image.Type.Sliced;
                trackImage.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(TrackHeight * .5f);
                trackImage.color = new Color32(168, 194, 232, 255);
                foreach (Shadow effect in track.GetComponents<Shadow>()) effect.enabled = false;
            }
            Image groove = Layer("Groove", track, CelebrationSprites.Rounded, new Color32(220, 232, 250, 255), 2f, Vector2.zero, CelebrationSprites.CornerMultiplier(TrackHeight * .5f - 2f));
            groove.transform.SetAsFirstSibling();
            progressFillRect = progressFill.rectTransform;
            progressFillRect.anchorMin = Vector2.zero; progressFillRect.anchorMax = new Vector2(ProgressMinFraction, 1f);
            progressFillRect.offsetMin = new Vector2(2f, 2f); progressFillRect.offsetMax = new Vector2(-2f, -2f);
            progressFill.sprite = CelebrationSprites.RoundedGradient; progressFill.type = Image.Type.Sliced;
            progressFill.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(TrackHeight * .5f - 2f);
            progressFill.color = new Color32(255, 200, 44, 255);
            Image shine = Layer("Gloss", progressFillRect, CelebrationSprites.RoundedGloss, Color.white, 1f, Vector2.zero, CelebrationSprites.CornerMultiplier(TrackHeight * .5f - 3f));
            shine.color = new Color(1f, 1f, 1f, .7f);
        }

        /// <summary>Smallest visible fill (its rounded ends never squash): the fill's height over the track's width.</summary>
        private const float ProgressMinFraction = (TrackHeight + 2f) / TrackWidth;

        /// <summary>The team's progress ("Equipe: 1/3 chegaram") on the left and compact mini portraits on the right.</summary>
        private void BuildTeamSegment(RectTransform bar, float height)
        {
            teamChip = HudPill("TeamSegment", bar, TeamSegmentWidth, height, HudCreamEdge, HudCream, false, out _, out _);
            float left = -TeamSegmentWidth * .5f, labelRight = TeamSegmentWidth * .5f - TeamPortraitArea - 30f;
            Place(progressLabel.rectTransform, teamChip, new Vector2((left + 26f + labelRight) * .5f, 0f), new Vector2(labelRight - left - 26f, 44f));
            Style(progressLabel, bodyFont, 26f, HudNavy, TextAlignmentOptions.MidlineLeft);
            progressLabel.fontSizeMin = 19f;
            progressLabel.textWrappingMode = TextWrappingModes.NoWrap;
            progressLabel.richText = true;
            teamPortraits = new Image[6]; teamStars = new Image[6];
            for (int i = 0; i < teamPortraits.Length; i++)
            {
                teamPortraits[i] = Picture("TeamPortrait" + i, teamChip, null, Vector2.zero, new Vector2(40f, 58f));
                teamStars[i] = Picture("Arrived", teamPortraits[i].rectTransform, CelebrationSprites.Sparkle, new Vector2(14f, 24f), new Vector2(20f, 20f));
            }
        }

        /// <summary>Width reserved for the mini portraits on the right of the team pill.</summary>
        private const float TeamPortraitArea = 160f;

        /// <summary>
        /// Blue pause pill with the same height and the same construction as the information pieces (soft shadow, edge,
        /// gradient fill, gloss): a thin dark-blue edge, a fine light-blue inner highlight, a vibrant blue gradient, the
        /// white pause glyph and "Pausa" centred together as one group. The click still raises PauseRequested.
        /// </summary>
        private void BuildPauseButton(RectTransform hud, float height)
        {
            if (theme != null && theme.hudPauseButton != null) { BuildPauseButtonArt(hud, height, theme.hudPauseButton, theme.hudPauseButtonGlow); return; }
            var pauseRect = (RectTransform)pauseButton.transform;
            pauseRect.SetParent(hud, false);
            pauseRect.SetAsLastSibling();
            Fixed(pauseButton.gameObject, HudPauseWidth, height);
            foreach (Shadow effect in pauseButton.GetComponents<Shadow>()) Destroy(effect);
            float radius = height * .5f;
            // The button's own image stays transparent: it only keeps the click area (and the HUD height), so the
            // shadow can be drawn behind. No white rim any more: the dark edge and the shadow separate it from the sky,
            // like the cream pills next to it.
            Image pauseImage = pauseButton.GetComponent<Image>();
            pauseImage.sprite = null; pauseImage.type = Image.Type.Simple; pauseImage.preserveAspect = false;
            pauseImage.color = new Color(1f, 1f, 1f, 0f);
            pauseImage.raycastTarget = true;
            const float edgeWidth = 3f, highlightWidth = 1.5f, inner = edgeWidth + highlightWidth;
            // The same shadow as the HUD pills: navy, in the pill's own rounded shape. The old one used SoftShadow, whose
            // square core (134×18 here) reached 9 units past the corner arcs and showed as a dark tip under the bottom
            // corners (visible on the right, where no pill sits next to it).
            Image shadow = RoundedShadow("Shadow", pauseRect, 0f, radius, ShadowNavy, HudShadowAlpha, new Vector2(0f, -3f));
            Image edge = Layer("Edge", pauseRect, CelebrationSprites.Rounded, new Color32(20, 66, 160, 255), 0f, Vector2.zero, CelebrationSprites.CornerMultiplier(radius));
            Image highlight = Layer("Highlight", pauseRect, CelebrationSprites.Rounded, new Color32(150, 204, 255, 255), edgeWidth, Vector2.zero,
                CelebrationSprites.CornerMultiplier(radius - edgeWidth));
            Image fill = Layer("Fill", pauseRect, CelebrationSprites.RoundedGradient, new Color32(64, 150, 255, 255), inner, Vector2.zero,
                CelebrationSprites.CornerMultiplier(radius - inner));
            Image gloss = Layer("Gloss", pauseRect, CelebrationSprites.RoundedGloss, Color.white, inner, Vector2.zero, CelebrationSprites.CornerMultiplier(radius - inner));
            gloss.color = new Color(1f, 1f, 1f, .7f);
            Image[] layers = { shadow, edge, highlight, fill, gloss };
            for (int i = 0; i < layers.Length; i++) layers[i].transform.SetSiblingIndex(i);

            // Glyph + label centred as one group with 16 units of air between them (no divider: it crowded the pill).
            const float barWidth = 8f, barHeight = 26f, barGap = 6f, groupGap = 16f, fontSize = 30f;
            const float glyphWidth = 2f * barWidth + barGap;
            TMP_Text pauseLabel = pauseButton.GetComponentInChildren<TMP_Text>(true);
            float labelWidth = 88f;
            if (pauseLabel != null)
            {
                pauseLabel.text = "Pausa";
                Style(pauseLabel, titleFont, fontSize, Color.white, TextAlignmentOptions.Center);
                pauseLabel.textWrappingMode = TextWrappingModes.NoWrap;
                labelWidth = Mathf.Min(HudPauseWidth - 2f * 28f - glyphWidth - groupGap, pauseLabel.GetPreferredValues("Pausa").x);
            }
            float groupLeft = -(glyphWidth + groupGap + labelWidth) * .5f;
            for (int i = 0; i < 2; i++)
            {
                Image glyph = Panel("PauseGlyph" + i, pauseRect, new Vector2(groupLeft + barWidth * .5f + i * (barWidth + barGap), 1f),
                    new Vector2(barWidth, barHeight), Color.white);
                glyph.sprite = CelebrationSprites.Rounded; glyph.type = Image.Type.Sliced;
                glyph.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(barWidth * .5f);
            }
            if (pauseLabel != null)
            {
                // A little extra box width so the outline is never clipped; the text stays centred on its own width.
                Place(pauseLabel.rectTransform, pauseRect, new Vector2(groupLeft + glyphWidth + groupGap + labelWidth * .5f, 3f), new Vector2(labelWidth + 12f, 44f));
                foreach (Shadow legacy in pauseLabel.GetComponents<Shadow>()) legacy.enabled = false;
                Outline(pauseLabel, new Color32(16, 52, 132, 255), .2f);
                pauseLabel.transform.SetAsLastSibling();
            }
            ColorBlock colors = pauseButton.colors;
            colors.normalColor = colors.selectedColor = Color.white;
            colors.highlightedColor = ButtonHoverTint;
            colors.pressedColor = new Color(.85f, .89f, .95f); colors.disabledColor = new Color(.75f, .78f, .84f, 1f);
            colors.colorMultiplier = 1f; colors.fadeDuration = .08f;
            pauseButton.colors = colors;
            pauseButton.transition = Selectable.Transition.ColorTint;
            pauseButton.targetGraphic = fill;
            if (pauseButton.GetComponent<MenuButtonFeedback>() == null) pauseButton.gameObject.AddComponent<MenuButtonFeedback>();
        }

        /// <summary>
        /// The HUD "Pausa" from its finished artwork (<see cref="GameplayTheme.hudPauseButton"/>: background, outline,
        /// gloss, glyph and text are all in the PNG). The button's own Image shows it as a Simple sprite with preserved
        /// aspect, as tall as the HUD and as wide as its proportions ask, at the right end of the row. Nothing is drawn
        /// on top of it except the hover light (a white silhouette of the same artwork, invisible at rest). The scene's
        /// label is hidden (the text is in the art); the Button, its click and PauseRequested are untouched. Hover and
        /// press: <see cref="HudButtonAnimator"/> (uniform scale + light, unscaled time), the press also darkens the art
        /// a touch through the Button's colour tint.
        /// </summary>
        private void BuildPauseButtonArt(RectTransform hud, float height, Sprite art, Sprite glow)
        {
            var pauseRect = (RectTransform)pauseButton.transform;
            pauseRect.SetParent(hud, false);
            pauseRect.SetAsLastSibling();
            pauseRect.localScale = Vector3.one;
            float width = height * art.rect.width / art.rect.height;
            Fixed(pauseButton.gameObject, width, height);
            // No flat uGUI shadow/outline copies of the artwork (they caused doubled edges before).
            foreach (Shadow effect in pauseButton.GetComponents<Shadow>()) Destroy(effect);

            Image image = pauseButton.GetComponent<Image>();
            image.sprite = art; image.type = Image.Type.Simple; image.preserveAspect = true;
            image.useSpriteMesh = false;
            image.color = Color.white; image.raycastTarget = true;

            // The text and the glyph are part of the art: the scene's label would duplicate them.
            TMP_Text label = pauseButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.gameObject.SetActive(false);

            Image light = null;
            if (glow != null)
            {
                light = Layer("HoverLight", pauseRect, glow, Color.white, 0f, Vector2.zero, 1f);
                light.type = Image.Type.Simple; light.preserveAspect = true;
            }

            ColorBlock colors = pauseButton.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.9f, .93f, .97f);
            colors.disabledColor = new Color(.75f, .78f, .84f, 1f);
            colors.colorMultiplier = 1f; colors.fadeDuration = .08f;
            pauseButton.colors = colors;
            pauseButton.transition = Selectable.Transition.ColorTint;
            pauseButton.targetGraphic = image;

            // One animation only: the HUD animator replaces the generic menu feedback (both scale the transform).
            if (pauseButton.TryGetComponent(out MenuButtonFeedback feedback)) Destroy(feedback);
            if (pauseButton.TryGetComponent(out Animator animator)) animator.enabled = false;
            HudButtonAnimator hover = pauseButton.GetComponent<HudButtonAnimator>();
            if (hover == null) hover = pauseButton.gameObject.AddComponent<HudButtonAnimator>();
            hover.Configure(light);
        }

        // =====================================================================================================
        // Data
        // =====================================================================================================

        /// <summary>
        /// Paints the player pill after the active piece (by its id from the setup): a soft tint as background (never a
        /// saturated colour behind text), the piece colour on the edge, the avatar ring and the "Sua vez" tag (deepened
        /// for white text when needed). When the active player changes, the colours glide over and the avatar pulses.
        /// </summary>
        private void ApplyHudPlayer(PlayerData active, bool changed)
        {
            if (active == null) return;
            Color piece = PlayerCharacters.IsValid(active.CharacterId) ? PlayerCharacters.Color(active.CharacterId) : active.Color;
            if (!hudColorSet || !isActiveAndEnabled) { ApplyHudPlayerColor(piece, true); return; }
            if (changed)
            {
                Color from = hudPlayerColor;
                if (hudColorTween != null) StopCoroutine(hudColorTween);
                hudColorTween = StartCoroutine(UIMotion.Tween(.35f, t => ApplyHudPlayerColor(Color.Lerp(from, piece, UIMotion.EaseOutCubic(t)), true)));
                if (hudAvatar != null) StartCoroutine(UIMotion.Pop(hudAvatar, .14f, .42f));
            }
            else ApplyHudPlayerColor(piece, true);
        }

        private void ApplyHudPlayerColor(Color piece, bool fromPlayer)
        {
            hudPlayerColor = piece;
            hudColorSet |= fromPlayer;
            Color edge = FrameTone(piece);
            if (hudPlayerEdge != null) hudPlayerEdge.color = edge;
            if (hudPlayerFill != null) hudPlayerFill.color = Color.Lerp(piece, Color.white, .8f);
            if (hudAvatarRing != null) hudAvatarRing.color = edge;
            if (playerAccent != null) playerAccent.color = Color.Lerp(piece, Color.white, .62f);
            if (turnPill != null) turnPill.color = ReadableTone(piece);
        }

        /// <summary>
        /// Mini portraits of the team, right-aligned in their area: the spacing shrinks with more players (six never
        /// spill out), the active player is a little bigger and in front, arrived players carry a star, players who
        /// withdrew stay faded and without a star.
        /// </summary>
        private void RefreshTeam(GameManager game)
        {
            if (teamPortraits == null) return;
            var players = game.Players.Players;
            float size = players.Count > 4 ? .9f : 1f;
            float portraitWidth = 40f * size;
            float spacing = players.Count > 1 ? Mathf.Min(38f, (TeamPortraitArea - portraitWidth) / (players.Count - 1)) : 0f;
            float right = TeamSegmentWidth * .5f - 26f - portraitWidth * .5f;
            float start = right - (players.Count - 1) * spacing;
            for (int i = 0; i < teamPortraits.Length; i++)
            {
                Image portrait = teamPortraits[i];
                portrait.gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                bool arrived = game.Journey.IsPlayerFinished(i);
                bool withdrew = game.Journey.IsWithdrawn(i);
                bool active = i == game.Turns.ActiveIndex && !game.Journey.IsFinished && !withdrew;
                portrait.sprite = catalog.GetSprite(players[i].CharacterId);
                portrait.color = withdrew ? new Color(.62f, .66f, .72f, .4f) : arrived || active ? Color.white : new Color(1f, 1f, 1f, .6f);
                portrait.rectTransform.sizeDelta = new Vector2(40f, 58f) * size;
                portrait.rectTransform.anchoredPosition = new Vector2(start + i * spacing, active ? 1f : -3f);
                portrait.rectTransform.localScale = Vector3.one * (active ? 1.14f : 1f);
                teamStars[i].gameObject.SetActive(arrived);
            }
            // The active player is drawn in front of the others.
            for (int i = 0; i < players.Count && i < teamPortraits.Length; i++)
                if (i == game.Turns.ActiveIndex) teamPortraits[i].transform.SetAsLastSibling();
        }
    }
}
