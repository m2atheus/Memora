using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Memora.Controllers;
using Memora.Core;
using Memora.Gameplay;
using Memora.Levels;
using Memora.Models;
using Memora.Multiplayer;
using Memora.UI;
using Memora.Views;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Editor
{
    /// <summary>Authoring only: creates the new scene and augments the existing setup in place.</summary>
    public static class BoardGameplayBuilder
    {
        private const string DataFolder = "Assets/ScriptableObjects/Gameplay";
        private const string SessionPath = "Assets/Prefabs/UI/MenuSession.prefab";
        private static Sprite rounded;
        private static TMP_FontAsset font;
        private static CharacterCatalog catalog;
        private static CardData[] cardPool;
        private static BoardPieceUI piecePrefab;

        [MenuItem("Memora/Construir gameplay de tabuleiro")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Aguarde o Unity sair do Play Mode e compilar.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Salve a cena aberta antes de instalar a gameplay.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Directory.CreateDirectory(DataFolder);
                Directory.CreateDirectory("Assets/Prefabs/Gameplay");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Menu/RoundedPanel.png");
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/GameSetup/Memora Rounded SemiBold SDF.asset");
                if (rounded == null || font == null) throw new InvalidOperationException("Recursos da UI existentes não encontrados.");
                ImportSprites();
                CreateData();
                CreatePiecePrefab();
                AugmentSetup();
                CreateGameplay();
                RegisterFlow();
                AssetDatabase.SaveAssets();
                File.WriteAllText("Library/MemoraGameplay.status", "SUCCESS Build BoardGameplay and character selection");
            }
            finally { if (previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous); }
        }

        private static void ImportSprites()
        {
            foreach (string path in Directory.GetFiles("Assets/Art/Gameplay", "*.png", SearchOption.AllDirectories))
            {
                string assetPath = path.Replace('\\', '/');
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = assetPath.Contains("/Characters/") ? SpriteImportMode.Multiple : SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.isReadable = assetPath.Contains("/Characters/");
                importer.maxTextureSize = 2048;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                if (!assetPath.Contains("/Characters/")) continue;
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                Color32[] pixels = texture.GetPixels32();
                int left = texture.width, bottom = texture.height, right = 0, top = 0;
                for (int y = 0; y < texture.height; y++) for (int x = 0; x < texture.width; x++)
                    if (pixels[y * texture.width + x].a >= 32)
                    { left = Math.Min(left, x); right = Math.Max(right, x); bottom = Math.Min(bottom, y); top = Math.Max(top, y); }
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                SpriteRect sprite = provider.GetSpriteRects().FirstOrDefault() ?? new SpriteRect { spriteID = GUID.Generate() };
                sprite.name = Path.GetFileNameWithoutExtension(assetPath);
                sprite.rect = new Rect(left, bottom, right - left + 1, top - bottom + 1);
                sprite.pivot = new Vector2(.5f, 0f);
                sprite.alignment = SpriteAlignment.Custom;
                provider.SetSpriteRects(new[] { sprite });
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(sprite.name, sprite.spriteID) });
                provider.Apply();
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }

        private static void CreateData()
        {
            catalog = Asset<CharacterCatalog>(DataFolder + "/Characters.asset");
            Sprite[] sprites = PlayerCharacters.Ids.Select(id => Sprite("Assets/Art/Gameplay/Characters/" + id + ".png")).ToArray();
            SetArray(catalog, "sprites", sprites);
            var cards = new List<CardData>();
            for (int i = 0; i < sprites.Length; i++) for (int pair = 0; pair < 2; pair++)
            {
                string id = PlayerCharacters.Ids[i];
                CardData card = Asset<CardData>(DataFolder + "/Card_" + id + "_" + pair + ".asset");
                Set(card, "id", id + "_" + pair);
                Set(card, "associationId", id);
                Set(card, "displayName", PlayerCharacters.Name(id));
                Set(card, "image", sprites[i]);
                cards.Add(card);
            }
            // Advanced challenges use 8 pairs, more than the six characters: extra pairs reuse existing menu art.
            var extraPairs = new[]
            {
                ("ideia", "Ideia", "Assets/Art/UI/MenuPrincipal/04_cartas/carta_cerebro.png"),
                ("quebra_cabeca", "Quebra-cabeça", "Assets/Art/UI/MenuPrincipal/04_cartas/carta_quebra_cabeca.png"),
                ("estrela", "Estrela", "Assets/Art/UI/MenuPrincipal/05_decoracoes/estrela_amarela.png")
            };
            foreach (var (id, name, path) in extraPairs)
                for (int pair = 0; pair < 2; pair++)
                {
                    CardData card = Asset<CardData>(DataFolder + "/Card_" + id + "_" + pair + ".asset");
                    Set(card, "id", id + "_" + pair);
                    Set(card, "associationId", id);
                    Set(card, "displayName", name);
                    Set(card, "image", Sprite(path));
                    cards.Add(card);
                }
            cardPool = cards.ToArray();
            BoardData board = Asset<BoardData>(DataFolder + "/Board15.asset");
            var serialized = new SerializedObject(board);
            var tiles = serialized.FindProperty("tiles");
            tiles.arraySize = 15;
            for (int i = 0; i < 15; i++)
            {
                var tile = tiles.GetArrayElementAtIndex(i);
                tile.FindPropertyRelative("position.x").intValue = i;
                tile.FindPropertyRelative("position.y").intValue = 0;
                tile.FindPropertyRelative("isWalkable").boolValue = true;
                tile.FindPropertyRelative("challengeId").stringValue = "memory-" + (i + 1);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            GameObject session = PrefabUtility.LoadPrefabContents(SessionPath);
            try { Set(session.GetComponent<GameManager>(), "boardData", board); PrefabUtility.SaveAsPrefabAsset(session, SessionPath); }
            finally { PrefabUtility.UnloadPrefabContents(session); }
        }

        private static void CreatePiecePrefab()
        {
            RectTransform rect = Rect("BoardPiece", null, Vector2.zero, new Vector2(48, 72));
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = catalog.GetSprite("blue");
            image.preserveAspect = true;
            image.raycastTarget = false;
            rect.pivot = new Vector2(.5f, 0f);
            var piece = rect.gameObject.AddComponent<BoardPieceUI>();
            Set(piece, "portrait", image);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rect.gameObject, "Assets/Prefabs/Gameplay/BoardPiece.prefab");
            piecePrefab = prefab.GetComponent<BoardPieceUI>();
            Object.DestroyImmediate(rect.gameObject);
        }

        private static void AugmentSetup()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/GameSetup.unity");
            GameObject root = scene.GetRootGameObjects().Single(item => item.GetComponent<GameSetupView>() != null);
            if (root.GetComponent<PlayerSelectionUI>() != null) return; // Preserve authored choices on repeated builds.
            var selection = root.AddComponent<PlayerSelectionUI>();
            Set(selection, "view", root.GetComponent<GameSetupView>());
            Set(selection, "catalog", catalog);
            Set(root.GetComponent<GameSetupController>(), "characterSelection", selection);
            var buttons = new List<Button>();
            var portraits = new List<Image>();
            for (int i = 1; i <= 6; i++)
            {
                RectTransform row = Find(root.transform, "PlayerRow" + i);
                Button choose = Button("ChoosePiece" + i, row, "", Vector2.zero, new Vector2(72, 56), "C8E8F9");
                var size = choose.gameObject.AddComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = 72;
                size.minHeight = size.preferredHeight = 56;
                Image portrait = Picture("Portrait", choose.transform, catalog.GetSprite(PlayerCharacters.Ids[i - 1]), new Vector2(-7, 0), new Vector2(40, 50));
                Label("ChangeHint", choose.transform, "+", new Vector2(23, -10), new Vector2(20, 24), 20);
                buttons.Add(choose); portraits.Add(portrait);
            }
            SetArray(selection, "playerButtons", buttons);
            SetArray(selection, "playerPortraits", portraits);
            Find(root.transform, "NamesHeading").GetComponent<TMP_Text>().text = "2. Nomes e personagens";
            Find(root.transform, "Description").GetComponent<TMP_Text>().text = "Escolham os nomes. Cliquem nas peças para trocar de personagem.";
            RectTransform canvas = Find(root.transform, "Canvas");
            GameObject overlay = Overlay("CharacterPicker", canvas, out RectTransform panel, new Vector2(1080, 770));
            TMP_Text title = Label("PickerTitle", panel, "Escolha sua peça", new Vector2(-50, 320), new Vector2(880, 70), 38);
            Button close = Button("ClosePickerButton", panel, "Fechar", new Vector2(410, 322), new Vector2(150, 52), "B9E0F5");
            Label("PickerHint", panel, "Cada participante tem sua própria peça. As peças ocupadas ficam marcadas.", new Vector2(0, 261), new Vector2(1000, 50), 23);
            var choices = new List<Button>(); var statuses = new List<TMP_Text>(); var outlines = new List<Outline>();
            for (int i = 0; i < 6; i++)
            {
                float x = (i % 3 - 1) * 326;
                float y = i < 3 ? 102 : -166;
                Button choice = Button("CharacterChoice_" + PlayerCharacters.Ids[i], panel, "", new Vector2(x, y), new Vector2(304, 244), "EAF5FF");
                Picture("Character", choice.transform, catalog.GetSprite(PlayerCharacters.Ids[i]), new Vector2(0, 28), new Vector2(100, 145));
                Label("ColorName", choice.transform, PlayerCharacters.Name(PlayerCharacters.Ids[i]), new Vector2(0, -62), new Vector2(270, 36), 25);
                TMP_Text status = Label("Availability", choice.transform, "Disponível", new Vector2(0, -98), new Vector2(280, 34), 19);
                Outline outline = choice.gameObject.AddComponent<Outline>();
                outline.effectColor = Hex("279B67"); outline.effectDistance = new Vector2(3, -3); outline.enabled = false;
                ColorBlock colors = choice.colors; colors.disabledColor = new Color(.67f, .72f, .77f, 1f); choice.colors = colors;
                choices.Add(choice); statuses.Add(status); outlines.Add(outline);
            }
            Set(selection, "picker", overlay); Set(selection, "pickerTitle", title); Set(selection, "closeButton", close);
            SetArray(selection, "choices", choices); SetArray(selection, "availability", statuses); SetArray(selection, "selectedOutlines", outlines);
            overlay.SetActive(false);
            GameSetupLayoutEditor.Rebuild(root);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Falha ao salvar a seleção no GameSetup.");
        }

        private static void CreateGameplay()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("BoardGameplay");
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(root.transform); cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.GetComponent<Camera>(); camera.orthographic = true;
            camera.transform.position = new Vector3(0, 0, -10); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Hex("318DD0");
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(root.transform); events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            RectTransform canvas = Rect("Canvas", root.transform, Vector2.zero, Vector2.zero);
            canvas.gameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            Image background = Picture("Background", canvas, Sprite("Assets/Art/UI/MenuPrincipal/06_fundo/paisagem_gamesetup.png"), Vector2.zero, Vector2.zero);
            var backgroundFit = background.gameObject.AddComponent<AspectRatioFitter>();
            backgroundFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; backgroundFit.aspectRatio = background.sprite.rect.width / background.sprite.rect.height;
            RectTransform content = Rect("Content", canvas, Vector2.zero, new Vector2(1760, 960));
            var fitter = canvas.gameObject.AddComponent<MenuLayoutFitter>(); Set(fitter, "content", content);
            SetVector(fitter, "designSize", new Vector2(1760, 960)); SetFloat(fitter, "margin", 24);
            var ui = root.AddComponent<GameplayUI>(); Set(ui, "catalog", catalog);
            var controller = root.AddComponent<BoardGameplayController>();
            var entry = root.AddComponent<MenuSceneEntry>(); Set(entry, "sessionPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(SessionPath).GetComponent<MenuSession>()); Set(entry, "screen", controller);
            Set(controller, "ui", ui);
            Image hud = Panel("HUD", content, new Vector2(0, 428), new Vector2(1690, 104), "D9ECFA");
            Image active = Picture("ActivePortrait", hud.transform, catalog.GetSprite("blue"), new Vector2(-760, 0), new Vector2(66, 88));
            Label("ActiveHeading", hud.transform, "Vez de", new Vector2(-510, 26), new Vector2(390, 28), 21, TextAlignmentOptions.MidlineLeft);
            TMP_Text activeName = Label("ActivePlayer", hud.transform, "Jogador 1", new Vector2(-510, -12), new Vector2(390, 48), 32, TextAlignmentOptions.MidlineLeft);
            TMP_Text house = Label("CurrentHouse", hud.transform, "Casa 1 de 15", new Vector2(-55, 20), new Vector2(300, 42), 31);
            TMP_Text progress = Label("ProgressLabel", hud.transform, "0 de 15 desafios", new Vector2(305, 21), new Vector2(330, 36), 24);
            Image track = Panel("ProgressTrack", hud.transform, new Vector2(305, -17), new Vector2(340, 14), "A8CBE3");
            Image fill = Panel("ProgressFill", track.transform, Vector2.zero, new Vector2(340, 14), "35B981");
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0; fill.fillAmount = 0;
            Button pause = Button("PauseButton", hud.transform, "Pausar", new Vector2(700, 0), new Vector2(210, 64), "B9E0F5");
            Set(ui, "activePortrait", active); Set(ui, "activePlayerLabel", activeName); Set(ui, "houseLabel", house);
            Set(ui, "progressLabel", progress); Set(ui, "progressFill", fill); Set(ui, "pauseButton", pause);
            Image boardImage = Picture("BoardArtwork", content, Sprite("Assets/Art/Gameplay/Board/trilha.png"), new Vector2(0, -18), new Vector2(1420, 1420f * 940f / 1672f));
            var path = boardImage.gameObject.AddComponent<BoardPathView>();
            Set(path, "board", boardImage.rectTransform); Set(path, "catalog", catalog); Set(path, "piecePrefab", piecePrefab);
            Vector2[] positions = {
                new Vector2(358,210), new Vector2(608,158), new Vector2(868,183), new Vector2(1110,228), new Vector2(1352,226),
                new Vector2(1375,485), new Vector2(1125,538), new Vector2(866,524), new Vector2(603,473), new Vector2(339,438),
                new Vector2(237,705), new Vector2(490,759), new Vector2(733,786), new Vector2(981,807), new Vector2(1235,779)
            };
            var points = new List<RectTransform>();
            for (int i = 0; i < positions.Length; i++) points.Add(Anchor("House_" + (i + 1).ToString("00"), boardImage.transform, positions[i]));
            SetArray(path, "housePoints", points);
            Set(path, "rightBend", Anchor("Curve_05_06", boardImage.transform, new Vector2(1630, 355)));
            Set(path, "leftBend", Anchor("Curve_10_11", boardImage.transform, new Vector2(50, 565)));
            Set(controller, "boardView", path);
            TMP_Text hint = Label("BoardHint", content, "Cada um joga na sua vez. A equipe pode ajudar!", new Vector2(0, -450), new Vector2(1650, 46), 25);
            Set(ui, "boardHint", hint);
            CreateChallenge(canvas, controller, ui);
            CreatePause(canvas, ui);
            CreateCompletion(canvas, ui);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, "Assets/Scenes/BoardGameplay.unity")) throw new IOException("Falha ao salvar BoardGameplay.");
        }

        private static void CreateChallenge(RectTransform canvas, BoardGameplayController controller, GameplayUI ui)
        {
            GameObject overlay = Overlay("MemoryChallengeOverlay", canvas, out RectTransform panel, new Vector2(1140, 800));
            TMP_Text title = Label("ChallengeTitle", panel, "Desafio de memória", new Vector2(-90, 330), new Vector2(850, 68), 40);
            TMP_Text instructions = Label("ChallengeInstructions", panel, "Encontrem os pares em equipe.", new Vector2(0, 265), new Vector2(1040, 50), 26);
            Button pause = Button("ChallengePauseButton", panel, "Pausar", new Vector2(435, 332), new Vector2(170, 52), "B9E0F5");
            RectTransform gridRect = Rect("MemoryCards", panel, new Vector2(0, -12), new Vector2(1020, 454));
            GridLayoutGroup grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(192, 214); grid.spacing = new Vector2(20, 20); grid.childAlignment = TextAnchor.MiddleCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;
            // Eight authored slots; MemoryChallenge clones the rest at runtime (up to 8 pairs + 1 special card).
            var cards = new List<MemoryCardUI>();
            for (int i = 0; i < 8; i++)
            {
                RectTransform slot = Rect("MemoryCard_" + i, gridRect, Vector2.zero, grid.cellSize);
                Image face = Panel("Visual", slot, Vector2.zero, grid.cellSize - new Vector2(8, 8), "1F6FCA");
                face.raycastTarget = true;
                Button button = face.gameObject.AddComponent<Button>(); button.targetGraphic = face;
                ColorBlock colors = button.colors; colors.disabledColor = Color.white; button.colors = colors;
                Image symbol = Picture("Symbol", face.transform, catalog.GetSprite("blue"), new Vector2(0, 16), new Vector2(116, 146)); symbol.gameObject.SetActive(false);
                TMP_Text caption = Label("Caption", face.transform, "?", new Vector2(0, -71), new Vector2(172, 52), 23);
                var card = slot.gameObject.AddComponent<MemoryCardUI>();
                Set(card, "button", button); Set(card, "visual", face.rectTransform); Set(card, "surface", face); Set(card, "symbol", symbol); Set(card, "caption", caption);
                cards.Add(card);
            }
            TMP_Text feedback = Label("ChallengeFeedback", panel, "Virem duas cartas e procurem os pares.", new Vector2(0, -308), new Vector2(1050, 82), 25);
            var challenge = overlay.AddComponent<MemoryChallenge>(); SetArray(challenge, "cardPool", cardPool); SetArray(challenge, "cards", cards); Set(challenge, "grid", grid);
            // Houses 1-5: identical pairs of the educational cards.
            Set(challenge, "firstPhaseBank", AssetDatabase.LoadAssetAtPath<EducationalCardBank>(DataFolder + "/CartasEducativasFase1.asset"));
            // Houses 6-10: "Memória das Conexões", pairs of different cards with a logical relation.
            Set(challenge, "connectionBank", AssetDatabase.LoadAssetAtPath<ConnectionCardBank>(DataFolder + "/CartasConexoesFase2.asset"));
            // Houses 11-15: "Perguntas e Respostas", a question and the card with its answer.
            Set(challenge, "quizBank", AssetDatabase.LoadAssetAtPath<QuizCardBank>(DataFolder + "/CartasPerguntasFase3.asset"));
            Set(controller, "challenge", challenge); Set(ui, "challengeOverlay", overlay); Set(ui, "challengeTitle", title);
            Set(ui, "challengeInstructions", instructions); Set(ui, "challengeFeedback", feedback); Set(ui, "challengePauseButton", pause);
            overlay.SetActive(false);
        }

        private static void CreatePause(RectTransform canvas, GameplayUI ui)
        {
            GameObject overlay = Overlay("PauseOverlay", canvas, out RectTransform panel, new Vector2(820, 500));
            Label("PauseTitle", panel, "Uma pausa para a equipe", new Vector2(0, 165), new Vector2(740, 70), 40);
            TMP_Text feedback = Label("PauseFeedback", panel, "A equipe pode descansar. O desafio continua ao voltar.", new Vector2(0, 75), new Vector2(730, 90), 26);
            Button resume = Button("ResumeButton", panel, "Continuar", new Vector2(0, -35), new Vector2(400, 76), "B9E0F5");
            Button exit = Button("SaveExitButton", panel, "Salvar e voltar ao menu", new Vector2(0, -140), new Vector2(570, 76), "EAF5FF");
            Set(ui, "pauseOverlay", overlay); Set(ui, "pauseFeedback", feedback); Set(ui, "resumeButton", resume); Set(ui, "saveExitButton", exit);
            overlay.SetActive(false);
        }

        private static void CreateCompletion(RectTransform canvas, GameplayUI ui)
        {
            GameObject overlay = Overlay("CompletionOverlay", canvas, out RectTransform panel, new Vector2(1100, 810));
            Label("CompletionTitle", panel, "Parabéns, equipe!", new Vector2(0, 320), new Vector2(1000, 78), 52);
            Label("CompletionMessage", panel, "Vocês chegaram juntos! Cada lembrança e cada ajuda fizeram a diferença.", new Vector2(0, 240), new Vector2(960, 74), 28);
            var portraits = new List<Image>(); var names = new List<TMP_Text>();
            for (int i = 0; i < 6; i++)
            {
                RectTransform row = Rect("TeamMember" + i, panel, new Vector2(i % 2 == 0 ? -250 : 250, 105 - i / 2 * 115), new Vector2(470, 100));
                portraits.Add(Picture("Portrait", row, catalog.GetSprite(PlayerCharacters.Ids[i]), new Vector2(-175, 0), new Vector2(68, 94)));
                names.Add(Label("PlayerName", row, "Jogador " + (i + 1), new Vector2(40, 0), new Vector2(340, 80), 28));
            }
            Button back = Button("FinishReturnButton", panel, "Voltar ao menu", new Vector2(0, -310), new Vector2(460, 80), "B9E0F5");
            Set(ui, "completionOverlay", overlay); Set(ui, "finishExitButton", back); SetArray(ui, "completionPortraits", portraits); SetArray(ui, "completionNames", names);
            overlay.SetActive(false);
        }

        private static void RegisterFlow()
        {
            LevelDefinition first = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/ScriptableObjects/Levels/Menu/memory.asset");
            Set(first, "sceneName", MenuSession.BoardGameplayScene);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(item => item.path == "Assets/Scenes/BoardGameplay.unity")) scenes.Add(new EditorBuildSettingsScene("Assets/Scenes/BoardGameplay.unity", true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static RectTransform Anchor(string name, Transform parent, Vector2 pixel)
        {
            RectTransform rect = Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = rect.anchorMax = new Vector2(pixel.x / 1672f, 1f - pixel.y / 940f);
            return rect;
        }
        private static GameObject Overlay(string name, Transform parent, out RectTransform panel, Vector2 size)
        {
            Image dim = Panel(name, parent, Vector2.zero, Vector2.zero, "102B49");
            dim.sprite = null; dim.type = Image.Type.Simple; dim.color = new Color32(16, 43, 73, 170); dim.raycastTarget = true;
            Stretch(dim.rectTransform);
            panel = Panel("Panel", dim.transform, Vector2.zero, size, "D9ECFA").rectTransform;
            return dim.gameObject;
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, string color)
        {
            Image image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = rounded; image.type = Image.Type.Sliced; image.color = Hex(color); image.raycastTarget = false; return image;
        }
        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false; return image;
        }
        private static TMP_Text Label(string name, Transform parent, string text, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.fontSharedMaterial = font.material; label.fontStyle = FontStyles.Normal;
            label.text = text; label.fontSize = label.fontSizeMax = fontSize; label.fontSizeMin = fontSize - 4; label.enableAutoSizing = true;
            label.color = Hex("24466C"); label.alignment = alignment; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Ellipsis; return label;
        }
        private static Button Button(string name, Transform parent, string text, Vector2 position, Vector2 size, string fill)
        {
            Image image = Panel(name, parent, position, size, fill); image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            ColorBlock colors = button.colors; colors.highlightedColor = new Color(.87f, .96f, 1f); colors.pressedColor = new Color(.72f, .87f, .96f); button.colors = colors;
            if (!string.IsNullOrEmpty(text)) Label("Label", button.transform, text, Vector2.zero, size - new Vector2(24, 8), 28);
            return button;
        }
        private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static RectTransform Find(Transform root, string name) => root.GetComponentsInChildren<RectTransform>(true).First(item => item.name == name);
        private static Sprite Sprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First();
        private static T Asset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset;
        }
        private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color color); return color; }
        internal static void Set(Object target, string field, Object value) { var s = new SerializedObject(target); s.FindProperty(field).objectReferenceValue = value; s.ApplyModifiedPropertiesWithoutUndo(); }
        private static void Set(Object target, string field, string value) { var s = new SerializedObject(target); s.FindProperty(field).stringValue = value; s.ApplyModifiedPropertiesWithoutUndo(); }
        private static void SetVector(Object target, string field, Vector2 value) { var s = new SerializedObject(target); s.FindProperty(field).vector2Value = value; s.ApplyModifiedPropertiesWithoutUndo(); }
        private static void SetFloat(Object target, string field, float value) { var s = new SerializedObject(target); s.FindProperty(field).floatValue = value; s.ApplyModifiedPropertiesWithoutUndo(); }
        private static void SetArray<T>(Object target, string field, IEnumerable<T> values) where T : Object
        {
            var array = values.ToArray(); var s = new SerializedObject(target); var property = s.FindProperty(field); property.arraySize = array.Length;
            for (int i = 0; i < array.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
            s.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
