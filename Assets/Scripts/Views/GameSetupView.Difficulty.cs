using System;
using System.Collections;
using System.Collections.Generic;
using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// Difficulty choice of "Preparar partida" ("Fácil | Médio | Difícil", each with a short description), shared by
    /// every participant of the match. With the approved art it is its own "Dificuldade" section of illustrated cards
    /// (<see cref="BuildIllustratedDifficulty"/>); the legacy look keeps the plain options under the counter
    /// (<see cref="BuildDifficultySelector"/>). Built once at startup; the rules of each difficulty are not touched.
    /// </summary>
    public sealed partial class GameSetupView
    {
        // Heights in canvas units: heading + 3 options + gaps = 220, which fits the free space of the quantity card
        // with six players (460 inner units - heading 44 - hint 54 - counter 88 - 3 gaps of 16 = 226).
        private const float DifficultyHeadingHeight = 40f, DifficultyOptionHeight = 52f, DifficultyGap = 8f;
        private const float RadioSize = 24f, RadioDotSize = 12f, TitleLeft = 50f, TitleWidth = 104f, DescriptionRight = 14f;

        private GameDifficulty difficulty = ChallengePhases.DefaultDifficulty;
        private readonly List<DifficultyOption> difficultyOptions = new List<DifficultyOption>();
        private DifficultyPalette difficultyPalette;
        private bool difficultyLocked;

        /// <summary>Difficulty selected for the new match (Médio until the players choose another one).</summary>
        public GameDifficulty Difficulty => difficulty;
        public event Action<GameDifficulty> DifficultyChanged;
        /// <summary>The option cards (Fácil, Médio, Difícil), for tests and editor previews.</summary>
        public int DifficultyOptionCount => difficultyOptions.Count;

        /// <summary>Selects one of the setup's difficulties; values that are not offered (e.g. Classic) are ignored.</summary>
        public bool SelectDifficulty(GameDifficulty value)
        {
            if (!GameDifficulties.IsSelectable(value)) return false;
            bool changed = value != difficulty;
            difficulty = value;
            RefreshDifficulty();
            if (changed) DifficultyChanged?.Invoke(difficulty);
            return true;
        }

        private sealed class DifficultyOption
        {
            public GameDifficulty value;
            public Button button;
            public Image card, radio, dot;
            public Outline border;
            public TMP_Text title, description;
            // Illustrated look (approved reference).
            public bool illustrated;
            public RectTransform visual, check;
            public Image rim, fill, checkFace;
            public IllustratedLook look;
            public bool shownSelected;
            public Coroutine motion;
        }

        private struct IllustratedLook
        {
            public Color fill, edge, selectedEdge, title, accent;
            public int stars;
        }

        // ---- Illustrated difficulty cards (inside "Dificuldade", 564 x 80 each, 16 apart). ----
        private static readonly Vector2 DifficultyCardSize = new Vector2(564f, 80f);
        private const float DifficultyCardsTop = 70f, DifficultyCardGap = 16f, DifficultyCardRadius = 16f;
        private const float DifficultyEdgeIdle = 2f, DifficultyEdgeSelected = 3.5f;
        private static readonly Color DifficultyDescriptionInk = new Color32(70, 82, 106, 255);

        private static IllustratedLook LookFor(GameDifficulty value)
        {
            switch (value)
            {
                case GameDifficulty.Easy:
                    return new IllustratedLook { fill = new Color32(234, 248, 229, 255), edge = new Color32(140, 206, 120, 255), selectedEdge = new Color32(46, 158, 58, 255),
                        title = new Color32(30, 116, 38, 255), accent = new Color32(52, 170, 66, 255), stars = 1 };
                case GameDifficulty.Hard:
                    return new IllustratedLook { fill = new Color32(255, 234, 234, 255), edge = new Color32(240, 164, 166, 255), selectedEdge = new Color32(214, 62, 74, 255),
                        title = new Color32(190, 34, 50, 255), accent = new Color32(222, 70, 82, 255), stars = 3 };
                default:
                    return new IllustratedLook { fill = new Color32(255, 246, 220, 255), edge = new Color32(240, 204, 108, 255), selectedEdge = new Color32(222, 156, 18, 255),
                        title = new Color32(146, 84, 8, 255), accent = new Color32(232, 158, 20, 255), stars = 2 };
            }
        }

        /// <summary>
        /// The three difficulties as horizontal cards (Fácil green, Médio gold, Difícil red): stars (1, 2 or 3 gold),
        /// a thin divider, the title and the description. The chosen one gets a stronger border and a check badge on
        /// the right; the others stay in their own colours, fully legible. Values and rules are not touched here.
        /// </summary>
        private void BuildIllustratedDifficulty(RectTransform section)
        {
            if (difficultyOptions.Count > 0) return;
            float left = (LeftWidth - DifficultyCardSize.x) * .5f;
            int index = 0;
            foreach (GameDifficulty value in GameDifficulties.Selectable)
            {
                var option = new DifficultyOption { value = value, illustrated = true, look = LookFor(value) };
                RectTransform root = UISkin.NewRect("DifficultyOption_" + value, section, Vector2.zero, Vector2.zero);
                PlaceTopLeft(root, section, left, DifficultyCardsTop + index * (DifficultyCardSize.y + DifficultyCardGap), DifficultyCardSize.x, DifficultyCardSize.y);
                Image hit = root.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                option.card = hit;
                option.button = root.gameObject.AddComponent<Button>();
                option.button.targetGraphic = hit;
                option.button.transition = Selectable.Transition.None;
                option.button.onClick.AddListener(() => SelectDifficulty(value));

                RectTransform visual = UISkin.NewRect("Visual", root, Vector2.zero, DifficultyCardSize);
                option.visual = visual;
                const float r = DifficultyCardRadius;
                Layer("Shadow", visual, CelebrationSprites.RoundedShadow, new Color(.25f, .2f, .1f, .12f), r, -CelebrationSprites.ShadowMargin(r), new Vector2(0f, -4f));
                option.rim = Layer("Edge", visual, CelebrationSprites.Rounded, option.look.edge, r, 0f, Vector2.zero);
                option.fill = Layer("Fill", visual, CelebrationSprites.Rounded, option.look.fill, r - DifficultyEdgeIdle, DifficultyEdgeIdle, Vector2.zero);
                Layer("Gloss", visual, CelebrationSprites.RoundedGloss, new Color(1f, 1f, 1f, .6f), r - DifficultyEdgeIdle, DifficultyEdgeIdle, Vector2.zero);
                Image light = Layer("HoverLight", visual, CelebrationSprites.Rounded, new Color(1f, 1f, 1f, 0f), r, 0f, Vector2.zero);

                // Stars: gold for the level, neutral for the rest.
                for (int s = 0; s < 3; s++)
                    UISkin.Picture("Star" + (s + 1), visual, s < option.look.stars ? SetupSprites.StarGold : SetupSprites.StarEmpty,
                        new Vector2(-DifficultyCardSize.x * .5f + 44f + s * 40f, 1f), new Vector2(38f, 38f));
                Image divider = UISkin.Picture("Divider", visual, null, new Vector2(-DifficultyCardSize.x * .5f + 172f, 0f), new Vector2(2.5f, 48f));
                divider.preserveAspect = false;
                divider.color = Color.Lerp(option.look.edge, option.look.fill, .25f);

                option.title = UISkin.Label("Title", visual, Vector2.zero, Vector2.zero, 30f, setupTitleFont, option.look.title, TextAlignmentOptions.MidlineLeft);
                option.title.text = GameDifficulties.Label(value);
                CleanTextMaterial.Apply(option.title, setupTitleFont, 30f, option.look.title, option.look.title, 0f, Color.clear, 0f);
                option.title.alignment = TextAlignmentOptions.BottomLeft;
                PlaceTopLeft(option.title.rectTransform, visual, 190f, 6f, 290f, 38f);
                option.description = UISkin.Label("Description", visual, Vector2.zero, Vector2.zero, 19f, setupBodyFont, DifficultyDescriptionInk, TextAlignmentOptions.TopLeft);
                option.description.text = GameDifficulties.Description(value);
                CleanTextMaterial.Apply(option.description, setupBodyFont, 19f, DifficultyDescriptionInk, DifficultyDescriptionInk, 0f, Color.clear, 0f, .04f);
                option.description.alignment = TextAlignmentOptions.TopLeft;
                option.description.enableAutoSizing = true; option.description.fontSizeMin = 16f; option.description.fontSizeMax = 19f;
                PlaceTopLeft(option.description.rectTransform, visual, 190f, 46f, 300f, 28f);

                // Check badge (shown on the chosen card): white rim, accent face, white check.
                RectTransform check = UISkin.NewRect("Check", visual, new Vector2(DifficultyCardSize.x * .5f - 20f - 23f, 0f), new Vector2(46f, 46f));
                UISkin.Picture("Rim", check, SetupSprites.Disc, Vector2.zero, new Vector2(46f, 46f)).color = Color.white;
                option.checkFace = UISkin.Picture("Face", check, SetupSprites.Disc, Vector2.zero, new Vector2(39f, 39f));
                option.checkFace.color = option.look.accent;
                UISkin.Picture("Mark", check, SetupSprites.Check, new Vector2(0f, -1f), new Vector2(28f, 28f)).color = Color.white;
                option.check = check;
                check.gameObject.SetActive(false);
                light.transform.SetSiblingIndex(option.title.transform.GetSiblingIndex());
                root.gameObject.AddComponent<ButtonHoverGlow>().Configure(light, 0f, .3f, 1.02f, .98f, .18f);

                difficultyOptions.Add(option);
                index++;
            }
            RefreshDifficulty();
        }

        private void RefreshIllustrated(DifficultyOption option, bool selected)
        {
            option.button.interactable = !difficultyLocked;
            if (selected == option.shownSelected && option.motion == null) { SetDifficultyLook(option, selected ? 1f : 0f); return; }
            option.shownSelected = selected;
            if (option.motion != null) StopCoroutine(option.motion);
            option.motion = null;
            if (!isActiveAndEnabled || !introPlayed) { SetDifficultyLook(option, selected ? 1f : 0f); return; }
            option.motion = StartCoroutine(AnimateDifficulty(option, selected));
        }

        /// <summary><paramref name="amount"/> 0 = idle, 1 = selected: border colour and width, the check badge.</summary>
        private static void SetDifficultyLook(DifficultyOption option, float amount)
        {
            option.rim.color = Color.Lerp(option.look.edge, option.look.selectedEdge, amount);
            float width = Mathf.Lerp(DifficultyEdgeIdle, DifficultyEdgeSelected, amount);
            RectTransform fill = option.fill.rectTransform;
            fill.offsetMin = new Vector2(width, width);
            fill.offsetMax = new Vector2(-width, -width);
            option.fill.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(DifficultyCardRadius - width);
            option.check.gameObject.SetActive(amount > .01f);
            option.check.localScale = Vector3.one * Mathf.Clamp01(amount);
        }

        private IEnumerator AnimateDifficulty(DifficultyOption option, bool selected)
        {
            float from = option.check.gameObject.activeSelf ? option.check.localScale.x : 0f;
            float to = selected ? 1f : 0f;
            yield return UIMotion.Tween(.24f, t =>
            {
                float k = selected ? UIMotion.EaseOutBack(t, 1.7f) : UIMotion.EaseOutCubic(t);
                SetDifficultyLook(option, Mathf.LerpUnclamped(from, to, k));
                if (selected) option.visual.localScale = Vector3.one * (1f + UIMotion.Bump(t) * .025f);
            });
            SetDifficultyLook(option, to);
            option.visual.localScale = Vector3.one;
            option.motion = null;
        }

        private struct DifficultyPalette
        {
            public Color idleFill, selectedFill, idleBorder, selectedBorder, title, selectedTitle, description, radioIdle, radioSelected;
            public float idleBorderWidth, selectedBorderWidth;
        }

        /// <summary>
        /// Adds the heading and the three options at the end of the quantity card. Safe to call once; without the
        /// card (an unexpected layout) nothing is built and the default difficulty is used.
        /// </summary>
        private void BuildDifficultySelector(Sprite rounded, TMP_FontAsset font, DifficultyPalette palette, Color headingColor, float headingSize)
        {
            if (difficultyOptions.Count > 0) return;
            RectTransform column = Find("QuantityColumn");
            if (column == null) return;
            difficultyPalette = palette;

            RectTransform section = UISkin.NewRect("DifficultySection", column, Vector2.zero, Vector2.zero);
            VerticalLayoutGroup layout = section.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = DifficultyGap;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            section.SetAsLastSibling();

            TMP_Text heading = UISkin.Label("DifficultyHeading", section, Vector2.zero, Vector2.zero, headingSize, font, headingColor, TextAlignmentOptions.MidlineLeft);
            heading.text = "Dificuldade";
            heading.fontStyle = FontStyles.Bold;
            heading.textWrappingMode = TextWrappingModes.NoWrap;
            Height(heading.gameObject, DifficultyHeadingHeight);

            foreach (GameDifficulty value in GameDifficulties.Selectable)
                difficultyOptions.Add(BuildOption(section, value, rounded, font));
            RefreshDifficulty();
        }

        private DifficultyOption BuildOption(RectTransform parent, GameDifficulty value, Sprite rounded, TMP_FontAsset font)
        {
            var option = new DifficultyOption { value = value };
            option.card = UISkin.Panel("DifficultyOption_" + value, parent, rounded, Vector2.zero, Vector2.zero, difficultyPalette.idleFill);
            option.card.raycastTarget = true;
            option.card.pixelsPerUnitMultiplier = 1.6f;
            Height(option.card.gameObject, DifficultyOptionHeight);
            option.button = option.card.gameObject.AddComponent<Button>();
            MemoraPanelStyle.Interaction(option.button, option.card);
            option.border = AddBorder(option.card);
            option.button.onClick.AddListener(() => SelectDifficulty(value));
            RectTransform cardRect = option.card.rectTransform;

            // Radio mark: a ring that fills with a blue dot when selected (shape + colour, not colour alone).
            option.radio = UISkin.Picture("Radio", cardRect, ProceduralSprites.Circle, Vector2.zero, new Vector2(RadioSize, RadioSize));
            LeftAnchored(option.radio.rectTransform, 14f + RadioSize * .5f, RadioSize);
            Image hole = UISkin.Picture("Hole", option.radio.rectTransform, ProceduralSprites.Circle, Vector2.zero, new Vector2(RadioSize - 6f, RadioSize - 6f));
            hole.color = Color.white;
            option.dot = UISkin.Picture("Dot", option.radio.rectTransform, ProceduralSprites.Circle, Vector2.zero, new Vector2(RadioDotSize, RadioDotSize));

            option.title = UISkin.Label("Title", cardRect, Vector2.zero, Vector2.zero, 27f, font, difficultyPalette.title, TextAlignmentOptions.MidlineLeft);
            option.title.text = GameDifficulties.Label(value);
            option.title.fontStyle = FontStyles.Bold;
            option.title.fontSizeMin = 22f;
            option.title.textWrappingMode = TextWrappingModes.NoWrap;
            LeftAnchored(option.title.rectTransform, TitleLeft + TitleWidth * .5f, TitleWidth, DifficultyOptionHeight);

            option.description = UISkin.Label("Description", cardRect, Vector2.zero, Vector2.zero, 21f, font, difficultyPalette.description, TextAlignmentOptions.MidlineLeft);
            option.description.text = GameDifficulties.Description(value);
            // One line, shrinking a little (never below 17) rather than wrapping or being cut.
            option.description.fontSizeMin = 17f;
            option.description.textWrappingMode = TextWrappingModes.NoWrap;
            option.description.overflowMode = TextOverflowModes.Overflow;
            RectTransform descriptionRect = option.description.rectTransform;
            descriptionRect.anchorMin = new Vector2(0f, 0f);
            descriptionRect.anchorMax = new Vector2(1f, 1f);
            descriptionRect.pivot = new Vector2(.5f, .5f);
            descriptionRect.offsetMin = new Vector2(TitleLeft + TitleWidth + 6f, 0f);
            descriptionRect.offsetMax = new Vector2(-DescriptionRight, 0f);
            return option;
        }

        /// <summary>Selected card: tinted fill, thicker blue border, blue title and a filled radio mark.</summary>
        private void RefreshDifficulty()
        {
            foreach (DifficultyOption option in difficultyOptions)
            {
                bool selected = option.value == difficulty;
                if (option.illustrated) { RefreshIllustrated(option, selected); continue; }
                option.card.color = selected ? difficultyPalette.selectedFill : difficultyPalette.idleFill;
                option.border.effectColor = selected ? difficultyPalette.selectedBorder : difficultyPalette.idleBorder;
                float width = selected ? difficultyPalette.selectedBorderWidth : difficultyPalette.idleBorderWidth;
                option.border.effectDistance = new Vector2(width, -width);
                option.radio.color = selected ? difficultyPalette.radioSelected : difficultyPalette.radioIdle;
                option.dot.color = difficultyPalette.radioSelected;
                option.dot.enabled = selected;
                option.title.color = selected ? difficultyPalette.selectedTitle : difficultyPalette.title;
                option.button.interactable = !difficultyLocked;
            }
        }

        private void SetDifficultyBusy(bool value)
        {
            difficultyLocked = value;
            RefreshDifficulty();
        }

        private static Outline AddBorder(Graphic graphic)
        {
            Outline outline = graphic.gameObject.AddComponent<Outline>();
            outline.useGraphicAlpha = true;
            return outline;
        }

        private static void Height(GameObject target, float height)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null) element = target.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
            element.flexibleHeight = 0f;
        }

        /// <summary>Vertically centred element at a fixed distance from the card's left edge.</summary>
        private static void LeftAnchored(RectTransform rect, float centerX, float width, float height = -1f)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(centerX, 0f);
            rect.sizeDelta = new Vector2(width, height > 0f ? height : rect.sizeDelta.y);
        }
    }
}
