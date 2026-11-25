using System;
using System.IO;
using System.Linq;
using Memora.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Memora.Editor
{
    /// <summary>Imports and applies the supplied MEMORA art without rebuilding scene logic.</summary>
    [InitializeOnLoad]
    public static class MenuAssetPackageApplier
    {
        private const string Art = "Assets/Art/UI/MenuPrincipal/";
        private const string RequestPath = "Library/MemoraArchiveAssets.request";
        private static readonly string[] SceneNames = { "MainMenu", "GameSetup", "GameplayPrototype" };
        private static bool running;
        private static bool requestPending;

        static MenuAssetPackageApplier() => EditorApplication.update += WatchRequest;

        [MenuItem("Memora/Aplicar pacote visual MEMORA")]
        public static void ApplyAll()
        {
            if (running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("O Unity precisa estar fora do Play Mode e terminar a importação antes de aplicar os assets.");

            foreach (string sceneName in SceneNames)
            {
                string path = "Assets/Scenes/" + sceneName + ".unity";
                if (!File.Exists(path)) throw new FileNotFoundException("Cena do menu ausente", path);
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.isDirty)
                    throw new InvalidOperationException("A cena aberta " + loaded.name + " tem alterações não salvas. Salve-a e aplique o pacote novamente.");
            }

            running = true;
            var previous = EditorSceneManager.GetSceneManagerSetup();
            string backup = Path.Combine("TestResults", "VisualTheme", "Package-Before-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                ImportPackageSprites();
                Directory.CreateDirectory(backup);
                foreach (string sceneName in SceneNames)
                    File.Copy("Assets/Scenes/" + sceneName + ".unity", Path.Combine(backup, sceneName + ".unity"));

                foreach (string sceneName in SceneNames)
                {
                    string path = "Assets/Scenes/" + sceneName + ".unity";
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool openedHere = !scene.IsValid() || !scene.isLoaded;
                    if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        GameObject root = scene.GetRootGameObjects().First(item => item.GetComponent<MenuSceneEntry>() != null);
                        ApplyShared(root);
                        if (sceneName == "MainMenu")
                        {
                            ApplyMain(root);
                            ApplyConfirmation(root);
                        }
                        else if (sceneName == "GameSetup") ApplySetup(root);
                        else if (sceneName == "GameplayPrototype") ApplyPrototype(root);
                        MenuTypographyStyle.ApplyTo(root);
                        AddStyledButtonOutlines(root);
                        Canvas.ForceUpdateCanvases();
                        foreach (LayoutGroup layout in root.GetComponentsInChildren<LayoutGroup>(true))
                            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)layout.transform);
                        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Falha ao salvar " + path);
                    }
                    finally
                    {
                        if (openedHere && scene.IsValid() && scene.isLoaded)
                            EditorSceneManager.CloseScene(scene, true);
                    }
                }
                AssetDatabase.SaveAssets();
                Debug.Log("MEMORA: pacote visual aplicado às três cenas. Cópia de segurança: " + backup);
                WriteStatus("SUCCESS " + backup);
            }
            catch (Exception exception)
            {
                WriteStatus("ERROR " + exception);
                Debug.LogException(exception);
                throw;
            }
            finally
            {
                if (previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
                running = false;
            }
        }

        [MenuItem("Memora/Substituir faixa de jogadores do menu por texto")]
        public static void ApplyMainPlayerInfoOnly()
        {
            if (running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Aguarde o Editor sair do Play Mode e concluir a importação.");

            const string path = "Assets/Scenes/MainMenu.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (!openedHere && scene.isDirty)
                throw new InvalidOperationException("Salve suas alterações em MainMenu antes de substituir a faixa.");
            string backup = "TestResults/VisualTheme/MainMenu-PlayerInfo-Before-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".unity";
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            File.Copy(path, backup);
            running = true;
            try
            {
                if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                GameObject root = scene.GetRootGameObjects().Single(item => item.GetComponent<MenuSceneEntry>() != null);
                ConfigureMainPlayerInfo(Find(root.transform, "LocalPlayers"));
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Falha ao salvar MainMenu.");
                WriteStatus("SUCCESS MainMenuPlayerInfo " + backup);
                Debug.Log("MEMORA: somente a faixa de jogadores de MainMenu foi substituída por texto.");
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                running = false;
            }
        }

        private static void ApplyMainSubtitleOnly()
        {
            const string path = "Assets/Scenes/MainMenu.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (!openedHere && scene.isDirty)
                throw new InvalidOperationException("Salve suas alterações em MainMenu antes de ocultar o letreiro.");
            string backup = "TestResults/VisualTheme/MainMenu-Subtitle-Before-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".unity";
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            File.Copy(path, backup);
            try
            {
                if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                GameObject root = scene.GetRootGameObjects().Single(item => item.GetComponent<MenuSceneEntry>() != null);
                Find(root.transform, "PackageSubtitleArtwork").gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Falha ao salvar MainMenu.");
                WriteStatus("SUCCESS MainMenuSubtitleHidden " + backup);
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void ConfigureMainPlayerInfo(RectTransform players)
        {
            Image image = players.GetComponent<Image>();
            TMP_Text label = players.GetComponentsInChildren<TMP_Text>(true).Single();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Quicksand SDF.asset");
            if (image == null || font == null) throw new InvalidOperationException("Faixa ou fonte Quicksand ausente no menu.");
            // Reuse the existing child and its RectTransform; retain the original sprite reference.
            Undo.RecordObjects(new UnityEngine.Object[] { image, label }, "Texto de jogadores no menu");
            image.enabled = false;
            label.enabled = true;
            label.text = "1 a 6 jogadores • Mesmo dispositivo";
            label.font = font;
            label.fontSharedMaterial = font.material;
            label.color = new Color32(240, 246, 255, 255);
            label.fontStyle = FontStyles.Bold;
            label.enableVertexGradient = false;
            label.enableAutoSizing = true;
            label.fontSize = label.fontSizeMax = 32f;
            label.fontSizeMin = 26f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.characterSpacing = 0f;
            label.raycastTarget = false;
            foreach (Shadow effect in label.GetComponents<Shadow>()) UnityEngine.Object.DestroyImmediate(effect);
            label.UpdateMeshPadding();
            label.SetAllDirty();
        }

        private static void WatchRequest()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || running)
                return;

            if (File.Exists(RequestPath)) requestPending = true;
            if (!requestPending) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            requestPending = false;
            string request = File.ReadAllText(RequestPath).Trim();
            bool capturePreview = request == "apply-preview";
            File.Delete(RequestPath);
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (request == "setup-palette-preview")
                    {
                        GameSetupLayoutEditor.ApplyPaletteOnly();
                        MenuScenePreview.CaptureSetupLayouts();
                        File.WriteAllText("Library/MemoraMenuPreview.status", "SUCCESS TestResults/Menu");
                        return;
                    }
                    if (request == "main-hide-subtitle-preview")
                    {
                        ApplyMainSubtitleOnly();
                        MenuScenePreview.CaptureMainMenu();
                        File.WriteAllText("Library/MemoraMenuPreview.status", "SUCCESS TestResults/Menu");
                        return;
                    }
                    if (request == "setup-appearance-preview")
                    {
                        GameSetupLayoutEditor.ApplyAppearanceOnly();
                        MenuScenePreview.CaptureSetupLayouts();
                        File.WriteAllText("Library/MemoraMenuPreview.status", "SUCCESS TestResults/Menu");
                        return;
                    }
                    if (request == "setup-layout-preview")
                    {
                        GameSetupLayoutEditor.ApplyOnly();
                        MenuScenePreview.CaptureSetupLayouts();
                        File.WriteAllText("Library/MemoraMenuPreview.status", "SUCCESS TestResults/Menu");
                        return;
                    }
                    if (request == "players-text-preview")
                    {
                        ApplyMainPlayerInfoOnly();
                        MenuScenePreview.CaptureMainMenu();
                        File.WriteAllText("Library/MemoraMenuPreview.status", "SUCCESS TestResults/Menu");
                        return;
                    }
                    ApplyAll();
                    if (capturePreview)
                    {
                        MenuScenePreview.CaptureAll();
                        File.WriteAllText("Library/MemoraMenuPreview.status", "SUCCESS TestResults/Menu");
                    }
                }
                catch (Exception exception) { WriteStatus("ERROR " + exception); }
            };
        }

        private static void ImportPackageSprites()
        {
            string[] paths = Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories);
            foreach (string absolutePath in paths)
            {
                string path = absolutePath.Replace('\\', '/');
                if (path.Contains("/sem_texto/")) continue; // These sprites have a cropped import rect.
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = path.Contains("/01_logo/") || path.EndsWith("/08_paineis/faixa_jogadores.png", StringComparison.Ordinal)
                    ? 4096 : 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        private static void ApplyShared(GameObject root)
        {
            RectTransform canvas = Find(root.transform, "Canvas");
            RectTransform content = Find(root.transform, "Content");
            foreach (string name in new[] { "BrandTag", "BrandBlueTile", "BrandGreenTile" })
            {
                RectTransform decoration = Maybe(content, name);
                if (decoration != null) UnityEngine.Object.DestroyImmediate(decoration.gameObject);
            }
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1672f, 941f);
            scaler.matchWidthOrHeight = .5f;

            RectTransform backgroundRect = Find(canvas, "Background");
            Image background = backgroundRect.GetComponent<Image>();
            background.sprite = null;
            background.color = Hex("1A2436");
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.raycastTarget = false;
            Stretch(backgroundRect);
            Camera camera = root.GetComponentInChildren<Camera>(true);
            if (camera != null) camera.backgroundColor = Hex("1A2436");

            RectTransform gradient = Maybe(canvas, "IllustratedBackdrop");
            if (gradient != null) gradient.gameObject.SetActive(false);
            RectTransform oldStars = Maybe(content, "Constellation");
            if (oldStars != null) oldStars.gameObject.SetActive(false);

            var fitter = canvas.GetComponent<MenuLayoutFitter>();
            if (fitter != null)
            {
                var serialized = new SerializedObject(fitter);
                serialized.FindProperty("designSize").vector2Value = new Vector2(1672f, 941f);
                serialized.FindProperty("margin").floatValue = 24f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            content.sizeDelta = new Vector2(1672f, 941f);
            RemoveEnvironment(content);

            RectTransform localPlayers = Maybe(content, "LocalPlayers");
            if (localPlayers != null)
            {
                SetImage(localPlayers, SpriteAt("08_paineis/faixa_jogadores.png"));
                PlaceReference(localPlayers, 957f, 75f, 568f, 190f);
                DisableText(localPlayers);
            }
        }

        private static void ApplyMain(GameObject root)
        {
            RectTransform canvas = Find(root.transform, "Canvas");
            RectTransform background = Find(canvas, "Background");
            Image landscape = SetImage(background, SpriteAt("06_fundo/paisagem_menu.png"));
            landscape.preserveAspect = false; // The RectTransform keeps the source aspect while covering the viewport.
            AspectRatioFitter backgroundFit = background.GetComponent<AspectRatioFitter>()
                ?? background.gameObject.AddComponent<AspectRatioFitter>();
            backgroundFit.aspectRatio = landscape.sprite.rect.width / landscape.sprite.rect.height;
            backgroundFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            background.SetAsFirstSibling();

            RectTransform content = Find(root.transform, "Content");
            RectTransform title = Find(content, "TitlePanel");
            title.gameObject.SetActive(false);

            SetArt(content, "PackageMemoraLogo", "01_logo/logo_memoria.png", 78, 90, 798, 301);
            SetExistingTextAsArt(content, "Subtitle", "01_logo/placa_memoria_em_equipe.png", 274, 355, 400, 134);

            RectTransform left = EnsureContainer(content, "LeftContent");
            ConfigureAnchoredContainer(left, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(52f, 0f), new Vector2(820f, 900f));
            PlaceInLeft(left, "PackageMemoraLogo", 410f, 70f, 760f, 286f);
            PlaceInLeft(left, "PackageSubtitleArtwork", 410f, -140f, 400f, 134f);
            Find(left, "PackageSubtitleArtwork").gameObject.SetActive(false);
            foreach (string name in new[] { "Description", "PackageDescriptionArtwork", "Footer", "PackageFooterArtwork", "MemoryTag", "LogicTag", "TogetherTag", "MemoryCardsArt" })
            {
                RectTransform decoration = Maybe(content, name);
                if (decoration != null) UnityEngine.Object.DestroyImmediate(decoration.gameObject);
            }

            RectTransform panel = Find(content, "MenuPanel");
            ConfigureAnchoredContainer(panel, new Vector2(1f, .5f), new Vector2(1f, .5f), new Vector2(-52f, 0f), new Vector2(720f, 744f));
            Image panelImage = SetImage(panel, SpriteAtRoundedPanel());
            panelImage.type = Image.Type.Sliced;
            panelImage.preserveAspect = false;
            panelImage.color = Hex("26334A");
            panelImage.raycastTarget = false;
            Outline panelOutline = panel.GetComponent<Outline>() ?? panel.gameObject.AddComponent<Outline>();
            panelOutline.effectColor = Hex("52637C");
            panelOutline.effectDistance = new Vector2(3f, -3f);
            Shadow panelShadowEffect = panel.GetComponents<Shadow>().FirstOrDefault(effect => effect.GetType() == typeof(Shadow))
                ?? panel.gameObject.AddComponent<Shadow>();
            panelShadowEffect.effectColor = new Color(0f, 0f, 0f, .44f);
            panelShadowEffect.effectDistance = new Vector2(0f, -12f);
            RectTransform panelShadow = Maybe(content, "MenuPanelShadow");
            if (panelShadow != null) panelShadow.gameObject.SetActive(false);
            foreach (string name in new[] { "MenuHeading", "MenuHint" })
            {
                RectTransform heading = Maybe(panel, name);
                if (heading != null) heading.gameObject.SetActive(false);
            }

            RectTransform players = Maybe(content, "LocalPlayers");
            if (players != null)
            {
                players.SetParent(panel, false);
                Place(players, 0f, 286f, 568f, 190f);
                ConfigureMainPlayerInfo(players);
            }

            RectTransform buttons = EnsureContainer(panel, "MenuButtons");
            buttons.anchorMin = new Vector2(.075f, .13f);
            buttons.anchorMax = new Vector2(.925f, .79f);
            buttons.offsetMin = buttons.offsetMax = Vector2.zero;
            buttons.pivot = new Vector2(.5f, .5f);
            buttons.anchoredPosition = Vector2.zero;
            VerticalLayoutGroup layout = buttons.GetComponent<VerticalLayoutGroup>() ?? buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 4, 12, 12);
            layout.spacing = 22f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            SetupMenuButton(buttons, panel, "NewGameButton", "Novo Jogo", Art + "02_botoes/sem_texto/novo_jogo.png", 128f);
            SetupMenuButton(buttons, panel, "ContinueButton", "Continuar", Art + "02_botoes/sem_texto/continuar.png", 128f);
            SetupMenuButton(buttons, panel, "ExitButton", "Sair", Art + "02_botoes/sem_texto/sair.png", 128f);

            TMP_Text feedback = Maybe(panel, "FeedbackPanel")?.GetComponent<TMP_Text>();
            if (feedback != null)
            {
                feedback.text = "Comece uma nova aventura em equipe!";
                feedback.color = Hex("D1E4F1");
                Place(feedback.rectTransform, 0f, -314f, 600f, 58f);
            }
        }

        private static void ApplyConfirmation(GameObject root)
        {
            RectTransform overlay = Find(root.transform, "ConfirmationPanel");
            Stretch(overlay);
            overlay.SetAsLastSibling();
            Image dimmer = overlay.GetComponent<Image>();
            dimmer.sprite = null;
            dimmer.type = Image.Type.Simple;
            dimmer.color = new Color(.04f, .065f, .11f, .8f);
            dimmer.raycastTarget = true;

            RectTransform card = Find(overlay, "ConfirmationCard");
            Place(card, 0f, 0f, 860f, 510f);
            StylePanel(card);
            RectTransform oldShadow = Maybe(overlay, "ConfirmationCardShadow");
            if (oldShadow != null) oldShadow.gameObject.SetActive(false);
            var fitter = overlay.GetComponent<MenuLayoutFitter>() ?? overlay.gameObject.AddComponent<MenuLayoutFitter>();
            var settings = new SerializedObject(fitter);
            settings.FindProperty("content").objectReferenceValue = card;
            settings.FindProperty("designSize").vector2Value = new Vector2(860f, 510f);
            settings.FindProperty("margin").floatValue = 32f;
            settings.ApplyModifiedPropertiesWithoutUndo();

            RectTransform title = Find(card, "Title");
            Place(title, 0f, 160f, 748f, 74f);
            StyleText(title.GetComponent<TMP_Text>(), "Começar de novo?", 44f, "FFF7E5", true);
            RectTransform message = Find(card, "Message");
            Place(message, 0f, 28f, 720f, 132f);
            StyleText(message.GetComponent<TMP_Text>(), null, 28f, "D1E4F1", false, true);

            RectTransform actions = EnsureContainer(card, "ConfirmationActions");
            Place(actions, 0f, -153f, 720f, 112f);
            ConfigureActions(actions, 24f);
            SetupMenuButton(actions, card, "CancelButton", "Cancelar", Art + "02_botoes/sem_texto/sair.png", 96f);
            SetupMenuButton(actions, card, "ConfirmButton", "Novo jogo", Art + "02_botoes/sem_texto/novo_jogo.png", 96f);
        }

        private static void ApplySetup(GameObject root)
        {
            GameSetupLayoutEditor.Configure(root);
        }

        private static void ApplySecondaryHeader(RectTransform content)
        {
            Place(Find(content, "LocalPlayers"), 520f, 415f, 520f, 174f);
            RectTransform footer = Maybe(content, "Footer");
            if (footer != null) footer.gameObject.SetActive(false);

        }

        private static void ConfigureActions(RectTransform container, float spacing)
        {
            HorizontalLayoutGroup layout = container.GetComponent<HorizontalLayoutGroup>() ?? container.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 4, 4);
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private static void ConfigureCounter(Transform panel, string name, float x, string symbol)
        {
            RectTransform rect = Find(panel, name);
            Place(rect, x, 5f, 76f, 76f);
            Image image = SetImage(rect, SpriteAtRoundedPanel());
            image.type = Image.Type.Sliced;
            image.color = Hex("BEE8FA");
            image.raycastTarget = true;
            Button button = rect.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.disabledColor = new Color(.64f, .72f, .82f, .65f);
            button.colors = colors;
            TMP_Text label = rect.GetComponentInChildren<TMP_Text>(true);
            Stretch(label.rectTransform);
            StyleText(label, symbol, 40f, "203650", true);
        }

        private static void StylePanel(RectTransform rect)
        {
            Image image = SetImage(rect, SpriteAtRoundedPanel());
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.color = Hex("26334A");
            Outline outline = rect.GetComponent<Outline>() ?? rect.gameObject.AddComponent<Outline>();
            outline.effectColor = Hex("52637C");
            outline.effectDistance = new Vector2(2f, -2f);
            Shadow shadow = rect.GetComponents<Shadow>().FirstOrDefault(effect => effect.GetType() == typeof(Shadow))
                ?? rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .35f);
            shadow.effectDistance = new Vector2(0f, -10f);
        }

        private static void StyleText(TMP_Text label, string text, float size, string color, bool bold = false, bool wrap = false)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Quicksand SDF.asset");
            label.font = font;
            label.fontSharedMaterial = font.material;
            if (text != null) label.text = text;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = Hex(color);
            label.enableVertexGradient = false;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size - 4f;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.extraPadding = true;
        }

        private static void ApplyPrototype(GameObject root)
        {
            RectTransform content = Find(root.transform, "Content");
            ApplySecondaryHeader(content);
            RectTransform panel = EnsureContainer(content, "PrototypeSummaryPanel");
            Place(panel, 0f, -5f, 1460f, 670f);
            StylePanel(panel);

            RectTransform badge = Ensure(panel, "PrototypeStatus");
            Place(badge, -385f, 264f, 480f, 48f);
            Image badgeImage = SetImage(badge, SpriteAtRoundedPanel());
            badgeImage.type = Image.Type.Sliced;
            badgeImage.preserveAspect = false;
            badgeImage.color = Hex("FFE49A");
            TMP_Text badgeText = EnsureText(badge, "StatusLabel", "FASE EM DESENVOLVIMENTO", 22f, "5A3A16", true);
            Stretch(badgeText.rectTransform);
            badgeText.margin = new Vector4(16f, 3f, 16f, 3f);

            RectTransform cards = Find(content, "MemoryCardsArt");
            cards.SetParent(panel, false);
            SetImage(cards, SpriteAt("04_cartas/cartas_trio_original.png"));
            Place(cards, -385f, 102f, 530f, 236f);
            RectTransform title = Find(content, "PrototypeTitle");
            title.SetParent(panel, false);
            Place(title, -385f, -92f, 600f, 128f);
            StyleText(title.GetComponent<TMP_Text>(), "Sua equipe\nestá pronta!", 54f, "FFF7E5", true, true);
            RectTransform description = Find(content, "Description");
            description.SetParent(panel, false);
            Place(description, -385f, -237f, 600f, 100f);
            StyleText(description.GetComponent<TMP_Text>(), "A fase ainda está em desenvolvimento.\nSeu progresso já está salvo.", 25f, "D1E4F1", false, true);

            RectTransform divider = Ensure(panel, "PrototypeDivider");
            Place(divider, -20f, 0f, 2f, 550f);
            Image dividerImage = SetImage(divider, null);
            dividerImage.color = new Color(.32f, .39f, .49f, .45f);
            TMP_Text rosterHeading = EnsureText(panel, "PrototypeRosterHeading", "SUA EQUIPE", 28f, "BEE8FA", true);
            Place(rosterHeading.rectTransform, 350f, 270f, 600f, 48f);
            RectTransform roster = EnsureContainer(panel, "PrototypeRosterPanel");
            Place(roster, 350f, 100f, 600f, 250f);
            StylePanel(roster);
            roster.GetComponent<Image>().color = Hex("1C293F");
            roster.GetComponent<Outline>().effectColor = Hex("34435B");
            RectTransform players = Find(content, "Players");
            players.SetParent(roster, false);
            Place(players, 0f, 0f, 520f, 210f);
            TMP_Text playersText = players.GetComponent<TMP_Text>();
            StyleText(playersText, "1. Jogador 1\n2. Jogador 2", 26f, "F3F7FF", true, true);
            playersText.alignment = TextAlignmentOptions.TopLeft;
            playersText.lineSpacing = 3f;

            RectTransform level = Find(content, "CurrentLevel");
            level.SetParent(panel, false);
            Place(level, 350f, -88f, 600f, 54f);
            StyleText(level.GetComponent<TMP_Text>(), "Nível 1: Memória e associação", 24f, "FFF7E5", true, true);
            RectTransform score = Find(content, "TeamScore");
            score.SetParent(panel, false);
            Place(score, 350f, -142f, 600f, 36f);
            StyleText(score.GetComponent<TMP_Text>(), null, 23f, "BEE8FA");
            RectTransform actions = EnsureContainer(panel, "PrototypeActions");
            Place(actions, 350f, -245f, 520f, 106f);
            ConfigureActions(actions, 0f);
            SetupMenuButton(actions, content, "ReturnToMenuButton", "Voltar ao menu", Art + "02_botoes/sem_texto/novo_jogo.png", 100f);
            RectTransform feedback = Find(content, "FeedbackPanel");
            Place(feedback, 0f, -405f, 1350f, 64f);
            StyleText(feedback.GetComponent<TMP_Text>(), "Sua equipe foi salva. Use Continuar no menu para retomá-la depois.", 22f, "D1E4F1");
        }

        private static TMP_Text EnsureText(Transform parent, string name, string text, float size, string color, bool bold = false)
        {
            RectTransform rect = EnsureContainer(parent, name);
            TMP_Text label = rect.GetComponent<TMP_Text>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
            StyleText(label, text, size, color, bold);
            return label;
        }

        private static void RemoveEnvironment(RectTransform content)
        {
            string[] names = { "PackageCloud", "PackageWhiteStar", "PackageCloudSmall", "PackageStarGold", "PackageStarSmall", "PackageHill", "PackageBushLeft", "PackageBushRight" };
            foreach (Transform child in content.Cast<Transform>().Where(item => names.Contains(item.name)).ToArray())
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        private static void SetupMenuButton(Transform container, Transform panel, string name, string labelText, string spritePath, float height)
        {
            RectTransform rect = Find(panel, name);
            rect.gameObject.SetActive(true);
            rect.SetParent(container, false);
            rect.anchorMin = new Vector2(.5f, .5f);
            rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            Image image = rect.GetComponent<Image>();
            if (image == null) image = rect.gameObject.AddComponent<Image>();
            image.enabled = true;
            image.sprite = SpriteAtProjectPath(spritePath);
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = true;
            Button button = rect.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Hex("E9F4FF");
            colors.selectedColor = Hex("E9F4FF");
            colors.pressedColor = Hex("C9D9EB");
            colors.disabledColor = new Color(.55f, .62f, .72f, .8f);
            button.colors = colors;

            LayoutElement sizing = rect.GetComponent<LayoutElement>() ?? rect.gameObject.AddComponent<LayoutElement>();
            sizing.minHeight = sizing.preferredHeight = height;
            sizing.flexibleHeight = 0f;
            sizing.minWidth = 0f;
            sizing.flexibleWidth = 1f;
            sizing.ignoreLayout = false;
            TMP_Text label = rect.GetComponentInChildren<TMP_Text>(true);
            if (label == null) throw new InvalidOperationException("RÃ³tulo do botÃ£o ausente: " + name);
            label.gameObject.SetActive(true);
            label.enabled = true;
            label.text = labelText;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(28f, 8f);
            labelRect.offsetMax = new Vector2(-28f, -8f);
            label.raycastTarget = false;
        }

        private static void AddStyledButtonOutlines(GameObject root)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "MorePlayersButton" || button.name == "FewerPlayersButton") continue;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                label.rectTransform.anchoredPosition = Vector2.zero;
                Outline outline = label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
                outline.effectColor = Hex("102033");
                outline.effectDistance = new Vector2(.75f, -.75f);
                outline.useGraphicAlpha = true;
            }
        }

        private static void SetExistingTextAsArt(Transform content, string name, string spritePath, float x, float y, float w, float h)
        {
            RectTransform rect = Maybe(content, name);
            if (rect == null) rect = Ensure(content, name);
            TMP_Text text = rect.GetComponent<TMP_Text>();
            if (text != null) text.enabled = false;
            RectTransform artwork = Ensure(content, "Package" + name + "Artwork");
            SetImage(artwork, SpriteAt(spritePath));
            PlaceReference(artwork, x, y, w, h);
        }

        private static void SetExistingTag(Transform content, string name, string spritePath, float x, float y, float w, float h)
        {
            RectTransform rect = Maybe(content, name);
            if (rect == null) rect = Ensure(content, name);
            rect.SetParent(content, false);
            SetImage(rect, SpriteAt(spritePath));
            PlaceReference(rect, x, y, w, h);
            DisableText(rect);
        }

        private static void SetArt(Transform parent, string name, string path, float x, float y, float w, float h)
        {
            RectTransform rect = Ensure(parent, name);
            SetImage(rect, SpriteAt(path));
            PlaceReference(rect, x, y, w, h);
        }

        private static void DisableText(Transform parent)
        {
            foreach (TMP_Text text in parent.GetComponentsInChildren<TMP_Text>(true)) text.enabled = false;
        }

        private static Image SetImage(RectTransform rect, Sprite sprite)
        {
            Image image = rect.GetComponent<Image>();
            if (image == null) image = rect.gameObject.AddComponent<Image>();
            image.enabled = true;
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static Sprite SpriteAt(string relativePath)
        {
            string path = Art + relativePath;
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("Sprite ausente: " + path);
        }

        private static Sprite SpriteAtRoundedPanel() => SpriteAtProjectPath("Assets/UI/Menu/RoundedPanel.png");

        private static Sprite SpriteAtProjectPath(string path)
        {
            if (path.Contains("/sem_texto/")) return ButtonBaseSprite(path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Importador de textura ausente: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("Sprite ausente: " + path);
        }

        private static Sprite ButtonBaseSprite(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            string name = Path.GetFileNameWithoutExtension(path);
            SpriteRect sprite = provider.GetSpriteRects().FirstOrDefault() ?? new SpriteRect { spriteID = GUID.Generate() };
            sprite.name = name;
            sprite.pivot = new Vector2(.5f, .5f);
            sprite.alignment = SpriteAlignment.Center;
            // Crop only transparent canvas margins in the importer; keep the supplied PNGs intact.
            sprite.rect = name == "novo_jogo" ? new Rect(23, 89, 2119, 543)
                : name == "continuar" ? new Rect(20, 96, 2130, 533) : new Rect(8, 121, 2153, 486);
            provider.SetSpriteRects(new[] { sprite });
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                .SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(name, sprite.spriteID) });
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
        }

        private static RectTransform Ensure(Transform parent, string name)
        {
            Transform existing = parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(item => item.name == name);
            if (existing != null) return (RectTransform)existing;
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            return (RectTransform)gameObject.transform;
        }

        private static RectTransform EnsureContainer(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return (RectTransform)existing;
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return (RectTransform)gameObject.transform;
        }

        private static void ConfigureAnchoredContainer(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void PlaceInLeft(Transform left, string childName, float x, float y, float w, float h)
        {
            RectTransform rect = Maybe(left.parent, childName);
            if (rect == null) throw new InvalidOperationException("Arte ausente no bloco esquerdo: " + childName);
            rect.SetParent(left, false);
            Place(rect, x - ((RectTransform)left).rect.width * .5f, y, w, h);
        }

        private static RectTransform Maybe(Transform parent, string name) => parent.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(item => item.name == name);
        private static RectTransform Find(Transform parent, string name) => Maybe(parent, name) ?? throw new InvalidOperationException("Objeto ausente: " + name);

        private static void PlaceReference(RectTransform rect, float x, float y, float w, float h)
        {
            Place(rect, x + w * .5f - 836f, 470.5f - (y + h * .5f), w, h);
        }

        private static void PlaceWithinPanelReference(RectTransform rect, float x, float y, float w, float h, float panelX, float panelY, float panelW, float panelH)
        {
            Place(rect, x + w * .5f - (panelX + panelW * .5f), (panelY + panelH * .5f) - (y + h * .5f), w, h);
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color color);
            return color;
        }

        private static void WriteStatus(string value) => File.WriteAllText("Library/MemoraArchiveAssets.status", value);
    }
}

