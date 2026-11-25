using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Memora.Multiplayer;
using Memora.UI;
using Memora.Views;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TextCore.LowLevel;

namespace Memora.Editor
{
    /// <summary>Edits only GameSetup presentation, keeping the existing controls and screen references.</summary>
    public static class GameSetupLayoutEditor
    {
        private const string ScenePath = "Assets/Scenes/GameSetup.unity";
        private const string BackgroundPath = "Assets/Art/UI/MenuPrincipal/06_fundo/paisagem_gamesetup.png";
        private const string FontPath = "Assets/UI/Fonts/GameSetup/Memora Rounded SemiBold SDF.asset";
        private const string PanelFill = "D9ECFA";
        private const string QuantityFill = "B9E0F5";
        private const string MembersFill = "EAF5FF";
        private const string NumberFill = "A9E4F5";
        private const string PrimaryInk = "24466C";
        // Slightly darker than the palette reference to keep small text readable on blue.
        private const string SecondaryInk = "4D6C87";
        private const string QuantityHintInk = "42637E";
        private const string DisabledCounterFill = "96C3DE";

        [MenuItem("Memora/Melhorar layout de Preparar partida")]
        public static void ApplyOnly() => ApplyScene(Configure);

        [MenuItem("Memora/Aplicar paleta azul em Preparar partida")]
        public static void ApplyPaletteOnly() => ApplyScene(ConfigurePalette, false);

