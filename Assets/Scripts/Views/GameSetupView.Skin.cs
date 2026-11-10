using Memora.Gameplay;
using Memora.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.Views
{
    /// <summary>
    /// One-time restyle of the existing "Preparar partida" layout. The layout groups, inputs, counter and the
    /// character picker keep working as before; only presentation changes. With the approved artwork
    /// (MenuPanelArt) the screen uses the same components as the "Vamos jogar?" panel through MemoraPanelStyle:
    /// blue-header / cream frame, white inner cards, blue round buttons, green "Iniciar" and blue "Voltar".
    /// </summary>
    public sealed partial class GameSetupView
    {
        // From the panel's top edge to the body: covers the heading and the description (padding 32 + 102).
        private const float TitleBand = 150f;
        /// <summary>The approved frame at 77%: a 143-unit header, so six players still fit in 16:9.</summary>
        private const float SetupScale = .77f;
        private const float RowHeight = 60f, BadgeSize = 44f, CounterSize = 80f;
        private static readonly Vector2 PieceButtonSize = new Vector2(88f, 60f);
        private static readonly Vector2 StartSize = new Vector2(340f, 88f), BackSize = new Vector2(280f, 84f);
        /// <summary>Character picker: same frame at 80%, tall enough for the hint, two rows of pieces and "Fechar".</summary>
        private static readonly Vector2 PickerSize = new Vector2(1080f, 830f);
        private const float PickerScale = .8f;

        private void ApplySkin()
        {
            MenuPanelArt art = theme != null ? theme.menuPanelArt : null;
            if (art == null || !art.HasFrame) { ApplyLegacySkin(); return; }
            Canvas canvas = countLabel.canvas != null ? countLabel.canvas.rootCanvas : null;
            RectTransform panel = Find("SetupPanel");
            if (canvas == null || panel == null) return;
            Sprite rounded = theme.roundedPanel != null ? theme.roundedPanel
                : panel.TryGetComponent(out Image panelImage) ? panelImage.sprite : null;
            TMP_FontAsset font = theme.bodyFont != null ? theme.bodyFont : countLabel.font;

            // Same slow, whole clouds as the main menu, behind the content.
            Transform content = panel.parent;
            var ambience = UISkin.NewRect("Ambience", canvas.transform, Vector2.zero, Vector2.zero);
            ambience.anchorMin = Vector2.zero; ambience.anchorMax = Vector2.one;
            ambience.SetSiblingIndex(content.GetSiblingIndex());
            ambience.gameObject.AddComponent<AmbientDecor>().Build(theme, null);

            // ---- Frame: blue header with the title and its sparkles, cream body, blue 3D edge. ----
            MemoraPanelStyle.Frame(panel, art, SetupScale);
            float header = MemoraPanelStyle.HeaderHeight(art, SetupScale);
            if (panel.TryGetComponent(out VerticalLayoutGroup panelLayout))
            {
                panelLayout.spacing = 16f;
                panelLayout.padding = new RectOffset(52, 52, Mathf.RoundToInt(header + 14f), 34);
            }
            TMP_Text heading = FindText("Heading");
            if (heading != null) MemoraPanelStyle.HeaderTitle(heading, panel, art, SetupScale, font, 56f, 640f);
            TMP_Text description = FindText("Description");
            if (description != null)
            {
                UISkin.Style(description, font, 25f, MemoraPanelStyle.SoftInk, TextAlignmentOptions.Center);
                if (description.transform.parent.TryGetComponent(out VerticalLayoutGroup headerLayout)) headerLayout.childAlignment = TextAnchor.MiddleCenter;
            }

            // ---- Sections: white cards on the cream body, navy headings, both as tall as the row. ----
            RectTransform sections = Find("SetupContentRow");
            if (sections != null && sections.TryGetComponent(out HorizontalLayoutGroup sectionsLayout))
            {
                sectionsLayout.childControlHeight = true;
                sectionsLayout.childForceExpandHeight = true;
            }
            foreach (string name in new[] { "QuantityColumn", "MembersColumn" })
            {
                RectTransform section = Find(name);
                if (section != null && section.TryGetComponent(out Image sectionImage)) MemoraPanelStyle.InnerCard(sectionImage, rounded);
            }
            foreach (string name in new[] { "TeamHeading", "NamesHeading" })
            {
                TMP_Text sectionHeading = FindText(name);
                if (sectionHeading == null) continue;
                UISkin.Style(sectionHeading, font, 31f, MemoraPanelStyle.Navy, TextAlignmentOptions.MidlineLeft);
                sectionHeading.fontStyle = FontStyles.Bold;
            }
            TMP_Text teamHint = FindText("TeamHint");
            if (teamHint != null) UISkin.Style(teamHint, font, 23f, MemoraPanelStyle.SoftInk, TextAlignmentOptions.MidlineLeft);

            // ---- Player count: blue round "-" and "+" (the "Continuar" capsule), the count on a soft field. ----
            foreach (Button counter in new[] { fewerButton, moreButton })
            {
                Image image = counter.GetComponent<Image>();
                MemoraPanelStyle.Round(image, art.continueButton, CounterSize);
                MemoraPanelStyle.Interaction(counter, image);
                TMP_Text symbol = counter.GetComponentInChildren<TMP_Text>(true);
                if (symbol == null) continue;
                // An en dash has the same weight as the "+" (a hyphen looks tiny next to it).
                if (symbol.text.Trim() == "-") symbol.text = "–";
                UISkin.Place(symbol.rectTransform, counter.transform, new Vector2(0f, 3f), new Vector2(CounterSize, CounterSize));
                MemoraPanelStyle.ArtLabel(symbol, font, 54f, 44f, Color.white, MemoraPanelStyle.BlueOutline, .26f);
                MemoraPanelStyle.Underlay(symbol, Color.Lerp(MemoraPanelStyle.BlueOutline, Color.black, .25f));
            }
            var counterRow = (RectTransform)countLabel.transform.parent;
            Image pill = UISkin.Panel("CountPill", counterRow, rounded, Vector2.zero, new Vector2(260f, 72f), MemoraPanelStyle.FieldFocus);
            pill.pixelsPerUnitMultiplier = 32f / 36f;
            MemoraPanelStyle.Ignore(pill.gameObject);
            pill.rectTransform.SetAsFirstSibling();
            MemoraPanelStyle.Border(pill, MemoraPanelStyle.SoftBorder, 2f);
            UISkin.Style(countLabel, font, 40f, MemoraPanelStyle.Navy, TextAlignmentOptions.Center);
            countLabel.fontStyle = FontStyles.Bold;
            countPill = pill;
            // With many players the team card is taller: the counter sits centred in the free space instead of
            // leaving a large gap below it (the spacers take no room when there is none to spare).
            CenterInFreeSpace(counterRow);
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            FitCountPill();

            // ---- Team rows: blue number badge, rounded field, larger piece button with a "+" badge. ----
            foreach (TMP_InputField input in nameInputs) StyleRow(input, art, rounded, font);

            // ---- Actions: "Voltar" secondary (blue), "Iniciar" primary (green with the play icon). ----
            MemoraPanelStyle.CapsuleButton(backButton, art.continueButton, null, BackSize, font, 40f, Color.white, MemoraPanelStyle.BlueOutline);
            MemoraPanelStyle.CapsuleButton(startButton, art.newGameButton, art.playIcon, StartSize, font, 44f, Color.white, MemoraPanelStyle.GreenOutline);
            if (startButton.transform.parent.TryGetComponent(out LayoutElement actions)) actions.minHeight = actions.preferredHeight = 96f;
            UISkin.Style(feedbackLabel, font, 22f, MemoraPanelStyle.SoftInk, TextAlignmentOptions.Center);

            StylePickerFrame(art, rounded, font);
        }

        // ---- Player count pill: as wide as the room between "–" and "+" allows, with real inner padding. ----
        /// <summary>Visual distance between the pill and each round button.</summary>
        private const float CountPillButtonGap = 14f;
        /// <summary>Free space between the pill's edges and the text, on each side.</summary>
        private const float CountPillPadding = 22f;
        private const float CountPillMinWidth = 260f, CountPillMaxWidth = 300f, CountMinFontSize = 34f;
        private Image countPill;
        /// <summary>Label width the pill was last fitted to (the real width only exists after the first layout pass).</summary>
        private float fittedCountRoom = -1f;

        /// <summary>Re-fits the pill as soon as the layout gives the label its real width (and on any later resize).</summary>
        private void LateUpdate()
        {
            if (countPill != null && Mathf.Abs(countLabel.rectTransform.rect.width - fittedCountRoom) > .5f) FitCountPill();
        }

        /// <summary>
        /// Sizes the count pill from the space the layout gives the label (so it never reaches the "–"/"+" buttons)
        /// and keeps the text inside it with padding on both sides: "1 jogador" up to "6 jogadores" stay on one line
        /// and away from the edges; the longest ones shrink slightly (never below 34) instead of touching them.
        /// Safe to call again (the room only exists once the layout has run).
        /// </summary>
        private void FitCountPill()
        {
            if (countPill == null || countLabel == null) return;
            var counterRow = (RectTransform)countLabel.transform.parent;
            float spacing = counterRow.TryGetComponent(out HorizontalLayoutGroup row) ? row.spacing : 0f;
            float room = countLabel.rectTransform.rect.width;
            if (room <= 1f) return;
            fittedCountRoom = room;
            float width = Mathf.Clamp(room + 2f * (spacing - CountPillButtonGap), CountPillMinWidth, Mathf.Min(CountPillMaxWidth, room + 2f * spacing));
            countPill.rectTransform.sizeDelta = new Vector2(width, countPill.rectTransform.sizeDelta.y);
            // The pill is centred on the row; the label may be a little wider than the pill, so its text box is
            // inset by that difference plus the padding.
            float inset = Mathf.Max(0f, (room - width) * .5f) + CountPillPadding;
            countLabel.margin = new Vector4(inset, 0f, inset, 0f);
            countLabel.textWrappingMode = TextWrappingModes.NoWrap;
            countLabel.overflowMode = TextOverflowModes.Overflow;
            countLabel.fontSizeMin = CountMinFontSize;
        }

        private static void CenterInFreeSpace(RectTransform element)
        {
            Transform column = element.parent;
            if (column == null || !column.TryGetComponent(out VerticalLayoutGroup layout)) return;
            layout.childControlHeight = true;
            int index = element.GetSiblingIndex();
            Spacer("CounterSpacerAbove", column, index);
            Spacer("CounterSpacerBelow", column, index + 2);
        }

        private static void Spacer(string name, Transform parent, int siblingIndex)
        {
            RectTransform spacer = UISkin.NewRect(name, parent, Vector2.zero, Vector2.zero);
            LayoutElement element = spacer.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = 0f;
            element.flexibleHeight = 1f;
            spacer.SetSiblingIndex(siblingIndex);
        }

        private void StyleRow(TMP_InputField input, MenuPanelArt art, Sprite rounded, TMP_FontAsset font)
        {
            var row = (RectTransform)input.transform.parent;
            if (row.TryGetComponent(out LayoutElement rowSize)) rowSize.minHeight = rowSize.preferredHeight = RowHeight;
            Transform number = row.Find("Number");
            if (number != null && number.TryGetComponent(out Image badge))
            {
                MemoraPanelStyle.Round(badge, art.continueButton, BadgeSize);
                if (number.TryGetComponent(out LayoutElement badgeSize))
                {
                    badgeSize.minWidth = badgeSize.preferredWidth = BadgeSize;
                    badgeSize.minHeight = badgeSize.preferredHeight = BadgeSize;
                }
                TMP_Text digit = number.GetComponentInChildren<TMP_Text>(true);
                if (digit != null)
                {
                    MemoraPanelStyle.ArtLabel(digit, font, 26f, 20f, Color.white, MemoraPanelStyle.BlueOutline, .22f);
                    digit.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                }
            }
            if (input.TryGetComponent(out Image field))
            {
                field.sprite = rounded; field.type = Image.Type.Sliced; field.color = Color.white;
                field.pixelsPerUnitMultiplier = 1.6f;
                MemoraPanelStyle.Border(field, MemoraPanelStyle.SoftBorder, 2f);
            }
            if (input.TryGetComponent(out LayoutElement fieldSize)) fieldSize.minHeight = fieldSize.preferredHeight = RowHeight;
            ColorBlock colors = input.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(.98f, .99f, 1f);
            colors.selectedColor = colors.pressedColor = MemoraPanelStyle.FieldFocus;
            colors.disabledColor = new Color(.85f, .87f, .9f);
            input.colors = colors;
            if (input.textComponent != null)
            {
                input.textComponent.font = font; input.textComponent.fontSharedMaterial = font.material;
                input.textComponent.color = MemoraPanelStyle.Navy;
            }
            if (input.placeholder is TMP_Text placeholder) placeholder.color = new Color(MemoraPanelStyle.SoftInk.r, MemoraPanelStyle.SoftInk.g, MemoraPanelStyle.SoftInk.b, .75f);

            Button choose = null;
            foreach (Button candidate in row.GetComponentsInChildren<Button>(true)) if (candidate.name.StartsWith("ChoosePiece")) choose = candidate;
            if (choose == null || !choose.TryGetComponent(out Image chooseImage)) return;
            if (choose.TryGetComponent(out LayoutElement chooseSize))
            {
                chooseSize.minWidth = chooseSize.preferredWidth = PieceButtonSize.x;
                chooseSize.minHeight = chooseSize.preferredHeight = PieceButtonSize.y;
            }
            chooseImage.sprite = rounded; chooseImage.type = Image.Type.Sliced; chooseImage.color = Color.white;
            chooseImage.pixelsPerUnitMultiplier = 1.6f;
            MemoraPanelStyle.Border(chooseImage, MemoraPanelStyle.SoftBorder, 2f);
            MemoraPanelStyle.Interaction(choose, chooseImage);
            // Bigger miniature, with the "+" on a small blue badge in the corner.
            Transform portrait = choose.transform.Find("Portrait");
            if (portrait != null) UISkin.Place((RectTransform)portrait, choose.transform, new Vector2(-12f, 1f), new Vector2(46f, 56f));
            Transform hint = choose.transform.Find("ChangeHint");
            if (hint != null && hint.TryGetComponent(out TMP_Text plus))
            {
                Image plusBadge = UISkin.Picture("PlusBadge", choose.transform, null, new Vector2(26f, -13f), new Vector2(28f, 28f));
                MemoraPanelStyle.Round(plusBadge, art.continueButton, 28f);
                UISkin.Place(plus.rectTransform, plusBadge.transform, new Vector2(0f, 1f), new Vector2(28f, 28f));
                MemoraPanelStyle.ArtLabel(plus, font, 24f, 18f, Color.white, MemoraPanelStyle.BlueOutline, .2f);
            }
        }

        /// <summary>
        /// The piece picker in the same frame: title and sparkles in the header, the hint below it, the six choices
        /// (their selection outline untouched) and a blue "Fechar" capsule at the bottom.
        /// </summary>
        private void StylePickerFrame(MenuPanelArt art, Sprite rounded, TMP_FontAsset font)
        {
            RectTransform picker = Find("CharacterPicker");
            if (picker == null) return;
            if (picker.TryGetComponent(out Image dim)) dim.color = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            var card = (RectTransform)picker.Find("Panel");
            if (card == null) return;
            card.sizeDelta = PickerSize;
            MemoraPanelStyle.Frame(card, art, PickerScale);
            float top = PickerSize.y * .5f;
            float bodyTop = top - MemoraPanelStyle.HeaderHeight(art, PickerScale);
            TMP_Text pickerTitle = FindText("PickerTitle");
            if (pickerTitle != null) MemoraPanelStyle.HeaderTitle(pickerTitle, card, art, PickerScale, font, 52f, 640f);
            TMP_Text pickerHint = FindText("PickerHint");
            if (pickerHint != null)
            {
                UISkin.Place(pickerHint.rectTransform, card, new Vector2(0f, bodyTop - 29f), new Vector2(960f, 34f));
                UISkin.Style(pickerHint, font, 23f, MemoraPanelStyle.SoftInk, TextAlignmentOptions.Center);
            }
            // Two rows of choices below the hint: 244 tall each, 24 apart.
            float firstRow = bodyTop - 58f - 122f;
            foreach (Button choice in card.GetComponentsInChildren<Button>(true))
            {
                if (!choice.name.StartsWith("CharacterChoice_")) continue;
                var rect = (RectTransform)choice.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, rect.anchoredPosition.y > 0f ? firstRow : firstRow - 268f);
                if (choice.TryGetComponent(out Image image))
                {
                    image.sprite = rounded; image.type = Image.Type.Sliced; image.color = Color.white;
                    // A soft drop shadow; the existing Outline stays reserved for the selected piece.
                    UISkin.AddShadow(image, new Vector2(0f, -6f), .16f);
                }
                if (choice.GetComponent<MenuButtonFeedback>() == null) choice.gameObject.AddComponent<MenuButtonFeedback>();
                Transform colorName = choice.transform.Find("ColorName");
                if (colorName != null && colorName.TryGetComponent(out TMP_Text nameLabel))
                {
                    UISkin.Style(nameLabel, font, 27f, MemoraPanelStyle.Navy, TextAlignmentOptions.Center);
                    nameLabel.fontStyle = FontStyles.Bold;
                }
                Transform availability = choice.transform.Find("Availability");
                if (availability != null && availability.TryGetComponent(out TMP_Text status)) UISkin.Style(status, font, 20f, MemoraPanelStyle.SoftInk, TextAlignmentOptions.Center);
            }
            RectTransform close = Find("ClosePickerButton");
            if (close != null && close.TryGetComponent(out Button closeButton))
            {
                var size = new Vector2(240f, 72f);
                UISkin.Place(close, card, new Vector2(0f, firstRow - 268f - 122f - 14f - size.y * .5f), size);
                MemoraPanelStyle.CapsuleButton(closeButton, art.continueButton, null, size, font, 34f, Color.white, MemoraPanelStyle.BlueOutline);
            }
        }

        /// <summary>Previous look, kept only for a theme without the panel artwork.</summary>
        private void ApplyLegacySkin()
        {
            Canvas canvas = countLabel.canvas != null ? countLabel.canvas.rootCanvas : null;
            RectTransform panel = Find("SetupPanel");
            if (canvas == null || panel == null) return;
            Sprite rounded = theme != null && theme.roundedPanel != null ? theme.roundedPanel
                : panel.TryGetComponent(out Image panelImage) ? panelImage.sprite : null;
            TMP_FontAsset title = theme != null && theme.titleFont != null ? theme.titleFont : countLabel.font;
            TMP_FontAsset body = theme != null && theme.bodyFont != null ? theme.bodyFont : countLabel.font;
            Color ink = Pick(t => t.ink, new Color32(36, 70, 108, 255));
            Color secondary = Pick(t => t.secondaryInk, new Color32(62, 96, 128, 255));
            Color header = Pick(t => t.cardHeader, new Color32(22, 155, 170, 255));
            Color headerDeep = Pick(t => t.cardHeaderDeep, new Color32(11, 98, 112, 255));
            Color fieldBorder = Pick(t => t.fieldBorder, new Color32(139, 176, 226, 255));

            // Same slow, whole clouds as the main menu, behind the content.
            Transform content = panel.parent;
            var ambience = UISkin.NewRect("Ambience", canvas.transform, Vector2.zero, Vector2.zero);
            ambience.anchorMin = Vector2.zero; ambience.anchorMax = Vector2.one;
            ambience.SetSiblingIndex(content.GetSiblingIndex());
            ambience.gameObject.AddComponent<AmbientDecor>().Build(theme, null);

            // ---- Card: sky outline (blue stroke, white rim, sky frame with shine, clouds and sparkles) that follows
            // the panel's dynamic height; warm body below the title band. ----
            UISkin.SkyFrame(panel, rounded, TitleBand, Pick(t => t.skyBody, new Color32(251, 249, 244, 255)),
                Pick(t => t.skyFrame, new Color32(36, 99, 196, 255)), Pick(t => t.skyFrameStroke, new Color32(20, 58, 135, 255)),
                theme != null ? theme.skyFrameShine : .2f, theme != null ? theme.starYellow : null, theme != null ? theme.starSmall : null, false,
                235f, Pick(t => t.skyRim, new Color32(236, 244, 255, 255)));
            // Accent for the counter and piece buttons: same blue family as the frame (no teal on this screen).
            header = Pick(t => t.skyAccent, new Color32(43, 112, 206, 255));
            headerDeep = Pick(t => t.skyTitleOutline, new Color32(16, 46, 112, 255));
            if (panel.TryGetComponent(out VerticalLayoutGroup panelLayout))
            {
                // Content keeps clear of the thicker outline (stroke + rim + frame).
                panelLayout.spacing = 26f;
                panelLayout.padding = new RectOffset(46, 46, 32, 40);
            }

            TMP_Text heading = FindText("Heading");
            if (heading != null)
            {
                UISkin.Style(heading, title, 50f, Color.white, TextAlignmentOptions.MidlineLeft);
                UISkin.SetOutline(heading, headerDeep, .2f);
            }
            TMP_Text description = FindText("Description");
            if (description != null) UISkin.Style(description, body, 24f, Color.white, TextAlignmentOptions.MidlineLeft);

            // ---- Section 1: how many players (mint card, round teal counter buttons, count on a white pill). ----
            Section("QuantityColumn", rounded, Pick(t => t.quantityCard, new Color32(206, 241, 238, 255)), Pick(t => t.quantityBorder, new Color32(132, 207, 201, 255)));
            TMP_Text teamHeading = FindText("TeamHeading");
            if (teamHeading != null) UISkin.Style(teamHeading, title, 30f, ink, TextAlignmentOptions.MidlineLeft);
            TMP_Text teamHint = FindText("TeamHint");
            if (teamHint != null) UISkin.Style(teamHint, body, 22f, secondary, TextAlignmentOptions.MidlineLeft);
            foreach (Button counter in new[] { fewerButton, moreButton })
            {
                Image image = counter.GetComponent<Image>();
                image.sprite = rounded; image.type = Image.Type.Sliced; image.color = header;
                image.pixelsPerUnitMultiplier = .75f; // full circle at 80 px
                ColorBlock colors = counter.colors;
                colors.normalColor = Color.white; colors.highlightedColor = new Color(.93f, .98f, 1f); colors.selectedColor = Color.white;
                colors.pressedColor = new Color(.8f, .88f, .9f); colors.disabledColor = new Color(1f, 1f, 1f, .38f); colors.fadeDuration = .1f;
                counter.colors = colors;
                TMP_Text symbol = counter.GetComponentInChildren<TMP_Text>(true);
                if (symbol != null)
                {
                    UISkin.Style(symbol, title, 46f, Color.white, TextAlignmentOptions.Center);
                    UISkin.SetOutline(symbol, headerDeep, .18f);
                }
            }
            var counterRow = (RectTransform)countLabel.transform.parent;
            Image pill = UISkin.Panel("CountPill", counterRow, rounded, Vector2.zero, new Vector2(280f, 72f), Color.white);
            pill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            pill.rectTransform.SetAsFirstSibling();
            AddOutline(pill, Pick(t => t.quantityBorder, new Color32(132, 207, 201, 255)));
            UISkin.Style(countLabel, title, 40f, ink, TextAlignmentOptions.Center);

            // ---- Section 2: team (soft-blue card, numbered badges, defined white fields, piece buttons). ----
            Section("MembersColumn", rounded, Pick(t => t.membersCard, new Color32(224, 236, 255, 255)), Pick(t => t.membersBorder, new Color32(160, 192, 238, 255)));
            TMP_Text namesHeading = FindText("NamesHeading");
            if (namesHeading != null) UISkin.Style(namesHeading, title, 30f, ink, TextAlignmentOptions.MidlineLeft);
            foreach (TMP_InputField input in nameInputs)
            {
                Transform row = input.transform.parent;
                Transform number = row.Find("Number");
                if (number != null && number.TryGetComponent(out Image badge))
                {
                    badge.sprite = rounded; badge.type = Image.Type.Sliced;
                    badge.color = Pick(t => t.numberBadge, new Color32(59, 130, 220, 255));
                    TMP_Text digit = number.GetComponentInChildren<TMP_Text>(true);
                    if (digit != null)
                    {
                        UISkin.Style(digit, title, 24f, Color.white, TextAlignmentOptions.Center);
                        UISkin.SetOutline(digit, new Color32(25, 70, 150, 255), .18f);
                    }
                }
                if (input.TryGetComponent(out Image field)) { field.sprite = rounded; field.type = Image.Type.Sliced; field.color = Color.white; AddOutline(field, fieldBorder); }
                ColorBlock fieldColors = input.colors;
                fieldColors.normalColor = Color.white; fieldColors.highlightedColor = new Color(.97f, .99f, 1f);
                fieldColors.selectedColor = new Color(.92f, .98f, 1f); fieldColors.pressedColor = new Color(.9f, .96f, 1f);
                input.colors = fieldColors;
                if (input.textComponent != null) { input.textComponent.font = body; input.textComponent.fontSharedMaterial = body.material; input.textComponent.color = ink; }
                if (input.placeholder is TMP_Text placeholder) placeholder.color = Pick(t => t.placeholderInk, new Color32(128, 150, 178, 255));
                Button choose = null;
                foreach (Button candidate in row.GetComponentsInChildren<Button>(true)) if (candidate.name.StartsWith("ChoosePiece")) choose = candidate;
                if (choose != null && choose.TryGetComponent(out Image chooseImage))
                {
                    chooseImage.sprite = rounded; chooseImage.type = Image.Type.Sliced; chooseImage.color = Color.white;
                    AddOutline(chooseImage, fieldBorder);
                    if (choose.GetComponent<MenuButtonFeedback>() == null) choose.gameObject.AddComponent<MenuButtonFeedback>();
                    Transform hint = choose.transform.Find("ChangeHint");
                    if (hint != null && hint.TryGetComponent(out TMP_Text plus))
                    {
                        UISkin.Style(plus, title, 22f, header, TextAlignmentOptions.Center);
                        UISkin.SetOutline(plus, Color.white, .25f);
                    }
                }
            }

            // ---- Actions: proportional pills, secondary "Voltar" and primary "Iniciar". ----
            UISkin.StylePill(backButton, theme != null ? theme.menuSilver : null, 300f, null, title, 34f, ink, null);
            UISkin.StylePill(startButton, theme != null ? theme.menuGreen : null, 360f, null, title, 42f, Color.white, Pick(t => t.greenOutline, new Color32(25, 110, 30, 255)));
            if (startButton.transform.parent.TryGetComponent(out LayoutElement actions)) actions.minHeight = actions.preferredHeight = 96f;
            UISkin.Style(feedbackLabel, body, 22f, secondary, TextAlignmentOptions.Center);

            StylePicker(rounded, title, body, ink, secondary, header, headerDeep);
        }

        /// <summary>The character picker uses the same title card; selection outlines are left untouched.</summary>
        private void StylePicker(Sprite rounded, TMP_FontAsset title, TMP_FontAsset body, Color ink, Color secondary, Color header, Color headerDeep)
        {
            RectTransform picker = Find("CharacterPicker");
            if (picker == null) return;
            if (picker.TryGetComponent(out Image dim)) dim.color = Pick(t => t.pauseDim, new Color32(16, 43, 73, 150));
            var card = (RectTransform)picker.Find("Panel");
            if (card == null) return;
            var size = new Vector2(1080f, 770f);
            const float band = 100f;
            UISkin.HeaderCard(card, rounded, size, band, Pick(t => t.skyFrame, new Color32(36, 99, 196, 255)), Pick(t => t.skyBody, new Color32(251, 249, 244, 255)));
            float bandCenter = UISkin.HeaderCenter(size, band);
            TMP_Text pickerTitle = FindText("PickerTitle");
            if (pickerTitle != null)
            {
                UISkin.Place(pickerTitle.rectTransform, card, new Vector2(-60f, bandCenter + 2f), new Vector2(760f, 66f));
                UISkin.Style(pickerTitle, title, 40f, Color.white, TextAlignmentOptions.Center);
                UISkin.SetOutline(pickerTitle, headerDeep, .2f);
            }
            RectTransform close = Find("ClosePickerButton");
            if (close != null && close.TryGetComponent(out Button closeButton))
                UISkin.PillButton(closeButton, theme != null ? theme.menuSilver : null, card, new Vector2(420f, bandCenter), 190f, null, title, 24f, ink, null);
            TMP_Text pickerHint = FindText("PickerHint");
            if (pickerHint != null)
            {
                pickerHint.rectTransform.anchoredPosition = new Vector2(0f, 256f);
                UISkin.Style(pickerHint, body, 23f, secondary, TextAlignmentOptions.Center);
            }
            foreach (Button choice in card.GetComponentsInChildren<Button>(true))
            {
                if (!choice.name.StartsWith("CharacterChoice_")) continue;
                if (choice.TryGetComponent(out Image image))
                {
                    image.sprite = rounded; image.type = Image.Type.Sliced; image.color = Color.white;
                    // A soft drop shadow; the existing Outline stays reserved for the selected piece.
                    UISkin.AddShadow(image, new Vector2(0f, -6f), .18f);
                }
                if (choice.GetComponent<MenuButtonFeedback>() == null) choice.gameObject.AddComponent<MenuButtonFeedback>();
                Transform colorName = choice.transform.Find("ColorName");
                if (colorName != null && colorName.TryGetComponent(out TMP_Text nameLabel)) UISkin.Style(nameLabel, title, 26f, ink, TextAlignmentOptions.Center);
                Transform availability = choice.transform.Find("Availability");
                if (availability != null && availability.TryGetComponent(out TMP_Text status)) UISkin.Style(status, body, 19f, secondary, TextAlignmentOptions.Center);
            }
        }

        private void Section(string name, Sprite rounded, Color fill, Color border)
        {
            RectTransform section = Find(name);
            if (section == null || !section.TryGetComponent(out Image image)) return;
            image.sprite = rounded; image.type = Image.Type.Sliced; image.color = fill;
            AddOutline(image, border);
        }

        /// <summary>Two-pixel border drawn by the existing (or a new) UI Outline effect.</summary>
        private static void AddOutline(Graphic graphic, Color color)
        {
            Outline outline = null;
            foreach (Outline candidate in graphic.GetComponents<Outline>()) outline = candidate;
            if (outline == null) outline = graphic.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.effectColor = color;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        private Color Pick(System.Func<GameplayTheme, Color> pick, Color fallback) => theme != null ? pick(theme) : fallback;

        private RectTransform Find(string name)
        {
            foreach (RectTransform rect in GetComponentsInChildren<RectTransform>(true))
                if (rect.name == name) return rect;
            return null;
        }

        private TMP_Text FindText(string name)
        {
            RectTransform rect = Find(name);
            return rect != null ? rect.GetComponent<TMP_Text>() : null;
        }
    }
}
