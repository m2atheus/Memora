using System;
using System.Collections.Generic;
using System.IO;
using Memora.Controllers;
using Memora.Core;
using Memora.Levels;
using Memora.Models;
using Memora.UI;
using Memora.Views;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Editor
{
    /// <summary>Builds actual Unity assets with Editor APIs. Never hand-writes scene YAML.</summary>
    public static class MenuSceneBuilder
    {
        private const string MainPath = "Assets/Scenes/MainMenu.unity";
        private const string SetupPath = "Assets/Scenes/GameSetup.unity";
        private const string GameplayPath = "Assets/Scenes/GameplayPrototype.unity";
        private const string SessionPath = "Assets/Prefabs/UI/MenuSession.prefab";
        private static readonly Color Ink = Hex("173B54"), Muted = Hex("526C7A"), Paper = Hex("F6F5ED");
        private static readonly Color Blue = Hex("235AC4"), Teal = Hex("087C69"), Yellow = Hex("F4C94F");
        private static Sprite rounded;
        private static TMP_FontAsset font;
        private static MenuSession sessionPrefab;

        [MenuItem("Memora/Criar cenas do menu")]
        public static void BuildAll()
        {
            try { Build(); }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        private static void Build()
        {
            foreach (string path in new[] { MainPath, SetupPath, GameplayPath, SessionPath })
                if (File.Exists(path)) throw new InvalidOperationException("O recurso já existe e será preservado: " + path);
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            EnsureFolder("Assets/UI/Menu");
            EnsureFolder("Assets/Prefabs/UI");
            EnsureFolder("Assets/ScriptableObjects/Levels/Menu");
            EnsureFolder("Assets/ScriptableObjects/Cards/Menu");
            if (!PrepareTextMeshPro()) return;
            ReimportTextShaders();
            ClearMissingDefaultSprite();
            rounded = CreateRoundedSprite();
            LevelDefinition[] levels = CreateLevels();
            sessionPrefab = CreateSession(levels);
            CreateMainMenu();
            CreateSetup();
            CreateGameplay();
            // The institutional splash (when present) stays the first scene: it is what the executable opens.
            const string SplashPath = "Assets/Scenes/InstitutionalSplash.unity";
            var scenes = new List<EditorBuildSettingsScene>();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SplashPath) != null) scenes.Add(new EditorBuildSettingsScene(SplashPath, true));
            scenes.Add(new EditorBuildSettingsScene(MainPath, true));
            scenes.Add(new EditorBuildSettingsScene(SetupPath, true));
            scenes.Add(new EditorBuildSettingsScene(GameplayPath, true));
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.path != SplashPath && scene.path != MainPath && scene.path != SetupPath && scene.path != GameplayPath) scenes.Add(scene);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            MenuVisualTheme.ApplyAll();
            if (previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            Debug.Log("MEMORA: MainMenu, GameSetup e GameplayPrototype criados e registrados no build.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static bool PrepareTextMeshPro()
        {
            const string destination = "Assets/TextMesh Pro";
            string fontPath = destination + "/Resources/Fonts & Materials/LiberationSans SDF.asset";
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            if (font != null) return true;
            string original = "Assets/TextMesh Pro";
            if (!AssetDatabase.IsValidFolder(original))
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Text).Assembly);
                string package = Path.Combine(info.resolvedPath, "Package Resources/TMP Essential Resources.unitypackage");
                AssetDatabase.importPackageCompleted += OnResourcesImported;
                AssetDatabase.importPackageFailed += OnResourcesFailed;
                UnityEditor.AssetPackage.Package.Import(package, false);
                return false;
            }
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
            if (font == null) throw new InvalidOperationException("Os recursos essenciais locais do TMP não foram encontrados.");
            return true;
        }

        private static void ReimportTextShaders()
        {
            const string path = "Assets/TextMesh Pro/Shaders";
            if (!Directory.Exists(path)) return;
            string[] includes = Directory.GetFiles(path, "*.cginc");
            foreach (string include in includes)
                AssetDatabase.ImportAsset(include.Replace('\\', '/'), ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            foreach (string file in Directory.GetFiles(path, "*.shader"))
            {
                // Explicit project paths also survive a previously cached relative include path.
                string source = File.ReadAllText(file);
                string updated = source;
                foreach (string include in includes)
                {
                    string name = Path.GetFileName(include);
                    updated = updated.Replace("\"" + name + "\"", "\"" + path + "/" + name + "\"");
                }
                if (updated != source) File.WriteAllText(file, updated, new System.Text.UTF8Encoding(false));
                AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(file.Replace('\\', '/'));
                if (shader != null) ShaderUtil.ClearCachedData(shader);
            }
        }

        private static void ClearMissingDefaultSprite()
        {
            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings == null) return;
            var serialized = new SerializedObject(settings);
            SerializedProperty sprite = serialized.FindProperty("m_defaultSpriteAsset");
            if (sprite.objectReferenceValue != null) return;
            sprite.objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        [MenuItem("Memora/Atualizar recursos visuais do menu")]
        public static void RefreshGraphics()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                // Keep the vendor resources at their standard path, including shader include files.
                if (AssetDatabase.IsValidFolder("Assets/UI/TextMeshPro") && !AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
                {
                    string error = AssetDatabase.MoveAsset("Assets/UI/TextMeshPro", "Assets/TextMesh Pro");
                    if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
                }
                ReimportTextShaders();
                ClearMissingDefaultSprite();
                foreach (string path in new[] { MainPath, SetupPath, GameplayPath })
                {
                    Scene scene = EditorSceneManager.OpenScene(path);
                    bool changed = false;
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (MenuSymbol symbol in root.GetComponentsInChildren<MenuSymbol>(true))
                            if (!symbol.TryGetComponent<CanvasRenderer>(out _))
                            {
                                symbol.gameObject.AddComponent<CanvasRenderer>();
                                symbol.SetAllDirty();
                                changed = true;
                            }
                    if (changed) EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("MEMORA: recursos visuais e shaders do menu atualizados.");
            }
            finally
            {
                if (previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }

        private static void OnResourcesImported(string packageName)
        {
            AssetDatabase.importPackageCompleted -= OnResourcesImported;
            AssetDatabase.importPackageFailed -= OnResourcesFailed;
            EditorApplication.delayCall += BuildAll;
        }

        private static void OnResourcesFailed(string packageName, string error)
        {
            AssetDatabase.importPackageCompleted -= OnResourcesImported;
            AssetDatabase.importPackageFailed -= OnResourcesFailed;
            Debug.LogError("Não foi possível importar os recursos locais do TMP: " + error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }

        private static Sprite CreateRoundedSprite()
        {
            const string path = "Assets/UI/Menu/RoundedPanel.png";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            const int size = 128;
            const float radius = 30f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius);
                    float qy = Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius);
                    float distance = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance));
                }
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(32f, 32f, 32f, 32f);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static LevelDefinition[] CreateLevels()
        {
            var cards = new CardData[2];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = ScriptableObject.CreateInstance<CardData>();
                Set(cards[i], "id", "prototype-card-" + i);
                Set(cards[i], "displayName", "Carta de configuração " + (i + 1));
                Set(cards[i], "associationId", "prototype-pair");
                AssetDatabase.CreateAsset(cards[i], "Assets/ScriptableObjects/Cards/Menu/PrototypeCard" + (i + 1) + ".asset");
            }
            string[] ids = { "memory", "logic", "reconstruction" };
            string[] names = { "Memória e associação", "Relações lógicas", "Reconstrução de imagens" };
            var levels = new LevelDefinition[3];
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i] = ScriptableObject.CreateInstance<LevelDefinition>();
                Set(levels[i], "id", ids[i]);
                Set(levels[i], "displayName", names[i]);
                Set(levels[i], "kind", i);
                Set(levels[i], "sceneName", "GameplayPrototype");
                if (i == 0) SetArray(levels[i], "cards", cards);
                AssetDatabase.CreateAsset(levels[i], "Assets/ScriptableObjects/Levels/Menu/" + ids[i] + ".asset");
            }
            return levels;
        }

        private static MenuSession CreateSession(LevelDefinition[] levels)
        {
            var root = new GameObject("GameSession");
            root.SetActive(false);
            GameManager manager = root.AddComponent<GameManager>();
            SceneLoader loader = root.AddComponent<SceneLoader>();
            MenuSession session = root.AddComponent<MenuSession>();
            SetArray(manager, "levelSequence", levels);
            Set(session, "gameManager", manager);
            Set(session, "loader", loader);
            RectTransform canvas = Rect("TransitionCanvas", root.transform, Vector2.zero, new Vector2(1920f, 1080f));
            Canvas overlayCanvas = canvas.gameObject.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 1000;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            Image overlay = Panel("TransitionOverlay", canvas, Vector2.zero, Vector2.zero, Ink, false);
            Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;
            CanvasGroup group = overlay.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            Set(loader, "transitionOverlay", group);
            root.SetActive(true);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SessionPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<MenuSession>();
        }

        private static (Scene scene, GameObject root, RectTransform canvas, RectTransform content) NewScreen(string name)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = name;
            var root = new GameObject(name);
            root.SetActive(false);
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(root.transform);
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Paper;
            var eventObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventObject.transform.SetParent(root.transform);
            eventObject.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            RectTransform canvas = Rect("Canvas", root.transform, Vector2.zero, new Vector2(1920f, 1080f));
            Canvas ui = canvas.gameObject.AddComponent<Canvas>();
            ui.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            Image background = Panel("Background", canvas, Vector2.zero, Vector2.zero, Paper, false);
            Stretch(background.rectTransform);
            Circle("BlueCloud", canvas, new Vector2(-920f, 480f), 560f, Hex("E5EDF5"));
            Circle("GreenCloud", canvas, new Vector2(980f, -540f), 740f, Hex("E8EEDB"));
            RectTransform content = Rect("Content", canvas, Vector2.zero, new Vector2(1640f, 900f));
            MenuLayoutFitter fitter = canvas.gameObject.AddComponent<MenuLayoutFitter>();
            Set(fitter, "content", content);
            content.gameObject.AddComponent<CanvasGroup>();
            content.gameObject.AddComponent<MenuEntrance>();
            Brand(content);
            var entry = root.AddComponent<MenuSceneEntry>();
            Set(entry, "sessionPrefab", sessionPrefab);
            return (scene, root, canvas, content);
        }

        private static void Brand(RectTransform content)
        {
            Pill("LocalPlayers", content, "1 a 6 jogadores  •  no mesmo dispositivo", new Vector2(525f, 397f), new Vector2(550f, 52f), Hex("E8EEF4"), Ink, 19f);
            Label("Footer", content, "Cada lembrança fica melhor quando é compartilhada.", new Vector2(0f, -408f), new Vector2(1500f, 48f), 21f, Muted);
        }

        private static void CreateMainMenu()
        {
            var screen = NewScreen("MainMenu");
            RectTransform title = Rect("TitlePanel", screen.content, new Vector2(-375f, 66f), new Vector2(820f, 570f));
            Label("Eyebrow", title, "UMA DESCOBERTA EM CADA PARTIDA", new Vector2(0f, 230f), new Vector2(820f, 42f), 19f, Teal, TextAlignmentOptions.MidlineLeft, true).characterSpacing = 3f;
            Label("GameTitle", title, "MEMORA", new Vector2(0f, 137f), new Vector2(840f, 176f), 145f, Ink, TextAlignmentOptions.MidlineLeft, true).characterSpacing = 2f;
            Label("Subtitle", title, "Memória em Equipe", new Vector2(0f, 36f), new Vector2(820f, 72f), 47f, Ink, TextAlignmentOptions.MidlineLeft);
            Label("Description", title, "Grandes descobertas\ncomeçam em equipe.", new Vector2(0f, -68f), new Vector2(820f, 98f), 31f, Muted, TextAlignmentOptions.MidlineLeft);
            Pill("MemoryTag", title, "Memória", new Vector2(-325f, -160f), new Vector2(170f, 46f), Hex("E4EBFB"), Blue);
            Pill("LogicTag", title, "Lógica", new Vector2(-140f, -160f), new Vector2(170f, 46f), Hex("E1EEE6"), Teal);
            Pill("TogetherTag", title, "Cooperação", new Vector2(56f, -160f), new Vector2(192f, 46f), Hex("FAEFCB"), Ink);
            MemoryCard(screen.content, new Vector2(-656f, -263f), -13f, Hex("DCE7F7"), Blue, MenuSymbol.SymbolKind.Heart);
            MemoryCard(screen.content, new Vector2(-451f, -252f), 10f, Color.white, Yellow, MenuSymbol.SymbolKind.Star);
            Circle("LittleDot", screen.content, new Vector2(-275f, -275f), 24f, Teal);
            Circle("LittleDot2", screen.content, new Vector2(-233f, -275f), 14f, Yellow);
            RectTransform panel = CardPanel("MenuPanel", screen.content, new Vector2(507f, -17f), new Vector2(540f, 620f));
            Label("MenuHeading", panel, "Vamos jogar?", new Vector2(0f, 235f), new Vector2(460f, 70f), 43f, Ink, TextAlignmentOptions.Center, true);
            Label("MenuHint", panel, "Uma equipe. Muitas descobertas.", new Vector2(0f, 177f), new Vector2(470f, 44f), 21f, Muted);
            Button newGame = Button("NewGameButton", panel, "Novo Jogo", new Vector2(0f, 77f), new Vector2(438f, 94f), Teal, Color.white, 32f);
            Button continueGame = Button("ContinueButton", panel, "Continuar", new Vector2(0f, -38f), new Vector2(438f, 94f), Hex("E6EDF6"), Ink, 32f);
            continueGame.interactable = false;
            Button exit = Button("ExitButton", panel, "Sair", new Vector2(0f, -153f), new Vector2(438f, 84f), Hex("F0F2EE"), Ink, 29f);
            TMP_Text feedback = Label("FeedbackPanel", panel, "Comece uma nova aventura em equipe!", new Vector2(0f, -250f), new Vector2(448f, 70f), 19f, Muted);
            var view = screen.root.AddComponent<MainMenuView>();
            Set(view, "newGameButton", newGame); Set(view, "continueButton", continueGame); Set(view, "exitButton", exit); Set(view, "feedbackLabel", feedback);
            BuildConfirmation(screen.canvas, view);
            var controller = screen.root.AddComponent<MainMenuController>();
            Set(controller, "view", view);
            Set(screen.root.GetComponent<MenuSceneEntry>(), "screen", controller);
            SaveScreen(screen.scene, screen.root, MainPath);
        }

        private static void BuildConfirmation(RectTransform canvas, MainMenuView view)
        {
            Image backdrop = Panel("ConfirmationPanel", canvas, Vector2.zero, Vector2.zero, new Color(0.04f, 0.12f, 0.18f, 0.62f), false);
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;
            RectTransform card = CardPanel("ConfirmationCard", backdrop.transform, Vector2.zero, new Vector2(790f, 460f));
            TMP_Text title = Label("Title", card, "Começar de novo?", new Vector2(0f, 143f), new Vector2(700f, 80f), 43f, Ink, TextAlignmentOptions.Center, true);
            TMP_Text message = Label("Message", card, "Seu progresso será substituído ao iniciar a nova equipe.", new Vector2(0f, 30f), new Vector2(680f, 138f), 27f, Muted);
            Button cancel = Button("CancelButton", card, "Cancelar", new Vector2(-177f, -140f), new Vector2(300f, 86f), Hex("E8EDF3"), Ink, 28f);
            Button confirm = Button("ConfirmButton", card, "Novo jogo", new Vector2(177f, -140f), new Vector2(300f, 86f), Teal, Color.white, 28f);
            Set(view, "confirmationPanel", backdrop.gameObject); Set(view, "confirmationTitle", title); Set(view, "confirmationMessage", message);
            Set(view, "confirmationAcceptLabel", confirm.GetComponentInChildren<TMP_Text>()); Set(view, "confirmButton", confirm); Set(view, "cancelButton", cancel);
            backdrop.gameObject.SetActive(false);
        }

        private static void CreateSetup()
        {
            var screen = NewScreen("GameSetup");
            Label("Heading", screen.content, "Preparar Partida", new Vector2(0f, 285f), new Vector2(1400f, 90f), 61f, Ink, TextAlignmentOptions.Center, true);
            Label("Description", screen.content, "Escolham seus nomes. A próxima descoberta é de vocês!", new Vector2(0f, 214f), new Vector2(1400f, 55f), 27f, Muted);
            RectTransform card = CardPanel("SetupPanel", screen.content, new Vector2(0f, -73f), new Vector2(1460f, 530f));
            Label("TeamHeading", card, "Quantos vão jogar?", new Vector2(-433f, 165f), new Vector2(500f, 62f), 34f, Ink, TextAlignmentOptions.Center, true);
            Label("TeamHint", card, "De 1 a 6 participantes,\nno mesmo dispositivo.", new Vector2(-433f, 95f), new Vector2(500f, 80f), 23f, Muted);
            Button fewer = Button("FewerPlayersButton", card, "-", new Vector2(-597f, -6f), new Vector2(76f, 76f), Hex("E4EBF7"), Blue, 40f);
            TMP_Text count = Label("PlayerCount", card, "2 jogadores", new Vector2(-433f, -6f), new Vector2(245f, 82f), 34f, Ink, TextAlignmentOptions.Center, true);
            Button more = Button("MorePlayersButton", card, "+", new Vector2(-269f, -6f), new Vector2(76f, 76f), Hex("E4EBF7"), Blue, 40f);
            Label("NamesHeading", card, "Quem faz parte da equipe?", new Vector2(250f, 202f), new Vector2(730f, 54f), 29f, Ink, TextAlignmentOptions.Center, true);
            var inputs = new TMP_InputField[6];
            for (int i = 0; i < inputs.Length; i++) inputs[i] = Input(card, i, new Vector2(250f, 143f - i * 58f));
            Button back = Button("BackButton", card, "Voltar", new Vector2(-478f, -183f), new Vector2(265f, 80f), Hex("E9EDF3"), Ink, 28f);
            Button start = Button("StartButton", card, "Iniciar", new Vector2(-169f, -183f), new Vector2(265f, 80f), Teal, Color.white, 30f);
            TMP_Text feedback = Label("FeedbackPanel", screen.content, "Todos têm um lugar na equipe. Os nomes podem ser alterados acima.", new Vector2(0f, -365f), new Vector2(1450f, 48f), 21f, Muted);
            var view = screen.root.AddComponent<GameSetupView>();
            Set(view, "fewerButton", fewer); Set(view, "moreButton", more); Set(view, "startButton", start); Set(view, "backButton", back);
            Set(view, "countLabel", count); Set(view, "feedbackLabel", feedback); SetArray(view, "nameInputs", inputs);
            var controller = screen.root.AddComponent<GameSetupController>();
            Set(controller, "view", view); Set(screen.root.GetComponent<MenuSceneEntry>(), "screen", controller);
            SaveScreen(screen.scene, screen.root, SetupPath);
        }

        private static TMP_InputField Input(RectTransform parent, int index, Vector2 position)
        {
            RectTransform row = Rect("PlayerRow" + (index + 1), parent, position, new Vector2(730f, 50f));
            Pill("Number", row, (index + 1).ToString(), new Vector2(-333f, 0f), new Vector2(46f, 46f), Hex("E3EBF5"), Blue, 22f);
            Image background = Panel("PlayerName" + (index + 1), row, new Vector2(35f, 0f), new Vector2(630f, 50f), Hex("F1F4F7"));
            background.raycastTarget = true;
            TMP_InputField field = background.gameObject.AddComponent<TMP_InputField>();
            RectTransform textArea = Rect("TextArea", background.transform, Vector2.zero, Vector2.zero);
            Stretch(textArea, 20f, 4f);
            textArea.gameObject.AddComponent<RectMask2D>();
            TMP_Text text = Label("Text", textArea, "", Vector2.zero, Vector2.zero, 25f, Ink, TextAlignmentOptions.MidlineLeft);
            Stretch(text.rectTransform);
            TMP_Text placeholder = Label("Placeholder", textArea, "Nome do participante", Vector2.zero, Vector2.zero, 25f, Muted, TextAlignmentOptions.MidlineLeft);
            Stretch(placeholder.rectTransform);
            field.textViewport = textArea;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.targetGraphic = background;
            field.characterLimit = 24;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.text = "Jogador " + (index + 1);
            Colors(field, Color.white);
            if (index >= 2) row.gameObject.SetActive(false);
            return field;
        }

        private static void CreateGameplay()
        {
            var screen = NewScreen("GameplayPrototype");
            MemoryCard(screen.content, new Vector2(-170f, 205f), -12f, Hex("DDE8FA"), Blue, MenuSymbol.SymbolKind.Heart);
            MemoryCard(screen.content, new Vector2(30f, 205f), 7f, Color.white, Yellow, MenuSymbol.SymbolKind.Star);
            TMP_Text title = Label("PrototypeTitle", screen.content, "Primeiro nível em desenvolvimento", new Vector2(0f, 27f), new Vector2(1500f, 88f), 53f, Ink, TextAlignmentOptions.Center, true);
            Label("Description", screen.content, "Sua equipe está pronta!\nEm breve, vocês vão descobrir as cartas do MEMORA.", new Vector2(0f, -65f), new Vector2(1300f, 100f), 28f, Muted);
            TMP_Text names = Label("Players", screen.content, "Sua equipe", new Vector2(0f, -159f), new Vector2(1450f, 68f), 27f, Teal, TextAlignmentOptions.Center, true);
            TMP_Text level = Label("CurrentLevel", screen.content, "Memória e associação", new Vector2(-260f, -224f), new Vector2(700f, 48f), 21f, Muted);
            TMP_Text score = Label("TeamScore", screen.content, "Pontos da equipe: 0", new Vector2(360f, -224f), new Vector2(500f, 48f), 21f, Muted);
            Button back = Button("ReturnToMenuButton", screen.content, "Voltar ao menu", new Vector2(0f, -306f), new Vector2(390f, 88f), Teal, Color.white, 29f);
            TMP_Text feedback = Label("FeedbackPanel", screen.content, "Seu ponto de partida está salvo.", new Vector2(0f, -367f), new Vector2(1450f, 46f), 21f, Muted);
            UIManager hud = screen.root.AddComponent<UIManager>();
            hud.enabled = false;
            Set(hud, "scoreLabel", score); Set(hud, "levelLabel", level);
            var controller = screen.root.AddComponent<GameplayPrototypeController>();
            Set(controller, "hud", hud); Set(controller, "playersLabel", names); Set(controller, "feedbackLabel", feedback);
            Set(controller, "titleLabel", title); Set(controller, "backButton", back);
            Set(screen.root.GetComponent<MenuSceneEntry>(), "screen", controller);
            SaveScreen(screen.scene, screen.root, GameplayPath);
        }

        private static void MemoryCard(Transform parent, Vector2 position, float angle, Color fill, Color symbolColor, MenuSymbol.SymbolKind kind)
        {
            RectTransform card = CardPanel("IllustratedCard", parent, position, new Vector2(161f, 187f), fill);
            card.localEulerAngles = new Vector3(0f, 0f, angle);
            parent.GetChild(card.GetSiblingIndex() - 1).localEulerAngles = new Vector3(0f, 0f, angle);
            RectTransform icon = Rect("Symbol", card, new Vector2(0f, 5f), new Vector2(92f, 92f));
            MenuSymbol symbol = icon.gameObject.AddComponent<MenuSymbol>();
            symbol.color = symbolColor;
            symbol.raycastTarget = false;
            Set(symbol, "kind", (int)kind);
            Label("CardNumber", card, "MEMORA", new Vector2(0f, -62f), new Vector2(135f, 25f), 14f, Ink, TextAlignmentOptions.Center, true).characterSpacing = 3f;
        }

        private static RectTransform CardPanel(string name, Transform parent, Vector2 position, Vector2 size, Color? fill = null)
        {
            Image shadow = Panel(name + "Shadow", parent, position + new Vector2(0f, -11f), size, new Color(0.08f, 0.20f, 0.26f, 0.09f));
            Image card = Panel(name, parent, position, size, fill ?? Color.white);
            shadow.raycastTarget = false;
            return card.rectTransform;
        }

        private static void Pill(string name, Transform parent, string text, Vector2 position, Vector2 size, Color background, Color textColor, float fontSize = 20f)
        {
            Image panel = Panel(name, parent, position, size, background);
            Label("Text", panel.transform, text, Vector2.zero, size - new Vector2(12f, 0f), fontSize, textColor, TextAlignmentOptions.Center, true);
        }

        private static void Circle(string name, Transform parent, Vector2 position, float size, Color color)
        {
            RectTransform rect = Rect(name, parent, position, new Vector2(size, size));
            MenuSymbol shape = rect.gameObject.AddComponent<MenuSymbol>();
            Set(shape, "kind", (int)MenuSymbol.SymbolKind.Circle);
            shape.color = color;
            shape.raycastTarget = false;
        }

        private static Button Button(string name, Transform parent, string text, Vector2 position, Vector2 size, Color fill, Color textColor, float fontSize)
        {
            Image image = Panel(name, parent, position, size, fill);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Colors(button, fill);
            Label("Label", image.transform, text, Vector2.zero, size - new Vector2(32f, 8f), fontSize, textColor, TextAlignmentOptions.Center, true);
            image.gameObject.AddComponent<MenuButtonFeedback>();
            return button;
        }

        private static void Colors(Selectable selectable, Color fill)
        {
            ColorBlock colors = selectable.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.96f, 1f);
            colors.selectedColor = new Color(0.90f, 0.95f, 1f);
            colors.pressedColor = new Color(0.78f, 0.86f, 0.92f);
            colors.disabledColor = new Color(0.70f, 0.74f, 0.77f, 0.65f);
            colors.fadeDuration = 0.12f;
            selectable.colors = colors;
        }

        private static TMP_Text Label(string name, Transform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool bold = false)
        {
            RectTransform rect = Rect(name, parent, position, size);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = alignment;
            label.color = color;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        private static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color fill, bool round = true)
        {
            RectTransform rect = Rect(name, parent, position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = fill;
            if (round) { image.sprite = rounded; image.type = Image.Type.Sliced; }
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            var rect = (RectTransform)gameObject.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect, float horizontal = 0f, float vertical = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }

        private static void SaveScreen(Scene scene, GameObject root, string path)
        {
            root.SetActive(true);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Não foi possível salvar " + path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
        }

        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color color); return color; }

        private static void Set(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Set(Object target, string property, string value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void Set(Object target, string property, int value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty field = serialized.FindProperty(property);
            if (field.propertyType == SerializedPropertyType.Enum) field.enumValueIndex = value;
            else field.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void SetArray<T>(Object target, string property, T[] values) where T : Object
        {
            var serialized = new SerializedObject(target);
            SerializedProperty field = serialized.FindProperty(property);
            field.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) field.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
