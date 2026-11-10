using System;
using System.IO;
using System.Linq;
using System.Text;
using Memora.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Editor
{
    /// <summary>Real SDF fonts and shared materials; labels remain editable and localizable.</summary>
    public static class MenuTypographyStyle
    {
        private const string Folder = "Assets/UI/Fonts";
        private static TMP_FontAsset display, support;
        private static Material warm, cool, neutral, supportShadow;

        [MenuItem("Memora/Aplicar tipografia cartoon")]
        public static void ApplyAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previous = EditorSceneManager.GetSceneManagerSetup();
            string backup = "TestResults/Typography/Before-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            Directory.CreateDirectory(backup);
            string[] names = { "MainMenu", "GameSetup", "GameplayPrototype" };
            foreach (string name in names)
                File.Copy("Assets/Scenes/" + name + ".unity", backup + "/" + name + ".unity");
            try
            {
                foreach (string name in names)
                {
                    var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity");
                    GameObject root = scene.GetRootGameObjects().Single(item => item.GetComponent<MenuSceneEntry>() != null);
                    ApplyTo(root);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Falha ao salvar " + name);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("MEMORA: Titan One e Quicksand aplicadas; rótulos menores e materiais SDF com relevo.");
            }
            finally
            {
                if (previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }

        public static void ApplyTo(GameObject root)
        {
            Prepare();
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "MorePlayersButton" || button.name == "FewerPlayersButton") continue;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                bool primary = button.name == "NewGameButton" || button.name == "StartButton" || button.name == "ConfirmButton" || button.name == "ReturnToMenuButton";
                Material material = primary ? warm : button.name == "ContinueButton" ? cool : neutral;
                RemoveLegacyEffects(label);
                label.font = display;
                label.fontSharedMaterial = material;
                label.fontStyle = FontStyles.Normal; // Titan One already has the intended heavy weight.
                label.color = Color.white;
                label.enableVertexGradient = true;
                label.colorGradient = new VertexGradient(Hex("FFF2C6"), Hex("FFF2C6"), Color.white, Color.white);
                label.characterSpacing = 0;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                bool menuAction = button.name == "NewGameButton" || button.name == "ContinueButton" || button.name == "ExitButton";
                LayoutElement sizing = button.GetComponent<LayoutElement>();
                float height = sizing != null && sizing.preferredHeight > 0f ? sizing.preferredHeight
                    : ((RectTransform)button.transform).rect.height;
                float size = Mathf.Round(Mathf.Clamp(height * (menuAction ? .48f : .44f),
                    menuAction ? 56f : 34f, menuAction ? 64f : 46f));
                label.enableAutoSizing = true;
                label.fontSize = label.fontSizeMax = size;
                label.fontSizeMin = Mathf.Round(size * .78f);
                label.extraPadding = true;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(28f, 8f);
                label.rectTransform.offsetMax = new Vector2(-28f, -8f);
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.UpdateMeshPadding();
                label.SetAllDirty();
            }
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                bool capsule = label.transform.parent != null && label.transform.parent.name == "LocalPlayers";
                bool feedback = label.name == "FeedbackPanel" || label.name == "Footer";
                if (!capsule && !feedback) continue;
                if (capsule && root.name == "MainMenu" && label.transform.parent.TryGetComponent(out Image infoImage) && !infoImage.enabled)
                    continue; // The plain main-menu information has its own neutral text style.
                RemoveLegacyEffects(label);
                label.font = support;
                label.fontSharedMaterial = capsule ? support.material : supportShadow;
                label.fontStyle = FontStyles.Normal;
                label.enableVertexGradient = false;
                label.color = capsule ? Hex("21445F") : Hex("D1E4F1");
                label.characterSpacing = 0;
                label.alignment = TextAlignmentOptions.Center;
                label.enableAutoSizing = !capsule;
                label.fontSize = label.fontSizeMax = capsule ? 18f : 22f;
                label.fontSizeMin = 18f;
                label.extraPadding = true;
                label.UpdateMeshPadding();
                label.SetAllDirty();
            }
        }

        private static void Prepare()
        {
            if (display != null && support != null && warm != null) return;
            display = FontAsset("TitanOne/TitanOne-Regular.ttf", "TitanOne SDF");
            support = FontAsset("Quicksand/Quicksand.ttf", "Quicksand SDF");
            warm = MaterialAsset("Button Warm", display, Hex("48220F"), Hex("B7601D"), .14f, -.45f);
            cool = MaterialAsset("Button Blue", display, Hex("071B3D"), Hex("174C8E"), .14f, -.45f);
            neutral = MaterialAsset("Button Gray", display, Hex("202B38"), Hex("485561"), .14f, -.45f);
            supportShadow = MaterialAsset("Support Shadow", support, Color.clear, new Color(.025f, .065f, .12f, .8f), 0f, -.3f);
        }

        private static TMP_FontAsset FontAsset(string source, string name)
        {
            string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            Font font = AssetDatabase.LoadAssetAtPath<Font>(Folder + "/" + source);
            if (font == null) throw new InvalidOperationException("Fonte ausente: " + source);
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 20, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
            if (asset == null) throw new InvalidOperationException("Não foi possível criar SDF: " + source);
            asset.name = name;
            var glyphs = new StringBuilder();
            for (int i = 32; i <= 126; i++) glyphs.Append((char)i);
            glyphs.Append("ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖØÙÚÛÜÝßàáâãäåæçèéêëìíîïðñòóôõöøùúûüýÿ•–—…");
            if (!asset.TryAddCharacters(glyphs.ToString(), out string missing))
                throw new InvalidOperationException("Caracteres ausentes em " + source + ": " + missing);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            asset.material.name = name + " Material";
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            foreach (Texture2D texture in asset.atlasTextures)
            {
                texture.name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static Material MaterialAsset(string name, TMP_FontAsset font, Color outline, Color relief, float thickness, float offset)
        {
            string path = Folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_FaceColor", Color.white);
            material.SetColor("_OutlineColor", outline);
            material.SetFloat("_OutlineWidth", thickness);
            material.SetFloat("_OutlineSoftness", 0f);
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor("_UnderlayColor", relief);
            material.SetFloat("_UnderlayOffsetX", .08f);
            material.SetFloat("_UnderlayOffsetY", offset);
            material.SetFloat("_UnderlayDilate", thickness > 0 ? .12f : 0f);
            material.SetFloat("_UnderlaySoftness", thickness > 0 ? 0f : .12f);
            material.EnableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void RemoveLegacyEffects(TMP_Text label)
        {
            foreach (Shadow effect in label.GetComponents<Shadow>()) Object.DestroyImmediate(effect);
        }
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color color); return color; }
    }
}
