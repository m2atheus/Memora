using System;
using System.Collections.Generic;
using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// Difficulty choice of "Preparar partida": three rounded option cards ("Fácil | Médio | Difícil", each with a
    /// short description) under the player counter, inside the existing "Quantos vão jogar?" card. That card only
    /// had a counter and free space below it (the team list beside it is taller), so the options use that space and
    /// the panel keeps the height it already had with six players. Built once at startup, like the rest of the skin;
    /// the chosen difficulty is shared by every participant of the match.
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
        }

        private struct DifficultyPalette
        {
            public Color idleFill, selectedFill, idleBorder, selectedBorder, title, selectedTitle, description, radioIdle, radioSelected;
            public float idleBorderWidth, selectedBorderWidth;
        }

        /// <summary>Same colours as the approved panel (white inner cards, navy text, the menu's blue accents).</summary>
        private static DifficultyPalette ApprovedDifficultyPalette() => new DifficultyPalette
        {
            idleFill = Color.white,
            selectedFill = new Color32(222, 238, 255, 255),
            idleBorder = MemoraPanelStyle.SoftBorder,
            selectedBorder = MemoraPanelStyle.DepthBlue,
            title = MemoraPanelStyle.Navy,
            selectedTitle = MemoraPanelStyle.BlueOutline,
            description = MemoraPanelStyle.SoftInk,
            radioIdle = MemoraPanelStyle.SoftBorder,
            radioSelected = MemoraPanelStyle.DepthBlue,
            idleBorderWidth = 2f,
            selectedBorderWidth = 3f
        };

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
