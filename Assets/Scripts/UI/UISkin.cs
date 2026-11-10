using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>
    /// Shared presentation helpers so the main menu, its confirmation and the gameplay modals are built with the
    /// same card language: white "sticker" rim, coloured title band, light body sheet, soft shadow and pill buttons.
    /// </summary>
    public static class UISkin
    {
        /// <summary>
        /// Turns an existing panel into a title card. The panel image becomes the white rim; a coloured frame and a
        /// light body are inserted behind every existing child. Returns the body image.
        /// </summary>
        public static Image HeaderCard(RectTransform card, Sprite rounded, Vector2 size, float headerHeight, Color header, Color body, Color? rimColor = null)
        {
            const float rim = 7f, inset = 10f;
            card.sizeDelta = size + Vector2.one * rim * 2f;
            if (card.TryGetComponent(out Image rimImage))
            {
                rimImage.sprite = rounded; rimImage.type = Image.Type.Sliced;
                rimImage.color = rimColor ?? new Color(1f, 1f, 1f, .94f);
            }
            if (card.TryGetComponent(out Outline outline)) outline.enabled = false;
            if (!card.TryGetComponent(out Shadow shadow)) shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.06f, .17f, .29f, .3f);
            shadow.effectDistance = new Vector2(0f, -12f);
            Image frame = Panel("Frame", card, rounded, Vector2.zero, size, header);
            float bodyHeight = size.y - headerHeight - inset;
            Image sheet = Panel("Body", card, rounded, new Vector2(0f, -(headerHeight - inset) * .5f), new Vector2(size.x - inset * 2f, bodyHeight), body);
            frame.transform.SetAsFirstSibling();
            sheet.transform.SetSiblingIndex(1);
            return sheet;
        }

        public const float SkyStroke = 4f, SkyRim = 10f, SkyFrameInset = SkyStroke + SkyRim, SkyBodyInset = SkyFrameInset + 12f;

        /// <summary>
        /// "Sky" outline used by the main menu and the setup panel: thin dark-blue outer stroke, thick light rim, blue
        /// frame with a soft top shine, little clouds peeking from behind the body at the bottom of the title band,
        /// and sparkles beside the title. Every layer stretches with the card (works with layout-driven heights).
        /// <paramref name="band"/> is the distance from the card's top edge to the body's top edge. Returns the body.
        /// </summary>
        public static Image SkyFrame(RectTransform card, Sprite rounded, float band, Color body, Color frame, Color stroke, float shine,
            Sprite star, Sprite smallStar, bool centeredTitle, float starOffset = 235f, Color? rim = null)
        {
            if (card.TryGetComponent(out Image outer)) { outer.sprite = rounded; outer.type = Image.Type.Sliced; outer.color = stroke; }
            if (card.TryGetComponent(out Outline outline)) outline.enabled = false;
            if (!card.TryGetComponent(out Shadow shadow)) shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.04f, .12f, .26f, .32f);
            shadow.effectDistance = new Vector2(0f, -12f);

            int order = 0;
            Stretched("Rim", card, rounded, rim ?? Color.white, Vector2.one * SkyStroke, -Vector2.one * SkyStroke, ref order);
            Stretched("Frame", card, rounded, frame, Vector2.one * SkyFrameInset, -Vector2.one * SkyFrameInset, ref order);
            // Shine: a top strip over the title band only.
            Image glow = Decoration("Shine", card, Memora.Gameplay.ProceduralSprites.RoundedShine, ref order);
            glow.type = Image.Type.Sliced; glow.preserveAspect = false; glow.color = new Color(1f, 1f, 1f, shine);
            RectTransform glowRect = glow.rectTransform;
            glowRect.anchorMin = new Vector2(0f, 1f); glowRect.anchorMax = Vector2.one; glowRect.pivot = new Vector2(.5f, 1f);
            glowRect.offsetMin = new Vector2(SkyFrameInset, -(band + 8f));
            glowRect.offsetMax = new Vector2(-SkyFrameInset, -SkyFrameInset);
            // Clouds peeking from behind the body's top edge (left and right, or right only beside a left title).
            Sprite cloud = Memora.Gameplay.ProceduralSprites.Cloud;
            if (centeredTitle) Peek(card, cloud, new Vector2(0f, 1f), new Vector2(SkyFrameInset + 92f, -band + 16f), 180f, false, ref order);
            Peek(card, cloud, Vector2.one, new Vector2(-(SkyFrameInset + 92f), -band + 16f), 180f, true, ref order);
            if (!centeredTitle) Peek(card, cloud, Vector2.one, new Vector2(-(SkyFrameInset + 250f), -band + 8f), 120f, false, ref order);
            Image sheet = Stretched("Body", card, rounded, body, Vector2.one * SkyBodyInset, new Vector2(-SkyBodyInset, -band), ref order);
            // Sparkles beside the title.
            float middle = -(SkyFrameInset + band) * .5f;
            Sprite small = smallStar != null ? smallStar : star;
            if (star != null)
            {
                if (centeredTitle)
                {
                    Sparkle(card, star, new Vector2(.5f, 1f), new Vector2(-starOffset, middle + 8f), 34f, ref order);
                    Sparkle(card, small, new Vector2(.5f, 1f), new Vector2(-starOffset + 26f, middle - 14f), 20f, ref order);
                    Sparkle(card, small, new Vector2(.5f, 1f), new Vector2(starOffset - 26f, middle + 12f), 20f, ref order);
                    Sparkle(card, star, new Vector2(.5f, 1f), new Vector2(starOffset, middle - 8f), 34f, ref order);
                }
                else
                {
                    Sparkle(card, star, Vector2.one, new Vector2(-300f, middle + 14f), 34f, ref order);
                    Sparkle(card, small, Vector2.one, new Vector2(-264f, middle - 10f), 20f, ref order);
                }
            }
            return sheet;
        }

        private static Image Stretched(string name, RectTransform parent, Sprite rounded, Color color, Vector2 offsetMin, Vector2 offsetMax, ref int order)
        {
            Image image = Decoration(name, parent, rounded, ref order);
            image.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = false;
            image.color = color;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
            return image;
        }

        private static void Peek(RectTransform parent, Sprite cloud, Vector2 anchor, Vector2 position, float width, bool mirrored, ref int order)
        {
            Image image = Decoration("Cloud", parent, cloud, ref order);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, width * .5f);
            if (mirrored) rect.localScale = new Vector3(-1f, 1f, 1f);
            // Slightly blue-tinted so the clouds blend with the deeper frame instead of glaring.
            image.color = new Color(.9f, .94f, 1f, .92f);
        }

        private static void Sparkle(RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 position, float size, ref int order)
        {
            Image image = Decoration("Sparkle", parent, sprite, ref order);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
        }

        /// <summary>Background decoration inserted behind existing children and ignored by layout groups.</summary>
        private static Image Decoration(string name, RectTransform parent, Sprite sprite, ref int order)
        {
            Image image = Picture(name, parent, sprite, Vector2.zero, Vector2.zero);
            image.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            image.transform.SetSiblingIndex(order++);
            return image;
        }

        /// <summary>Vertical centre of the title band of a <see cref="HeaderCard"/>.</summary>
        public static float HeaderCenter(Vector2 size, float headerHeight) => size.y * .5f - headerHeight * .5f;

        /// <summary>Restyles a button as one of the main menu pill sprites, kept at the sprite's own proportions.</summary>
        public static TMP_Text PillButton(Button button, Sprite sprite, Transform parent, Vector2 position, float width,
            string text, TMP_FontAsset font, float fontSize, Color textColor, Color? outline)
        {
            var rect = (RectTransform)button.transform;
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 4f;
            Place(rect, parent, position, new Vector2(width, width / aspect));
            return StylePill(button, sprite, width, text, font, fontSize, textColor, outline);
        }

        /// <summary>
        /// Pill look without moving the button: for buttons owned by a layout group, the size goes through their
        /// LayoutElement (kept at the sprite's proportions) instead of the RectTransform.
        /// </summary>
        public static TMP_Text StylePill(Button button, Sprite sprite, float width, string text, TMP_FontAsset font,
            float fontSize, Color textColor, Color? outline)
        {
            var rect = (RectTransform)button.transform;
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 4f;
            var size = new Vector2(width, width / aspect);
            if (button.TryGetComponent(out LayoutElement element))
            {
                element.minWidth = element.preferredWidth = size.x;
                element.minHeight = element.preferredHeight = size.y;
                element.flexibleWidth = element.flexibleHeight = 0f;
            }
            else rect.sizeDelta = size;
            Image image = button.GetComponent<Image>();
            if (sprite != null) { image.sprite = sprite; image.type = Image.Type.Simple; image.preserveAspect = false; }
            image.color = Color.white;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1f, 1f, 1f); colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.9f, .93f, .97f); colors.disabledColor = new Color(1f, 1f, 1f, .5f); colors.fadeDuration = .08f;
            button.colors = colors;
            if (!button.TryGetComponent(out Shadow shadow)) shadow = button.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.06f, .17f, .29f, .22f);
            shadow.effectDistance = new Vector2(0f, -5f);
            if (button.GetComponent<MenuButtonFeedback>() == null) button.gameObject.AddComponent<MenuButtonFeedback>();
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return null;
            if (text != null) label.text = text;
            // One line: the height only fits one line, so auto-size shrinks long labels instead of wrapping them.
            Place(label.rectTransform, rect, new Vector2(0f, 2f), new Vector2(width * .82f, size.y * .62f));
            Style(label, font, fontSize, textColor, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            if (label.TryGetComponent(out Outline legacy)) legacy.enabled = false;
            if (outline.HasValue) SetOutline(label, outline.Value, .22f);
            else SetOutline(label, Color.clear, 0f);
            return label;
        }

        public static Image Panel(string name, Transform parent, Sprite rounded, Vector2 position, Vector2 size, Color color)
        {
            Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = rounded; image.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color; image.raycastTarget = false;
            return image;
        }

        public static Image Picture(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image image = NewRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        public static TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, TMP_FontAsset font, Color color, TextAlignmentOptions alignment)
        {
            var label = NewRect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            Style(label, font, fontSize, color, alignment);
            label.raycastTarget = false;
            return label;
        }

        public static void Style(TMP_Text label, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment)
        {
            if (font != null && label.font != font) { label.font = font; label.fontSharedMaterial = font.material; }
            label.fontStyle = FontStyles.Normal;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = Mathf.Max(12f, size - 8f);
            label.enableAutoSizing = true;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        public static void SetOutline(TMP_Text label, Color color, float width)
        {
            label.outlineColor = color;
            label.outlineWidth = width;
        }

        public static Shadow AddShadow(Graphic graphic, Vector2 distance, float alpha)
        {
            Shadow shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.06f, .17f, .29f, alpha);
            shadow.effectDistance = distance;
            return shadow;
        }

        public static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            if (rect.parent != parent) rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        public static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            Place(rect, parent, position, size);
            return rect;
        }
    }
}
