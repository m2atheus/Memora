using System;
using System.Collections.Generic;
using Memora.Core;
using Memora.Gameplay;
using Memora.Models;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// "Melhores tempos": the local records, opened by "Recordes" on the main menu. Built once in code in the menu's
    /// visual language (the approved frame: rounded blue header, cream body; capsule buttons), no generic table:
    ///   RecordsOverlay (dim, modal)
    ///   └ RecordsPanel ─ frame, "Melhores tempos" title with sparkles
    ///     ├ ModeTabs ─ "Solo" | "Multijogador"            DifficultyTabs ─ "Fácil" | "Médio" | "Difícil"
    ///     ├ Entries ─ top 10 in two columns (1-5, 6-10): position (gold, silver, bronze medals for the top 3, a
    ///     │           numbered badge after), the character, the name, the date (and the number of players in
    ///     │           multiplayer) and the time in a capsule with a stopwatch
    ///     ├ Empty ─ friendly message when the leaderboard has no time yet
    ///     └ BackButton "Voltar"
    /// Every text is TMP; the sprites (medals, stopwatch) carry no text.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RankingUI : MonoBehaviour
    {
        public const int Rows = RankingService.TopCount;
        private static readonly Vector2 PanelSize = new Vector2(1160f, 860f);
        private const float FrameScale = .9f;
        private const float RowWidth = 520f, RowHeight = 74f, RowGap = 12f, ColumnGap = 24f;

        private static readonly Color Navy = new Color32(22, 52, 120, 255);
        private static readonly Color Muted = new Color32(92, 108, 138, 255);
        private static readonly Color RowEdge = new Color32(196, 210, 232, 255);
        private static readonly Color RowFill = new Color32(255, 255, 255, 255);

        private sealed class Chip
        {
            public RectTransform root;
            public Image edge, fill;
            public TMP_Text label;
            public Button button;
        }

        private sealed class Row
        {
            public RectTransform root;
            public Image edge, fill, badge, portrait, timeIcon;
            public TMP_Text position, name, detail, time;
        }

        private GameplayTheme theme;
        private CharacterCatalog catalog;
        private TMP_FontAsset titleFont, bodyFont;
        private RectTransform panel;
        private ModalAnimator modal;
        private TMP_Text title, emptyText;
        private GameObject emptyState;
        private Button backButton;
        private readonly Dictionary<RankingMode, Chip> modeChips = new Dictionary<RankingMode, Chip>();
        private readonly Dictionary<GameDifficulty, Chip> difficultyChips = new Dictionary<GameDifficulty, Chip>();
        private readonly List<Row> rows = new List<Row>();
        private readonly List<string> shownNames = new List<string>();
        private readonly List<string> shownTimes = new List<string>();
        private RankingService service;

        public RankingMode Mode { get; private set; } = RankingMode.Solo;
        public GameDifficulty Difficulty { get; private set; } = ChallengePhases.DefaultDifficulty;
        public bool IsShown => modal != null && modal.IsShown;
        /// <summary>Names of the leaderboard shown, best first.</summary>
        public IReadOnlyList<string> ShownNames => shownNames;
        /// <summary>Formatted times of the leaderboard shown, best first.</summary>
        public IReadOnlyList<string> ShownTimes => shownTimes;
        public bool EmptyVisible => emptyState != null && emptyState.activeSelf;
        public Button BackButton => backButton;

        /// <summary>"Voltar" (or the panel closed): the menu takes the focus back.</summary>
        public event Action Closed;

        /// <summary>Builds the screen as the last child of <paramref name="canvas"/> (hidden), scaled with <paramref name="content"/>.</summary>
        public static RankingUI Create(Transform canvas, Transform content, GameplayTheme theme, CharacterCatalog catalog, TMP_FontAsset fallbackFont)
        {
            RectTransform overlay = UISkin.NewRect("RecordsOverlay", canvas, Vector2.zero, Vector2.zero);
            overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.SetAsLastSibling();
            Image dim = overlay.gameObject.AddComponent<Image>();
            dim.color = theme != null ? theme.pauseDim : new Color32(16, 43, 73, 150);
            dim.raycastTarget = true;
            overlay.gameObject.AddComponent<CanvasGroup>();
            RankingUI ui = overlay.gameObject.AddComponent<RankingUI>();
            ui.Build(content, theme, catalog, fallbackFont);
            return ui;
        }

        private void Build(Transform content, GameplayTheme source, CharacterCatalog characters, TMP_FontAsset fallbackFont)
        {
            theme = source;
            catalog = characters;
            titleFont = theme != null && theme.titleFont != null ? theme.titleFont : fallbackFont;
            bodyFont = theme != null && theme.bodyFont != null ? theme.bodyFont : fallbackFont;
            MenuPanelArt art = theme != null ? theme.menuPanelArt : null;

            panel = UISkin.NewRect("RecordsPanel", transform, Vector2.zero, PanelSize);
            title = UISkin.Label("Title", panel, Vector2.zero, new Vector2(640f, 90f), 52f, titleFont, Color.white, TextAlignmentOptions.Center);
            title.text = "Melhores tempos";
            float top = PanelSize.y * .5f, header;
            if (art != null && art.HasFrame)
            {
                panel.gameObject.AddComponent<Image>().color = Color.clear;
                MemoraPanelStyle.Frame(panel, art, FrameScale);
                MemoraPanelStyle.HeaderTitle(title, panel, art, FrameScale, titleFont, 54f, 640f);
                header = MemoraPanelStyle.HeaderHeight(art, FrameScale);
            }
            else
            {
                header = 110f;
                UISkin.HeaderCard(panel, theme != null ? theme.roundedPanel : CelebrationSprites.Rounded, PanelSize, header,
                    new Color32(36, 99, 196, 255), new Color32(251, 249, 244, 255), new Color32(236, 244, 255, 255));
                UISkin.Place(title.rectTransform, panel, new Vector2(0f, UISkin.HeaderCenter(PanelSize, header) + 2f), new Vector2(640f, 80f));
                UISkin.Style(title, titleFont, 50f, Color.white, TextAlignmentOptions.Center);
                UISkin.SetOutline(title, new Color32(16, 46, 112, 255), .22f);
            }
            // Header composition: the gold stopwatch and the title, centred together, a small star on each side.
            BuildHeader(art, header);

            // Selectors: mode on the left, difficulty on the right, on one line under the header. Every chip has the
            // same size and the same gap.
            float chipsY = top - header - 28f - 30f;
            float modeWidth = ChipSize.x, difficultyWidth = ChipSize.x, gap = ChipGap;
            float modeLeft = -PanelSize.x * .5f + 60f;
            int m = 0;
            foreach (RankingMode mode in new[] { RankingMode.Solo, RankingMode.Multiplayer })
            {
                RankingMode value = mode;
                Chip chip = BuildChip("Mode" + mode, mode == RankingMode.Solo ? "Solo" : "Multijogador",
                    new Vector2(modeLeft + modeWidth * .5f + m * (modeWidth + gap), chipsY), ChipSize, () => Select(value, Difficulty));
                modeChips[mode] = chip;
                m++;
            }
            float difficultyRight = PanelSize.x * .5f - 60f;
            GameDifficulty[] difficulties = GameDifficulties.Selectable;
            for (int i = 0; i < difficulties.Length; i++)
            {
                GameDifficulty value = difficulties[i];
                float x = difficultyRight - difficultyWidth * .5f - (difficulties.Length - 1 - i) * (difficultyWidth + gap);
                difficultyChips[value] = BuildChip("Difficulty" + value, GameDifficulties.Label(value), new Vector2(x, chipsY),
                    ChipSize, () => Select(Mode, value));
            }

            // Top 10 in two columns.
            float listTop = chipsY - 30f - 28f;
            RectTransform list = UISkin.NewRect("Entries", panel, Vector2.zero, new Vector2(RowWidth * 2f + ColumnGap, 5f * RowHeight + 4f * RowGap));
            list.anchoredPosition = new Vector2(0f, listTop - list.sizeDelta.y * .5f);
            for (int i = 0; i < Rows; i++)
            {
                int column = i / 5, line = i % 5;
                Vector2 position = new Vector2((column == 0 ? -1f : 1f) * (RowWidth + ColumnGap) * .5f,
                    list.sizeDelta.y * .5f - RowHeight * .5f - line * (RowHeight + RowGap));
                rows.Add(BuildRow(list, i, position));
            }

            // Nothing recorded yet: a friendly line, never an error.
            var empty = UISkin.NewRect("Empty", panel, list.anchoredPosition, new Vector2(800f, 300f));
            emptyState = empty.gameObject;
            UISkin.Picture("Stopwatch", empty, CelebrationSprites.StopwatchBadge, new Vector2(0f, 62f), new Vector2(130f, 130f));
            emptyText = UISkin.Label("Text", empty, new Vector2(0f, -66f), new Vector2(780f, 110f), 30f, bodyFont, Navy, TextAlignmentOptions.Center);
            emptyText.text = "Ainda não há tempos aqui.\nTermine uma partida para entrar no ranking!";
            emptyState.SetActive(false);

            backButton = BuildBackButton(art, new Vector2(0f, -PanelSize.y * .5f + 46f + 43f));
            backButton.onClick.AddListener(Hide);

            modal = gameObject.AddComponent<ModalAnimator>();
            gameObject.SetActive(false);
            modal.Configure(panel, content, theme != null ? theme.modalSeconds : .24f);
        }

        // =====================================================================================================
        // Header ("Melhores tempos")
        // =====================================================================================================

        // Lettering of this screen: Memora Rounded SemiBold (rounded, lighter than Titan One), regular weight (no faux
        // bold), white with a thin, crisp navy outline; no underlay, no softness, no dilate. The material is created
        // for this screen only (the font's shared material and other menus are untouched).
        private static readonly Color TitleNavy = new Color32(14, 40, 104, 255);
        private const float TitleSize = 52f, TitleOutline = .14f, ButtonOutline = .12f;
        private const float TitleIcon = 60f, TitleIconGap = 16f, StarGap = 22f;

        private RectTransform titleIcon;
        private readonly List<RectTransform> titleStars = new List<RectTransform>();
        private readonly List<Material> ownMaterials = new List<Material>();

        /// <summary>
        /// The header's composition, centred in the blue band (the band artwork is unchanged):  ✦  ⏱ Melhores tempos  ✦
        /// • the title in clean white lettering with a thin navy outline (see <see cref="CleanMaterial"/>);
        /// • the gold stopwatch at the left of the title, sized to the lettering (cap height plus a little);
        /// • one small yellow star on each side of the group, at the same distance, never on the letters.
        /// </summary>
        private void BuildHeader(MenuPanelArt art, float header)
        {
            RectTransform titleRect = title.rectTransform;
            // The frame's own sparkles hug the title only; they are replaced by one star on each side of the group.
            foreach (string name in new[] { "SparkleLeft", "SparkleRight" })
            {
                Transform old = panel.Find(name);
                if (old != null) old.gameObject.SetActive(false);
            }

            titleIcon = UISkin.Picture("TitleIcon", panel, CelebrationSprites.StopwatchGold, Vector2.zero, Vector2.one * TitleIcon).rectTransform;
            MatchTitleAnchors(titleIcon);

            Sprite star = art != null && art.headerSparkle != null ? art.headerSparkle : CelebrationSprites.Sparkle;
            Vector2 starSize = art != null && art.headerSparkle != null ? art.headerSparkle.rect.size * FrameScale * .72f : new Vector2(28f, 28f);
            for (int side = -1; side <= 1; side += 2)
            {
                RectTransform rect = UISkin.Picture(side < 0 ? "TitleStarLeft" : "TitleStarRight", panel, star, Vector2.zero, starSize).rectTransform;
                MatchTitleAnchors(rect);
                // The artwork is the left sparkle; the right one is its mirror.
                rect.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
                titleStars.Add(rect);
            }
            titleRect.SetAsLastSibling();

            ApplyClean(title, bodyFont, TitleSize, Color.white, TitleNavy, TitleOutline);
            title.enableAutoSizing = false;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.alignment = TextAlignmentOptions.Center;
            LayoutHeader();
        }

        /// <summary>
        /// Clean SDF lettering for this screen: the given font at its own weight (FontStyles.Normal, no faux bold),
        /// character spacing 0, and a dedicated material copy with face dilate 0, outline <paramref name="outlineWidth"/>
        /// at softness 0, and no underlay/glow/bevel. Assigned as the shared material, so nothing creates a per-label
        /// instance with the old effects afterwards. Shader ratios are recomputed so the outline is never clipped.
        /// </summary>
        private void ApplyClean(TMP_Text label, TMP_FontAsset font, float size, Color face, Color outline, float outlineWidth)
        {
            if (font == null) return;
            label.font = font;
            label.fontSharedMaterial = CleanMaterial(font, outline, outlineWidth);
            label.fontStyle = FontStyles.Normal;
            label.characterSpacing = 0f;
            label.fontSize = label.fontSizeMax = size;
            label.color = face;
            label.UpdateMeshPadding();
        }

        private Material CleanMaterial(TMP_FontAsset font, Color outline, float width)
        {
            foreach (Material existing in ownMaterials)
                if (existing != null && existing.mainTexture == font.material.mainTexture
                    && Mathf.Approximately(existing.GetFloat(ShaderUtilities.ID_OutlineWidth), width)
                    && existing.GetColor(ShaderUtilities.ID_OutlineColor) == outline) return existing;
            Material material = new Material(font.material)
            {
                name = font.name + " - Melhores tempos" + (width > 0f ? " Outline" : string.Empty),
                hideFlags = HideFlags.DontSave
            };
            material.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            material.DisableKeyword("UNDERLAY_INNER");
            material.DisableKeyword(ShaderUtilities.Keyword_Glow);
            material.DisableKeyword(ShaderUtilities.Keyword_Bevel);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            material.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, outline);
            if (material.HasProperty(ShaderUtilities.ID_UnderlayDilate)) material.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0f);
            if (material.HasProperty(ShaderUtilities.ID_UnderlaySoftness)) material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            ShaderUtilities.UpdateShaderRatios(material);
            ownMaterials.Add(material);
            return material;
        }

        private void OnDestroy()
        {
            foreach (Material material in ownMaterials) if (material != null) Destroy(material);
            ownMaterials.Clear();
        }

        /// <summary>Same anchors, pivot and height line as the title (whichever header the panel uses).</summary>
        private void MatchTitleAnchors(RectTransform rect)
        {
            RectTransform titleRect = title.rectTransform;
            rect.anchorMin = titleRect.anchorMin;
            rect.anchorMax = titleRect.anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
        }

        /// <summary>
        /// [star] 22 [icon 60] 16 [title] 22 [star], the whole group centred in the band, from the title's real width.
        /// </summary>
        private void LayoutHeader()
        {
            if (titleIcon == null) return;
            RectTransform titleRect = title.rectTransform;
            float y = titleRect.anchoredPosition.y;
            float width = title.GetPreferredValues(title.text).x;
            if (title.isActiveAndEnabled)
            {
                title.ForceMeshUpdate();
                if (title.textBounds.size.x > 1f && !float.IsInfinity(title.textBounds.size.x)) width = title.textBounds.size.x;
            }
            width = Mathf.Clamp(width, 200f, 640f);
            float group = TitleIcon + TitleIconGap + width, left = -group * .5f;
            titleIcon.anchoredPosition = new Vector2(left + TitleIcon * .5f, y + 1f);
            titleRect.sizeDelta = new Vector2(width + 12f, titleRect.sizeDelta.y);
            titleRect.anchoredPosition = new Vector2(left + TitleIcon + TitleIconGap + width * .5f, y);
            for (int i = 0; i < titleStars.Count; i++)
            {
                float side = i == 0 ? -1f : 1f;
                titleStars[i].anchoredPosition = new Vector2(side * (group * .5f + StarGap + titleStars[i].sizeDelta.x * .5f), y + 2f);
            }
        }

        // =====================================================================================================
        // Data
        // =====================================================================================================

        /// <summary>Opens the screen on a leaderboard (the file is read again, so a new record always shows).</summary>
        public void Show(RankingService records, RankingMode mode, GameDifficulty difficulty)
        {
            service = records;
            service?.Reload();
            modal.Show();
            Select(mode, difficulty);
            // Measured again now that the title is active (its real mesh width).
            LayoutHeader();
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(backButton.gameObject);
        }

        public void Hide()
        {
            if (!IsShown) return;
            modal.Hide();
            Closed?.Invoke();
        }

        /// <summary>Shows one leaderboard: Solo or Multijogador, in Fácil, Médio or Difícil.</summary>
        public void Select(RankingMode mode, GameDifficulty difficulty)
        {
            if (!GameDifficulties.IsSelectable(difficulty)) difficulty = ChallengePhases.DefaultDifficulty;
            Mode = mode;
            Difficulty = difficulty;
            foreach (KeyValuePair<RankingMode, Chip> chip in modeChips) StyleChip(chip.Value, chip.Key == mode);
            foreach (KeyValuePair<GameDifficulty, Chip> chip in difficultyChips) StyleChip(chip.Value, chip.Key == difficulty);
            List<RankingEntry> top = service != null ? service.Top(mode, difficulty) : new List<RankingEntry>();
            shownNames.Clear();
            shownTimes.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < top.Count;
                rows[i].root.gameObject.SetActive(used);
                if (used) Fill(rows[i], i + 1, top[i], mode);
            }
            emptyState.SetActive(top.Count == 0);
            emptyText.text = mode == RankingMode.Solo
                ? "Ainda não há tempos aqui.\nTermine uma partida sozinho para entrar no ranking!"
                : "Ainda não há tempos aqui.\nTermine uma partida em equipe para entrar no ranking!";
        }

        private void Fill(Row row, int placement, RankingEntry entry, RankingMode mode)
        {
            bool medal = placement <= 3;
            row.badge.sprite = medal ? CelebrationSprites.Medal(placement) : ProceduralSprites.Circle;
            row.badge.color = medal ? Color.white : new Color32(214, 230, 252, 255);
            row.badge.rectTransform.sizeDelta = medal ? new Vector2(46f, 60f) : new Vector2(46f, 46f);
            row.badge.rectTransform.anchoredPosition = new Vector2(-RowWidth * .5f + 42f, medal ? -4f : 0f);
            row.position.rectTransform.anchoredPosition = new Vector2(0f, medal ? 8f : 1f);
            row.position.text = placement + "º";
            row.position.color = medal ? Color.white : Navy;
            UISkin.SetOutline(row.position, medal ? (Color)new Color32(40, 52, 76, 255) : Color.clear, medal ? .26f : 0f);
            row.portrait.sprite = catalog != null ? catalog.GetSprite(entry.characterId) : null;
            row.portrait.enabled = row.portrait.sprite != null;
            row.name.text = entry.playerName;
            string date = RankingService.FormatDate(entry);
            row.detail.text = mode == RankingMode.Multiplayer ? $"{date} • {entry.participants} jogadores" : date;
            row.time.text = PlayerTimeTracker.Format(entry.seconds);
            // The top three rows are warmer (gold, silver, bronze edges); the others stay light.
            row.edge.color = placement == 1 ? new Color32(234, 180, 52, 255) : placement == 2 ? new Color32(176, 190, 210, 255)
                : placement == 3 ? new Color32(214, 150, 100, 255) : RowEdge;
            row.fill.color = placement == 1 ? new Color32(255, 246, 214, 255) : placement == 2 ? new Color32(244, 247, 251, 255)
                : placement == 3 ? new Color32(253, 241, 230, 255) : RowFill;
            shownNames.Add(entry.playerName);
            shownTimes.Add(row.time.text);
        }

        // =====================================================================================================
        // Pieces
        // =====================================================================================================

        private Chip BuildChip(string name, string text, Vector2 position, Vector2 size, Action click)
        {
            var chip = new Chip { root = UISkin.NewRect(name, panel, position, size) };
            float radius = size.y * .5f;
            // Flat rim and fill (no gloss over the text); the label is clean lettering without outline.
            chip.edge = Layer("Edge", chip.root, CelebrationSprites.Rounded, 0f, radius);
            chip.fill = Layer("Fill", chip.root, CelebrationSprites.Rounded, 2.5f, radius - 2.5f);
            chip.label = UISkin.Label("Label", chip.root, new Vector2(0f, 1f), size - new Vector2(24f, 12f), ChipFontSize, bodyFont, Navy, TextAlignmentOptions.Center);
            ApplyClean(chip.label, bodyFont, ChipFontSize, Navy, Color.clear, 0f);
            chip.label.text = text;
            chip.label.textWrappingMode = TextWrappingModes.NoWrap;
            chip.label.fontSizeMin = 20f;
            Image hit = chip.root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            chip.button = chip.root.gameObject.AddComponent<Button>();
            chip.button.targetGraphic = chip.fill;
            chip.button.transition = Selectable.Transition.None;
            chip.button.onClick.AddListener(() => click());
            chip.root.gameObject.AddComponent<MenuButtonFeedback>();
            return chip;
        }

        private static readonly Vector2 ChipSize = new Vector2(184f, 56f);
        private const float ChipGap = 12f, ChipFontSize = 28f;

        /// <summary>
        /// Selected: solid medium blue (#2F6FD6) with a deeper rim and white lettering (contrast about 4.9:1). Not
        /// selected: white with a soft blue-grey rim and navy lettering. Only colours change: same size, same text.
        /// </summary>
        private static void StyleChip(Chip chip, bool selected)
        {
            chip.edge.color = selected ? new Color32(29, 79, 168, 255) : new Color32(190, 206, 232, 255);
            chip.fill.color = selected ? new Color32(47, 111, 214, 255) : Color.white;
            chip.label.color = selected ? Color.white : Navy;
        }

        private Row BuildRow(Transform parent, int index, Vector2 position)
        {
            var row = new Row { root = UISkin.NewRect("Entry" + (index + 1), parent, position, new Vector2(RowWidth, RowHeight)) };
            float left = -RowWidth * .5f;
            row.edge = Layer("Edge", row.root, CelebrationSprites.Rounded, 0f, 26f);
            row.fill = Layer("Fill", row.root, CelebrationSprites.Rounded, 2.5f, 23.5f);
            Image gloss = Layer("Gloss", row.root, CelebrationSprites.RoundedGloss, 2.5f, 23.5f);
            gloss.color = new Color(1f, 1f, 1f, .45f);
            row.badge = UISkin.Picture("Badge", row.root, ProceduralSprites.Circle, new Vector2(left + 42f, 0f), new Vector2(46f, 46f));
            row.position = UISkin.Label("Placement", row.badge.rectTransform, Vector2.zero, new Vector2(44f, 30f), 21f, titleFont, Navy, TextAlignmentOptions.Center);
            row.position.textWrappingMode = TextWrappingModes.NoWrap;
            row.portrait = UISkin.Picture("Avatar", row.root, null, new Vector2(left + 104f, 1f), new Vector2(44f, 62f));
            Image divider = UISkin.Picture("Divider", row.root, null, new Vector2(left + 142f, 0f), new Vector2(3f, RowHeight - 30f));
            divider.color = new Color32(196, 210, 232, 255);
            divider.preserveAspect = false;
            float textLeft = left + 158f, pillWidth = 156f, pillX = RowWidth * .5f - 16f - pillWidth * .5f;
            float textRight = pillX - pillWidth * .5f - 12f;
            row.name = UISkin.Label("Name", row.root, new Vector2((textLeft + textRight) * .5f, 12f), new Vector2(textRight - textLeft, 36f), 27f, titleFont, Navy, TextAlignmentOptions.MidlineLeft);
            row.name.textWrappingMode = TextWrappingModes.NoWrap;
            row.name.fontSizeMin = 18f;
            row.detail = UISkin.Label("Detail", row.root, new Vector2((textLeft + textRight) * .5f, -19f), new Vector2(textRight - textLeft, 26f), 18f, bodyFont, Muted, TextAlignmentOptions.MidlineLeft);
            row.detail.textWrappingMode = TextWrappingModes.NoWrap;
            row.detail.fontSizeMin = 13f;
            // Time capsule: cream with a gold edge, stopwatch and the time in dark blue.
            RectTransform pill = UISkin.NewRect("Time", row.root, new Vector2(pillX, 0f), new Vector2(pillWidth, 44f));
            Layer("Edge", pill, CelebrationSprites.Rounded, 0f, 22f).color = new Color32(214, 150, 30, 255);
            Layer("Fill", pill, CelebrationSprites.Rounded, 2.5f, 19.5f).color = new Color32(255, 248, 228, 255);
            row.timeIcon = UISkin.Picture("Stopwatch", pill, CelebrationSprites.Stopwatch, new Vector2(-pillWidth * .5f + 24f, 0f), new Vector2(26f, 26f));
            row.timeIcon.color = Navy;
            row.time = UISkin.Label("Text", pill, new Vector2(16f, 1f), new Vector2(pillWidth - 52f, 34f), 22f, bodyFont, Navy, TextAlignmentOptions.Center);
            row.time.textWrappingMode = TextWrappingModes.NoWrap;
            row.time.fontSizeMin = 15f;
            row.time.fontStyle = FontStyles.Bold;
            row.root.gameObject.SetActive(false);
            return row;
        }

        private static readonly Color BackRim = new Color32(29, 79, 168, 255);
        private static readonly Color BackFill = new Color32(70, 140, 232, 255);      // RoundedGradient: 80% of it at the bottom
        private static readonly Color BackDepth = new Color32(22, 62, 140, 255);
        private const float BackFontSize = 36f, BackArrow = 30f, BackGlossRest = .32f, BackGlossHover = .5f;

        /// <summary>
        /// "Voltar" (same 300 x 86 capsule, same click): a crisp navy-blue rim with a short 3D lip, a soft blue
        /// gradient and a light top gloss that brightens a little on hover (with the menu's small scale lift); a white
        /// back arrow and the label in clean white lettering with a thin dark outline. No text shadow.
        /// </summary>
        private Button BuildBackButton(MenuPanelArt art, Vector2 position)
        {
            Vector2 size = new Vector2(300f, 86f);
            float radius = size.y * .5f;
            RectTransform rect = UISkin.NewRect("BackButton", panel, position, size);
            Layer("Depth", rect, CelebrationSprites.Rounded, 0f, radius).color = BackDepth;
            ((RectTransform)rect.Find("Depth")).anchoredPosition = new Vector2(0f, -4f);
            Layer("Edge", rect, CelebrationSprites.Rounded, 0f, radius).color = BackRim;
            Image fill = Layer("Fill", rect, CelebrationSprites.RoundedGradient, 3f, radius - 3f);
            fill.color = BackFill;
            Image gloss = Layer("Gloss", rect, CelebrationSprites.RoundedGloss, 3f, radius - 3f);
            gloss.color = new Color(1f, 1f, 1f, BackGlossRest);
            Image hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            // [arrow 30] 12 [Voltar], centred together.
            TMP_Text label = UISkin.Label("Label", rect, Vector2.zero, new Vector2(200f, 60f), BackFontSize, bodyFont, Color.white, TextAlignmentOptions.Center);
            ApplyClean(label, bodyFont, BackFontSize, Color.white, TitleNavy, ButtonOutline);
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = "Voltar";
            float text = Mathf.Min(label.GetPreferredValues(label.text).x, 200f), group = BackArrow + 12f + text;
            Image arrow = UISkin.Picture("Arrow", rect, CelebrationSprites.ArrowBack, new Vector2(-group * .5f + BackArrow * .5f, 1f), Vector2.one * BackArrow);
            arrow.color = Color.white;
            label.rectTransform.sizeDelta = new Vector2(text + 8f, 60f);
            label.rectTransform.anchoredPosition = new Vector2(-group * .5f + BackArrow + 12f + text * .5f, 2f);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            ColorBlock colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.88f, .91f, .95f);
            colors.disabledColor = new Color(.78f, .8f, .85f, 1f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            rect.gameObject.AddComponent<MenuButtonFeedback>();
            rect.gameObject.AddComponent<ButtonHoverGlow>().Configure(gloss, BackGlossRest, BackGlossHover);
            return button;
        }

        private static Image Layer(string name, RectTransform parent, Sprite sprite, float inset, float radius)
        {
            RectTransform rect = UISkin.NewRect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CelebrationSprites.CornerMultiplier(Mathf.Max(1f, radius));
            image.color = Color.white; image.raycastTarget = false;
            return image;
        }
    }
}
