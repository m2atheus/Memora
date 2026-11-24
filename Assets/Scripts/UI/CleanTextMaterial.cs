using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Memora.UI
{
    /// <summary>
    /// Crisp SDF lettering for a single element, without touching the font's shared material: a copy of the font
    /// material with a chosen face dilate (0 by default; a small value gives a heavier weight without faux bold), an outline of the given width at softness 0 and, optionally, a small hard drop
    /// (underlay with dilate 0 and softness 0). No glow or bevel. Shader ratios are recomputed so nothing is clipped.
    /// Labels get it as their shared material at their own weight (no faux bold) and character spacing 0, so no
    /// per-label instance with old effects is created afterwards. Copies are cached per look.
    /// </summary>
    public static class CleanTextMaterial
    {
        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Get(TMP_FontAsset font, Color outline, float outlineWidth, Color drop, float dropOffset, float faceDilate = 0f)
        {
            string key = font.name + "#" + font.GetHashCode() + "|" + ColorUtility.ToHtmlStringRGBA(outline) + "|" + outlineWidth.ToString("0.###")
                + "|" + ColorUtility.ToHtmlStringRGBA(drop) + "|" + dropOffset.ToString("0.###") + "|" + faceDilate.ToString("0.###");
            if (cache.TryGetValue(key, out Material cached) && cached != null) return cached;
            var material = new Material(font.material) { name = font.name + " - Clean", hideFlags = HideFlags.DontSave };
            material.DisableKeyword(ShaderUtilities.Keyword_Glow);
            material.DisableKeyword(ShaderUtilities.Keyword_Bevel);
            material.DisableKeyword("UNDERLAY_INNER");
            material.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            material.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
            material.SetColor(ShaderUtilities.ID_OutlineColor, outline);
            bool hasDrop = drop.a > 0f && dropOffset != 0f && material.HasProperty(ShaderUtilities.ID_UnderlayColor);
            if (hasDrop)
            {
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetColor(ShaderUtilities.ID_UnderlayColor, drop);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -Mathf.Abs(dropOffset));
                material.SetFloat(ShaderUtilities.ID_UnderlayDilate, outlineWidth);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            }
            else material.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            ShaderUtilities.UpdateShaderRatios(material);
            cache[key] = material;
            return material;
        }

        /// <summary>Font, clean material, regular weight, spacing 0, size and face colour in one call.</summary>
        public static void Apply(TMP_Text label, TMP_FontAsset font, float size, Color face, Color outline, float outlineWidth, Color drop, float dropOffset, float faceDilate = 0f)
        {
            if (label == null || font == null) return;
            label.font = font;
            label.fontSharedMaterial = Get(font, outline, outlineWidth, drop, dropOffset, faceDilate);
            label.fontStyle = FontStyles.Normal;
            label.characterSpacing = 0f;
            label.enableAutoSizing = false;
            label.fontSize = label.fontSizeMax = size;
            label.color = face;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.UpdateMeshPadding();
        }
    }
}
