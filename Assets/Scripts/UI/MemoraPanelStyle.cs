using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memora.UI
{
    /// <summary>
    /// The approved "Vamos jogar?" look as reusable pieces, so the main menu, the "Começar de novo?" confirmation and
    /// "Preparar partida" share one component set: the blue-header / cream frame with its 3D edge, the header title
    /// with sparkles, the green (primary) and blue (secondary) capsule buttons, round buttons and the bold outlined
    /// lettering. Artwork comes from <see cref="MenuPanelArt"/>; sizes are in canvas units of the reference
    /// (1 source pixel = 1 unit at scale 1), so <c>scale</c> shrinks the whole frame proportionally.
    /// </summary>
    public static class MemoraPanelStyle
    {
        // ---- Palette of the approved panel. ----
        public static readonly Color Navy = new Color32(16, 45, 120, 255);
        public static readonly Color SoftInk = new Color32(62, 82, 122, 255);
        public static readonly Color TitleOutline = new Color32(12, 45, 130, 255);
        public static readonly Color TitleShadow = new Color32(8, 30, 95, 200);
        public static readonly Color DepthBlue = new Color32(6, 132, 234, 255);
        public static readonly Color GreenOutline = new Color32(22, 95, 18, 255);
        public static readonly Color BlueOutline = new Color32(10, 60, 150, 255);
        /// <summary>Cool light border of inner cards and fields (the tone of the "Sair" capsule's rim).</summary>
        public static readonly Color SoftBorder = new Color32(190, 206, 232, 255);
        public static readonly Color FieldFocus = new Color32(234, 244, 255, 255);

        // ---- Measurements of the frame artwork (source pixels). ----
        /// <summary>Title centre below the frame's top edge (middle of the blue header).</summary>
        public const float TitleDepth = 76f;
        /// <summary>Distance from the title's edge to the centre of each sparkle.</summary>
        public const float SparkleGap = 37f;
        /// <summary>The blue 3D edge sits 8 units right and 25 units below the frame.</summary>
        public static readonly Vector2 DepthOffset = new Vector2(8f, -25f);

        /// <summary>Height of the blue header (wavy edge included) at the given scale.</summary>
        public static float HeaderHeight(MenuPanelArt art, float scale) => art.frame.border.w * scale;

        /// <summary>
        /// Dresses a panel (fixed or layout-driven) with the frame: its own Image is hidden and two stretched
        /// decorations are inserted behind every child, ignored by layout groups: the tinted 3D edge and the frame.
        /// </summary>
        public static void Frame(RectTransform panel, MenuPanelArt art, float scale)
        {
            if (panel.TryGetComponent(out Image own)) own.enabled = false;
            foreach (Shadow effect in panel.GetComponents<Shadow>()) effect.enabled = false;
            Image depth = Decoration("FrameDepth", panel, art.frameDepth, scale, 0);
            depth.color = DepthBlue;
            Vector2 offset = DepthOffset * scale;
            depth.rectTransform.offsetMin = offset; depth.rectTransform.offsetMax = offset;
            Shadow shadow = depth.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.06f, .17f, .29f, .28f);
            shadow.effectDistance = new Vector2(0f, -8f * scale);
            Decoration("Frame", panel, art.frame, scale, 1);
        }

        /// <summary>
        /// Puts a title in the frame's blue header (centred, white, navy outline, soft 3D drop) with a sparkle on each
        /// side, like "Vamos jogar?". Works inside layout groups (the title ignores the layout).
        /// </summary>
        public static void HeaderTitle(TMP_Text title, RectTransform panel, MenuPanelArt art, float scale, TMP_FontAsset font, float fontSize, float maxWidth)
        {
            var rect = title.rectTransform;
            rect.SetParent(panel, false);
            Ignore(title.gameObject);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0f, -TitleDepth * scale);
            rect.sizeDelta = new Vector2(maxWidth, 96f * scale);
            rect.localScale = Vector3.one;
            ArtLabel(title, font, fontSize, fontSize - 12f, Color.white, TitleOutline, .3f);
            Underlay(title, TitleShadow);
            if (art.headerSparkle == null) return;
            Vector2 size = art.headerSparkle.rect.size * scale;
            for (int side = -1; side <= 1; side += 2)
            {
                Image sparkle = UISkin.Picture(side < 0 ? "SparkleLeft" : "SparkleRight", panel, art.headerSparkle, Vector2.zero, size);
                Ignore(sparkle.gameObject);
                var sparkleRect = sparkle.rectTransform;
                sparkleRect.anchorMin = sparkleRect.anchorMax = new Vector2(.5f, 1f);
                // The artwork is the left sparkle; the right one is its mirror.
                sparkleRect.localScale = new Vector3(side < 0 ? 1f : -1f, 1f, 1f);
            }
            PlaceSparkles(title);
        }

        /// <summary>Minimum free space between the lettering (outline included) and the inner edge of a sparkle.</summary>
        public const float SparkleClearance = 14f;

        /// <summary>
        /// Keeps the header sparkles hugging the title, never on its letters; call again whenever the title text
        /// changes, ideally once the title is active (a closed modal cannot measure its text reliably).
        /// </summary>
        public static void PlaceSparkles(TMP_Text title)
        {
            Transform panel = title.transform.parent;
            if (panel == null) return;
            var left = panel.Find("SparkleLeft") as RectTransform;
            var right = panel.Find("SparkleRight") as RectTransform;
            if (left == null || right == null) return;
            Image image = left.GetComponent<Image>();
            float scale = image != null && image.sprite != null ? left.sizeDelta.x / image.sprite.rect.width : 1f;
            float half = TitleHalfWidth(title);
            // The approved gap, but never less than the sparkle's own half width plus a clear margin.
            float x = half + Mathf.Max(SparkleGap * scale, left.sizeDelta.x * .5f + SparkleClearance * scale);
            float y = -(TitleDepth + 5f) * scale;
            left.anchoredPosition = new Vector2(-x, y);
            right.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>
        /// Half of the width the title really draws: measured on its generated mesh when active (auto-size applied),
        /// plus its outline; an inactive title falls back to its preferred width, and to the full label width when
        /// even that is unavailable, so the sparkles move out rather than onto the text.
        /// </summary>
        private static float TitleHalfWidth(TMP_Text title)
        {
            float limit = title.rectTransform.sizeDelta.x;
            float width = 0f;
            if (title.isActiveAndEnabled && !string.IsNullOrEmpty(title.text))
            {
                title.ForceMeshUpdate();
                width = title.textBounds.size.x;
            }
            if (!(width > 1f) || float.IsInfinity(width)) width = title.GetPreferredValues(title.text).x;
            if (!(width > 1f) || float.IsInfinity(width) || float.IsNaN(width)) width = limit;
            // The thick outline (and its soft underlay) reaches a little beyond the glyphs.
            float outline = title.outlineWidth * title.fontSize * .25f;
            return Mathf.Min(width + 2f * outline, limit) * .5f;
        }

        /// <summary>
        /// A scene button as one of the approved capsules (green = primary, blue = secondary), at any size: the
        /// capsule is 9-sliced so its rounded ends keep their shape. Optional icon on the left, TMP label, the menu's
        /// small hover/press feedback and a grey disabled state. OnClick and navigation are untouched.
        /// </summary>
        public static void CapsuleButton(Button button, Sprite capsule, Sprite icon, Vector2 size, TMP_FontAsset font, float fontSize, Color text, Color outline)
        {
            var rect = (RectTransform)button.transform;
            if (button.TryGetComponent(out LayoutElement element))
            {
                element.minWidth = element.preferredWidth = size.x;
                element.minHeight = element.preferredHeight = size.y;
                element.flexibleWidth = element.flexibleHeight = 0f;
            }
            else rect.sizeDelta = size;
            // Corners scale with the height: the source capsule's height maps to the requested height.
            float multiplier = capsule.rect.height / size.y;
            Image image = button.GetComponent<Image>();
            image.sprite = capsule; image.type = Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = multiplier;
            image.color = Color.white; image.raycastTarget = true;
            Interaction(button, image);

            float left = -size.x * .5f + 20f;
            if (icon != null)
            {
                Vector2 iconSize = icon.rect.size / multiplier;
                Image iconImage = UISkin.Picture("Icon", rect, icon, new Vector2(left + iconSize.x * .5f, 1f), iconSize);
                iconImage.transform.SetAsFirstSibling();
                left += iconSize.x + 6f;
            }
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            float right = size.x * .5f - (icon != null ? 24f : 20f);
            if (icon == null) left = -right;
            UISkin.Place(label.rectTransform, rect, new Vector2((left + right) * .5f, 3f), new Vector2(right - left, size.y * .7f));
            ArtLabel(label, font, fontSize, fontSize - 10f, text, outline, outline.a > 0f ? .26f : 0f);
            if (outline.a > 0f) Underlay(label, Color.Lerp(outline, Color.black, .25f));
            foreach (Shadow legacy in label.GetComponents<Shadow>()) legacy.enabled = false;
            label.transform.SetAsLastSibling();
        }

        /// <summary>Round button or badge cut from a capsule (exact semicircle ends meet in a circle).</summary>
        public static void Round(Image image, Sprite capsule, float diameter)
        {
            image.sprite = capsule; image.type = Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = capsule.border.x * 2f / diameter;
            image.color = Color.white;
        }

        /// <summary>Hover/press feedback of the menu (small scale) and a light press tint; disabled turns grey.</summary>
        public static void Interaction(Selectable selectable, Graphic target)
        {
            selectable.targetGraphic = target;
            selectable.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = selectable.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.88f, .91f, .95f);
            colors.disabledColor = new Color(.78f, .8f, .85f, 1f);
            colors.colorMultiplier = 1f; colors.fadeDuration = .08f;
            selectable.colors = colors;
            // Replace plain drop shadows only: Outline derives from Shadow and may be a deliberate border.
            foreach (Shadow effect in selectable.GetComponents<Shadow>()) if (effect.GetType() == typeof(Shadow)) effect.enabled = false;
            Shadow shadow = selectable.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.25f, .2f, .12f, .18f);
            shadow.effectDistance = new Vector2(0f, -5f);
            if (selectable.GetComponent<MenuButtonFeedback>() == null && selectable is Button) selectable.gameObject.AddComponent<MenuButtonFeedback>();
        }

        /// <summary>Inner card on the cream body: white, rounded, soft cool border and a light shadow.</summary>
        public static void InnerCard(Image image, Sprite rounded)
        {
            image.sprite = rounded; image.type = Image.Type.Sliced; image.color = Color.white;
            image.pixelsPerUnitMultiplier = 1f;
            Border(image, SoftBorder, 2f);
            Shadow shadow = null;
            foreach (Shadow effect in image.GetComponents<Shadow>()) if (effect.GetType() == typeof(Shadow)) shadow = effect;
            if (shadow == null) shadow = image.gameObject.AddComponent<Shadow>();
            shadow.enabled = true;
            shadow.effectColor = new Color(.25f, .2f, .12f, .12f);
            shadow.effectDistance = new Vector2(0f, -4f);
        }

        /// <summary>Thin border drawn by a UI Outline (reuses an existing one).</summary>
        public static void Border(Graphic graphic, Color color, float width)
        {
            Outline outline = null;
            foreach (Outline candidate in graphic.GetComponents<Outline>()) outline = candidate;
            if (outline == null) outline = graphic.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
        }

        /// <summary>Rounded bold lettering with a thick outline, like the approved title and button labels.</summary>
        public static void ArtLabel(TMP_Text label, TMP_FontAsset font, float size, float minSize, Color color, Color outline, float outlineWidth)
        {
            UISkin.Style(label, font, size, color, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.fontSizeMin = minSize;
            label.characterSpacing = -1f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UISkin.SetOutline(label, outline, outlineWidth);
        }

        /// <summary>Soft, slightly lower dark copy under outlined lettering (the reference's 3D look).</summary>
        public static void Underlay(TMP_Text label, Color color)
        {
            Material material = label.fontMaterial;
            if (!material.HasProperty(ShaderUtilities.ID_UnderlayColor)) return;
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            material.SetColor(ShaderUtilities.ID_UnderlayColor, color);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.55f);
            material.SetFloat(ShaderUtilities.ID_UnderlayDilate, .35f);
            material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .15f);
            label.UpdateMeshPadding();
        }

        /// <summary>Excludes an element from its parent's layout group (decorations, header titles).</summary>
        public static void Ignore(GameObject target)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null) element = target.AddComponent<LayoutElement>();
            element.ignoreLayout = true;
        }

        private static Image Decoration(string name, RectTransform parent, Sprite sprite, float scale, int order)
        {
            Image image = UISkin.Picture(name, parent, sprite, Vector2.zero, Vector2.zero);
            image.type = Image.Type.Sliced; image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = 1f / scale;
            Ignore(image.gameObject);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.transform.SetSiblingIndex(order);
            return image;
        }
    }
}