        [MenuItem("Memora/Aplicar fundo de amanhecer em Preparar partida")]
        public static void ApplyAppearanceOnly()
        {
            AssetDatabase.ImportAsset(BackgroundPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(BackgroundPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            ApplyScene(ConfigureAppearance);
        }

        private static void ApplyScene(Action<GameObject> configure, bool rebuild = true)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Aguarde o Editor sair do Play Mode e terminar a importação.");
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (!openedHere && scene.isDirty) throw new InvalidOperationException("Salve suas alterações em GameSetup antes de aplicar o layout.");
            string backup = "TestResults/VisualTheme/GameSetup-Before-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".unity";
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            File.Copy(ScenePath, backup);
            try
            {
                if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                GameObject root = scene.GetRootGameObjects().Single(item => item.GetComponent<GameSetupView>() != null);
                configure(root);
                if (rebuild) Rebuild(root);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Não foi possível salvar GameSetup.");
                File.WriteAllText("Library/GameSetupLayout.status", "SUCCESS " + backup);
                Debug.Log("MEMORA: apresentação atualizada exclusivamente na cena GameSetup.");
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        public static void Configure(GameObject root)
        {
            if (root.scene.name != "GameSetup") throw new InvalidOperationException("Este ajuste é exclusivo de GameSetup.");
            ConfigureAppearance(root);
            PrepareFont();
            RectTransform canvas = Find(root.transform, "Canvas");
            RectTransform content = Find(canvas, "Content");
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;
            content.sizeDelta = new Vector2(1760f, 960f);
            var fitter = new SerializedObject(canvas.GetComponent<MenuLayoutFitter>());
            fitter.FindProperty("designSize").vector2Value = new Vector2(1760f, 960f);
            fitter.FindProperty("margin").floatValue = 32f;
            fitter.ApplyModifiedPropertiesWithoutUndo();

            RectTransform panel = Find(content, "SetupPanel");
            Place(panel, 0f, 0f, 1520f, 0f);
            VerticalLayoutGroup panelLayout = Vertical(panel, 18f);
            panelLayout.padding = new RectOffset(36, 36, 28, 28);
            Surface(panel, panel.GetComponent<Image>().sprite, PanelFill, "A5C9E4");
            Shadow panelShadow = panel.GetComponents<Shadow>().FirstOrDefault(effect => effect.GetType() == typeof(Shadow))
                ?? panel.gameObject.AddComponent<Shadow>();
            panelShadow.effectColor = new Color32(9, 43, 84, 65);
            panelShadow.effectDistance = new Vector2(0f, -8f);
            RectTransform oldShadow = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(item => item.name == "SetupPanelShadow");
            if (oldShadow != null) oldShadow.gameObject.SetActive(false);
            ContentSizeFitter panelSize = panel.GetComponent<ContentSizeFitter>() ?? panel.gameObject.AddComponent<ContentSizeFitter>();
            panelSize.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            panelSize.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform header = Container(panel, "SetupHeader");
            Vertical(header, 8f).childAlignment = TextAnchor.MiddleLeft;
            RectTransform heading = Move(content, "Heading", header);
            Text(heading, "Preparar partida", 52f, PrimaryInk).alignment = TextAlignmentOptions.MidlineLeft;
            Size(heading, 62f);
            RectTransform description = Move(content, "Description", header);
            Text(description, "Escolham os participantes e preparem a equipe para a aventura.", 26f, SecondaryInk).alignment = TextAlignmentOptions.MidlineLeft;
            Size(description, 32f);

            RectTransform columns = Container(panel, "SetupContentRow");
            HorizontalLayoutGroup columnsLayout = Horizontal(columns, 24f);
            columnsLayout.childAlignment = TextAnchor.UpperLeft;
            columnsLayout.childForceExpandWidth = false;
            RectTransform quantity = Container(columns, "QuantityColumn");
            VerticalLayoutGroup quantityLayout = Vertical(quantity, 16f);
            quantityLayout.padding = new RectOffset(24, 24, 24, 24);
            Surface(quantity, panel.GetComponent<Image>().sprite, QuantityFill, "C3DFEF");
            Size(quantity, -1f, 536f).flexibleWidth = 0f;
            RectTransform members = Container(columns, "MembersColumn");
            VerticalLayoutGroup membersLayout = Vertical(members, 16f);
            membersLayout.padding = new RectOffset(24, 24, 24, 24);
            Surface(members, panel.GetComponent<Image>().sprite, MembersFill, "D3E5F1");
            Size(members, -1f, 840f).flexibleWidth = 1f;

            RectTransform teamHeading = Move(content, "TeamHeading", quantity);
            Text(teamHeading, "1. Quantos vão jogar?", 32f, PrimaryInk).alignment = TextAlignmentOptions.MidlineLeft;
            Size(teamHeading, 44f);
            RectTransform teamHint = Move(content, "TeamHint", quantity);
            Text(teamHint, "De 1 a 6 participantes,\nno mesmo dispositivo.", 25f, QuantityHintInk, true).alignment = TextAlignmentOptions.MidlineLeft;
            Size(teamHint, 54f);
            RectTransform counter = Container(quantity, "PlayerCountControls");
            Horizontal(counter, 12f).childForceExpandWidth = false;
            Size(counter, 88f);
            RectTransform fewer = Move(content, "FewerPlayersButton", counter);
            RectTransform count = Move(content, "PlayerCount", counter);
            RectTransform more = Move(content, "MorePlayersButton", counter);
            Counter(fewer, "-");
            Counter(more, "+");
            Text(count, null, 42f, PrimaryInk);
            Size(count, 88f, 280f).flexibleWidth = 1f;
            fewer.SetSiblingIndex(0);
            count.SetSiblingIndex(1);
            more.SetSiblingIndex(2);
            GameSetupView view = root.GetComponent<GameSetupView>();
            fewer.GetComponent<Button>().interactable = view.PlayerCount > PlayerManager.MinimumPlayers;
            more.GetComponent<Button>().interactable = view.PlayerCount < PlayerManager.MaximumPlayers;

            RectTransform namesHeading = Move(content, "NamesHeading", members);
            Text(namesHeading, "2. Quem faz parte da equipe?", 32f, PrimaryInk).alignment = TextAlignmentOptions.MidlineLeft;
            Size(namesHeading, 44f);
            RectTransform names = Move(content, "PlayerNames", members);
            Vertical(names, 8f);
            for (int i = 1; i <= PlayerManager.MaximumPlayers; i++)
            {
                RectTransform row = Find(names, "PlayerRow" + i);
                row.SetSiblingIndex(i - 1);
                Horizontal(row, 16f).childForceExpandWidth = false;
                Size(row, 56f);
                RectTransform number = Find(row, "Number");
                Size(number, 42f, 42f);
                number.GetComponent<Image>().color = Hex(NumberFill);
                TMP_Text numberLabel = number.GetComponentInChildren<TMP_Text>(true);
                Stretch(numberLabel.rectTransform);
                Text(numberLabel.rectTransform, null, 26f, PrimaryInk);
                TMP_InputField input = row.GetComponentInChildren<TMP_InputField>(true);
                Size(input.GetComponent<RectTransform>(), 56f).flexibleWidth = 1f;
                Image fieldImage = input.GetComponent<Image>();
                fieldImage.color = Color.white;
                input.transition = Selectable.Transition.ColorTint;
                ColorBlock fieldColors = input.colors;
                fieldColors.normalColor = Color.white;
                fieldColors.highlightedColor = Hex("F5FCFF");
                fieldColors.selectedColor = Hex("C6EFFF");
                fieldColors.pressedColor = Hex("B9E2F8");
                fieldColors.disabledColor = Hex("9BAABE");
                fieldColors.fadeDuration = .12f;
                input.colors = fieldColors;
                input.customCaretColor = true;
                input.caretColor = Hex(PrimaryInk);
                input.caretWidth = 2;
                input.selectionColor = new Color32(42, 153, 220, 90);
                Text(input.textComponent.rectTransform, null, 28f, PrimaryInk);
                input.textComponent.enableAutoSizing = false;
                input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
                if (input.placeholder is TMP_Text placeholder)
                {
                    Text(placeholder.rectTransform, null, 26f, SecondaryInk);
                    placeholder.alignment = TextAlignmentOptions.MidlineLeft;
                }
            }

            RectTransform actions = Find(panel, "SetupActions");
            HorizontalLayoutGroup actionLayout = Horizontal(actions, 24f);
            actionLayout.childForceExpandWidth = false;
            Size(actions, 88f);
            RectTransform back = Find(actions, "BackButton");
            RectTransform start = Find(actions, "StartButton");
            Size(back, 88f, 260f).flexibleWidth = 0f;
            Size(start, 88f, 320f).flexibleWidth = 0f;
            RectTransform spacer = Container(actions, "SetupActionSpacer");
            Size(spacer, 0f, 0f).flexibleWidth = 1f;
            back.SetSiblingIndex(0);
            spacer.SetSiblingIndex(1);
            start.SetSiblingIndex(2);
            foreach (RectTransform button in new[] { back, start })
            {
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                label.fontSize = label.fontSizeMax = 40f;
                label.fontSizeMin = 32f;
                label.enableAutoSizing = true;
                Stretch(label.rectTransform, 28f, 8f);
            }

            RectTransform feedback = Move(content, "FeedbackPanel", panel);
            Size(feedback, 36f);
            Text(feedback, "Todos prontos? Confiram os nomes e cliquem em Iniciar.", 23f, SecondaryInk, true);
            header.SetSiblingIndex(0);
            columns.SetSiblingIndex(1);
            actions.SetSiblingIndex(2);
            feedback.SetSiblingIndex(3);
        }

        private static void ConfigurePalette(GameObject root)
        {
            if (root.scene.name != "GameSetup") throw new InvalidOperationException("Esta paleta é exclusiva de GameSetup.");
            Find(root.transform, "SetupPanel").GetComponent<Image>().color = Hex(PanelFill);
            Find(root.transform, "QuantityColumn").GetComponent<Image>().color = Hex(QuantityFill);
            Find(root.transform, "MembersColumn").GetComponent<Image>().color = Hex(MembersFill);
            foreach (string name in new[] { "Heading", "TeamHeading", "NamesHeading", "PlayerCount" })
                Find(root.transform, name).GetComponent<TMP_Text>().color = Hex(PrimaryInk);
            foreach (string name in new[] { "Description", "FeedbackPanel" })
                Find(root.transform, name).GetComponent<TMP_Text>().color = Hex(SecondaryInk);
            Find(root.transform, "TeamHint").GetComponent<TMP_Text>().color = Hex(QuantityHintInk);
            foreach (TMP_InputField input in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                input.GetComponent<Image>().color = Color.white;
                input.textComponent.color = Hex(PrimaryInk);
                input.caretColor = Hex(PrimaryInk);
                if (input.placeholder is TMP_Text placeholder) placeholder.color = Hex(SecondaryInk);
                RectTransform number = Find(input.transform.parent, "Number");
                number.GetComponent<Image>().color = Hex(NumberFill);
                number.GetComponentInChildren<TMP_Text>(true).color = Hex(PrimaryInk);
            }
            foreach (string name in new[] { "FewerPlayersButton", "MorePlayersButton" })
            {
                Button button = Find(root.transform, name).GetComponent<Button>();
                ColorBlock colors = button.colors;
                colors.disabledColor = Hex(DisabledCounterFill);
                button.colors = colors;
                button.GetComponentInChildren<TMP_Text>(true).color = Hex(PrimaryInk);
            }
        }

        private static void ConfigureAppearance(GameObject root)
        {
            if (root.scene.name != "GameSetup") throw new InvalidOperationException("Este ajuste é exclusivo de GameSetup.");
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
            if (sprite == null) throw new InvalidOperationException("Importe a paisagem de GameSetup como Sprite antes de aplicar.");
            Find(root.transform, "LocalPlayers").gameObject.SetActive(false);
            RectTransform background = Find(Find(root.transform, "Canvas"), "Background");
            Image image = background.GetComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;
            AspectRatioFitter fit = background.GetComponent<AspectRatioFitter>()
                ?? background.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            background.SetAsFirstSibling();
        }

        private static void Counter(RectTransform rect, string symbol)
        {
            Size(rect, 80f, 80f).flexibleWidth = 0f;
            Image image = rect.GetComponent<Image>();
            image.color = Hex("FFFFFF");
            Button button = rect.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Hex("C9E9FD");
            colors.selectedColor = Hex("BDE4FC");
            colors.pressedColor = Hex("A6D6F3");
            colors.disabledColor = Hex(DisabledCounterFill);
            colors.fadeDuration = .12f;
            button.colors = colors;
            TMP_Text label = rect.GetComponentInChildren<TMP_Text>(true);
            Stretch(label.rectTransform);
            Text(label.rectTransform, symbol, 42f, PrimaryInk);
        }

        private static void Surface(RectTransform rect, Sprite sprite, string fill, string border)
        {
            Image image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = Hex(fill);
            image.raycastTarget = false;
            Outline outline = rect.GetComponent<Outline>() ?? rect.gameObject.AddComponent<Outline>();
            outline.effectColor = Hex(border);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void PrepareFont()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath) != null) return;
            const string source = "Assets/UI/Fonts/GameSetup/MemoraRounded-SemiBold.ttf";
            AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(source);
            if (font == null) throw new InvalidOperationException("Fonte SemiBold de GameSetup ausente.");
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 16, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
            if (asset == null) throw new InvalidOperationException("Não foi possível criar a fonte SemiBold de GameSetup.");
            asset.name = "Memora Rounded SemiBold SDF";
            var characters = new StringBuilder();
            for (int i = 32; i <= 126; i++) characters.Append((char)i);
            characters.Append("ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖØÙÚÛÜÝßàáâãäåæçèéêëìíîïðñòóôõöøùúûüýÿ•–—…");
            if (!asset.TryAddCharacters(characters.ToString(), out string missing))
                throw new InvalidOperationException("Caracteres ausentes na fonte de GameSetup: " + missing);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            asset.material.name = asset.name + " Material";
            AssetDatabase.CreateAsset(asset, FontPath);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            foreach (Texture2D atlas in asset.atlasTextures)
            {
                atlas.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(atlas, asset);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
        }

        private static TMP_Text Text(RectTransform rect, string value, float size, string color, bool wrap = false)
        {
            TMP_Text label = rect.GetComponent<TMP_Text>();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            label.font = font;
            label.fontSharedMaterial = font.material;
            if (value != null) label.text = value;
            label.fontStyle = FontStyles.Normal;
            label.fontWeight = FontWeight.Regular; // The source already has a real 600 weight; no synthetic dilation.
            label.characterSpacing = 0f;
            label.extraPadding = true;
            label.color = Hex(color);
            label.enableVertexGradient = false;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size - 4f;
            label.enableAutoSizing = true;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private static VerticalLayoutGroup Vertical(RectTransform rect, float spacing)
        {
            var layout = rect.GetComponent<VerticalLayoutGroup>() ?? rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        private static HorizontalLayoutGroup Horizontal(RectTransform rect, float spacing)
        {
            var layout = rect.GetComponent<HorizontalLayoutGroup>() ?? rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        private static LayoutElement Size(RectTransform rect, float height, float width = -1f)
        {
            var element = rect.GetComponent<LayoutElement>() ?? rect.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = false;
            element.minHeight = element.preferredHeight = height;
            element.flexibleHeight = 0f;
            element.minWidth = width < 0 ? 0f : width;
            element.preferredWidth = width;
            element.flexibleWidth = 0f;
            return element;
        }

        private static RectTransform Container(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return (RectTransform)existing;
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Move(Transform scope, string name, Transform parent)
        {
            RectTransform rect = Find(scope, name);
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Find(Transform parent, string name) => parent.GetComponentsInChildren<RectTransform>(true)
            .First(item => item.name == name);

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect, float horizontal = 0f, float vertical = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }

        internal static void Rebuild(GameObject root)
        {
            for (int i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(Find(root.transform, "SetupPanel"));
            }
        }

        internal static void PreparePreview(GameObject root, int count)
        {
            var view = root.GetComponent<GameSetupView>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            MethodInfo more = typeof(GameSetupView).GetMethod("More", flags);
            MethodInfo fewer = typeof(GameSetupView).GetMethod("Fewer", flags);
            while (view.PlayerCount > PlayerManager.MinimumPlayers) fewer.Invoke(view, null);
            while (view.PlayerCount < count) more.Invoke(view, null);
            typeof(GameSetupView).GetMethod("Refresh", flags).Invoke(view, null);
            if (count == PlayerManager.MinimumPlayers) fewer.Invoke(view, null);
            if (count == PlayerManager.MaximumPlayers) more.Invoke(view, null);
            if (view.PlayerCount != count) throw new InvalidOperationException("Limite de jogadores incorreto na prévia.");
            foreach (Button button in new[] { Find(root.transform, "FewerPlayersButton").GetComponent<Button>(), Find(root.transform, "MorePlayersButton").GetComponent<Button>() })
            {
                button.enabled = false;
                button.enabled = true;
            }
        }

        internal static string ValidatePreview(GameObject root, int count, int width, int height)
        {
            RectTransform canvas = Find(root.transform, "Canvas");
            RectTransform panel = Find(root.transform, "SetupPanel");
            RectTransform back = Find(root.transform, "BackButton");
            RectTransform start = Find(root.transform, "StartButton");
            TMP_InputField[] inputs = root.GetComponentsInChildren<TMP_InputField>(true).OrderBy(item => item.name).ToArray();
            if (inputs.Count(item => item.transform.parent.gameObject.activeSelf) != count)
                throw new InvalidOperationException("Quantidade incorreta de campos ativos.");
            if (!root.GetComponent<GameSetupView>().ReadNames().SequenceEqual(inputs.Take(count).Select(item => item.text)))
                throw new InvalidOperationException("As referências dos nomes foram alteradas.");
            if (Find(root.transform, "FewerPlayersButton").GetComponent<Button>().interactable != (count > PlayerManager.MinimumPlayers)
                || Find(root.transform, "MorePlayersButton").GetComponent<Button>().interactable != (count < PlayerManager.MaximumPlayers))
                throw new InvalidOperationException("Estado desabilitado do contador incorreto.");
            Rect[] rows = inputs.Take(count).Select(item => RelativeRect(panel, (RectTransform)item.transform.parent)).ToArray();
            for (int i = 1; i < rows.Length; i++)
                if (rows[i].yMax > rows[i - 1].yMin + .5f) throw new InvalidOperationException("Campos de nomes sobrepostos.");
            Rect backBounds = RelativeRect(panel, back);
            Rect startBounds = RelativeRect(panel, start);
            if (backBounds.center.x >= 0f || startBounds.center.x <= 0f || Mathf.Abs(backBounds.center.y - startBounds.center.y) > .5f)
                throw new InvalidOperationException("Os botões inferiores não estão alinhados nos extremos.");
            foreach (RectTransform rect in new[] { panel, back, start, Find(root.transform, "FeedbackPanel") }
                .Concat(inputs.Take(count).Select(input => (RectTransform)input.transform)))
            {
                Rect bounds = RelativeRect(canvas, rect);
                if (bounds.xMin < canvas.rect.xMin - 1f || bounds.xMax > canvas.rect.xMax + 1f
                    || bounds.yMin < canvas.rect.yMin - 1f || bounds.yMax > canvas.rect.yMax + 1f)
                    throw new InvalidOperationException(rect.name + " ultrapassou a tela em " + width + "x" + height);
            }
            return width + "x" + height + "," + count + "," + panel.rect.height.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + ",OK,OK,OK,OK";
        }

        private static Rect RelativeRect(RectTransform parent, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 min = parent.InverseTransformPoint(corners[0]);
            Vector3 max = parent.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color color);
            return color;
        }
    }
}
