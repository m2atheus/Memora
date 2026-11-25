using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Memora.Core;
using Memora.Editor;
using Memora.Gameplay;
using Memora.Multiplayer;
using Memora.UI;
using Memora.Views;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Tests
{
    /// <summary>
    /// The illustrated "Preparar partida" in the real scenes: six count buttons, exactly one card per player (1 to 6)
    /// in the agreed arrangement (centred rows, no overlaps, nothing outside its section), names and pieces kept when
    /// the count changes, card colours following the piece, the three difficulties, "Iniciar partida" sending only the
    /// active players, and "Voltar". Renders the screen for every count (TestResults/Gameplay/Previews).
    /// </summary>
    public sealed class GameSetupRedesignTests
    {
        private string directory;
        private MenuSession session;
        private static readonly Vector2Int[] Resolutions = { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) };

        [UnityTest]
        public IEnumerator SetupScreenFollowsTheApprovedLayoutForEveryCount()
        {
            if (!File.Exists("Assets/Scenes/GameSetup.unity")) Assert.Ignore("Gere as cenas do menu antes deste teste.");
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            foreach (MenuSession existing in Resources.FindObjectsOfTypeAll<MenuSession>())
                if (existing.gameObject.scene.IsValid()) Object.Destroy(existing.gameObject);
            yield return null;
            directory = Path.Combine(Path.GetTempPath(), "MemoraSetupTests-" + Guid.NewGuid().ToString("N"));
            SceneManager.sceneLoaded += InjectSession;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScene("MainMenu");
            Button("NewGameButton").onClick.Invoke();
            yield return WaitForScene("GameSetup");
            yield return new WaitForSecondsRealtime(.9f); // opening: panel and cards

            GameSetupView view = Root().GetComponent<GameSetupView>();
            PlayerSelectionUI selection = Root().GetComponent<PlayerSelectionUI>();
            Assert.That(view.PlayerCountOptionCount, Is.EqualTo(6), "Six count buttons, 1 to 6.");
            Assert.That(Button("FewerPlayersButton").gameObject.activeInHierarchy || Button("MorePlayersButton").gameObject.activeInHierarchy, Is.False,
                "The old -/+ counter is not shown.");
            Assert.That(Text("Heading").text, Is.EqualTo("Preparar partida"));
            Assert.That(Text("Description").text, Is.EqualTo("Configure a partida e escolha os personagens."));

            // ---- 1 to 6 players: one card each, the agreed arrangement, renders at every resolution. ----
            for (int count = 1; count <= PlayerManager.MaximumPlayers; count++)
            {
                Button("PlayerCountOption_" + count).onClick.Invoke();
                yield return new WaitForSecondsRealtime(.6f);
                Assert.That(view.PlayerCount, Is.EqualTo(count));
                Assert.That(view.PlayerCountMessage, Is.EqualTo(count == 1 ? "Você vai jogar sozinho." : count + " jogadores no mesmo dispositivo."));
                Assert.That(view.VisiblePlayerCards, Is.EqualTo(count), "Only the cards of the players that play.");
                Assert.That(Inputs().Count(input => input.transform.parent.gameObject.activeInHierarchy), Is.EqualTo(count));
                AssertSelectedCount(count);
                AssertCards(count);
                AssertPanelInside();
                foreach (Vector2Int size in Resolutions)
                    if (size.x == 1920 || count == 1 || count == 4 || count == 6)
                        BoardGameplayPreview.CaptureCurrent("setup-redesign-" + count + "p", size.x, size.y);
            }

            // ---- Names and pieces are kept when the count changes; removed players come back as they were. ----
            Button("PlayerCountOption_4").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.5f);
            string[] names = { "Ana", "João", "Lia", "Caio" };
            TMP_InputField[] inputs = Inputs();
            for (int i = 0; i < 4; i++) inputs[i].text = names[i];
            Button("ChoosePiece4").onClick.Invoke();
            Assert.That(selection.IsPickerOpen, Is.True);
            Assert.That(selection.Choose("orange"), Is.True);
            string[] four = selection.ReadSelections().ToArray();
            Button("PlayerCountOption_5").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(view.ReadNames().Take(4), Is.EqualTo(names), "Going from 4 to 5 keeps the four names.");
            Assert.That(selection.ReadSelections().Take(4), Is.EqualTo(four), "And their pieces; only the fifth is added.");
            Assert.That(selection.ReadSelections().Distinct().Count(), Is.EqualTo(5), "Pieces stay exclusive.");
            Button("PlayerCountOption_2").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(view.ReadNames(), Is.EqualTo(names.Take(2)), "Only the active players are read.");
            Assert.That(selection.ReadSelections().Count, Is.EqualTo(2));
            Assert.That(selection.Selection.OwnerOf(four[3]), Is.EqualTo(-1), "A removed player's piece is free again.");
            Button("PlayerCountOption_4").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(view.ReadNames(), Is.EqualTo(names), "Players added back get their names again.");
            Assert.That(selection.ReadSelections(), Is.EqualTo(four), "And their pieces, still free.");

            // ---- Changing a piece recolours its card. ----
            string free = PlayerCharacters.Ids.First(id => selection.Selection.OwnerOf(id) < 0);
            Button("ChoosePiece1").onClick.Invoke();
            Assert.That(selection.Choose(free), Is.True);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(ColorDistance(view.PlayerCardColor(0), PlayerCharacters.Color(free)), Is.LessThan(.01f), "Card 1 takes the colour of its new piece.");
            Image border = Find("PlayerRow1").Find("CardArt/Border").GetComponent<Image>();
            Assert.That(ColorDistance(border.color, Color.Lerp(PlayerCharacters.Color(free), Color.white, .08f)), Is.LessThan(.02f), "Its border shows it.");
            Assert.That(inputs[0].text, Is.EqualTo("Ana"), "The name is kept.");
            for (int i = 0; i < 4; i++)
                Assert.That(ColorDistance(view.PlayerCardColor(i), PlayerCharacters.Color(selection.ReadSelections()[i])), Is.LessThan(.01f), "Card " + (i + 1) + " matches its piece.");
            BoardGameplayPreview.CaptureCurrent("setup-redesign-swapped");

            // ---- Difficulty: each card can be chosen; only the chosen one shows the check. ----
            foreach (GameDifficulty value in GameDifficulties.Selectable)
            {
                Button("DifficultyOption_" + value).onClick.Invoke();
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(view.Difficulty, Is.EqualTo(value));
                foreach (GameDifficulty other in GameDifficulties.Selectable)
                    Assert.That(Find("DifficultyOption_" + other).Find("Visual/Check").gameObject.activeSelf, Is.EqualTo(other == value), other + " check");
                AssertDifficultyCards();
            }
            Button("DifficultyOption_Easy").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.4f);
            BoardGameplayPreview.CaptureCurrent("setup-redesign-easy");

            // ---- "Iniciar partida": only the active players, their names, pieces and the difficulty reach the match. ----
            Button("PlayerCountOption_3").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.5f);
            string[] chosen = selection.ReadSelections().ToArray();
            Button("StartButton").onClick.Invoke();
            yield return WaitForScene("BoardGameplay");
            Assert.That(session.Game.Players.Players.Select(p => p.DisplayName), Is.EqualTo(names.Take(3)));
            Assert.That(session.Game.Players.Players.Select(p => p.CharacterId), Is.EqualTo(chosen));
            Assert.That(session.Game.Difficulty, Is.EqualTo(GameDifficulty.Easy));

            // ---- "Voltar" goes back to the menu (save untouched). ----
            Button("PauseButton").onClick.Invoke();
            Button("SaveExitButton").onClick.Invoke();
            yield return WaitForScene("MainMenu");
            string bytes = File.ReadAllText(session.Saves.FilePath);
            Button("NewGameButton").onClick.Invoke();
            Button("ConfirmButton").onClick.Invoke();
            yield return WaitForScene("GameSetup");
            Button("BackButton").onClick.Invoke();
            yield return WaitForScene("MainMenu");
            Assert.That(File.ReadAllText(session.Saves.FilePath), Is.EqualTo(bytes), "Voltar keeps the previous save.");
            yield return new ExitPlayMode();
        }

        [Test]
        public void CardLayoutCentresRowsAndNeverOverlaps()
        {
            var area = new Vector2(940f, 586f);
            var positions = new List<Vector2>();
            for (int count = 1; count <= 6; count++)
            {
                GameSetupView.CardLayout(count, area, positions, out float scale);
                Assert.That(positions.Count, Is.EqualTo(count));
                int rows = positions.Select(p => Mathf.Round(p.y)).Distinct().Count();
                Assert.That(rows, Is.EqualTo(count <= 3 ? 1 : 2), count + " players: rows");
                foreach (float y in positions.Select(p => Mathf.Round(p.y)).Distinct())
                    Assert.That(Mathf.Abs(positions.Where(p => Mathf.Round(p.y) == y).Average(p => p.x)), Is.LessThan(.5f), count + " players: each row is centred");
                if (count == 5) Assert.That(positions.Count(p => p.y > 0f), Is.EqualTo(3), "5 players: three on top, two below.");
                if (count == 4) Assert.That(positions.Count(p => p.y > 0f), Is.EqualTo(2), "4 players: two by two.");
                float cap = count == 1 ? 1.42f : count == 2 ? 1.22f : 1f;
                Assert.That(scale, Is.LessThanOrEqualTo(cap + 1e-4f), "Never blown up.");
                var size = new Vector2(293f, 276f) * scale;
                for (int i = 0; i < count; i++)
                {
                    Assert.That(Mathf.Abs(positions[i].x) + size.x * .5f, Is.LessThanOrEqualTo(area.x * .5f + .5f), "Inside horizontally");
                    Assert.That(Mathf.Abs(positions[i].y) + size.y * .5f, Is.LessThanOrEqualTo(area.y * .5f + 12f), "Inside vertically");
                    for (int j = i + 1; j < count; j++)
                        Assert.That(new Rect(positions[i] - size * .5f, size).Overlaps(new Rect(positions[j] - size * .5f, size)), Is.False, count + " players: cards overlap");
                }
            }
        }

        [Test]
        public void ReAddedSlotsGetTheirPreferredPieceWhenFree()
        {
            var selection = new PieceSelection();
            selection.SetPlayerCount(2);
            string[] wishes = { "red", "blue", "orange", "green", "purple", "yellow" };
            selection.SetPlayerCount(6, slot => wishes[slot]);
            Assert.That(selection.Selected.Skip(2), Is.EqualTo(wishes.Skip(2)), "Free wishes are honoured.");
            Assert.That(selection.Selected.Distinct().Count(), Is.EqualTo(6), "Never shared.");
            var other = new PieceSelection();
            other.SetPlayerCount(2);
            other.SetPlayerCount(4, slot => slot == 2 ? "blue" : slot == 3 ? "green" : null);
            Assert.That(other.Selected[3], Is.EqualTo("green"), "A later slot's wish is not taken by an earlier fallback.");
            Assert.That(other.Selected.Distinct().Count(), Is.EqualTo(4));
        }

        // =====================================================================================================
        // Assertions
        // =====================================================================================================

        private static void AssertSelectedCount(int count)
        {
            for (int n = 1; n <= 6; n++)
            {
                CanvasGroup selected = Find("PlayerCountOption_" + n).Find("Visual/Selected").GetComponent<CanvasGroup>();
                Assert.That(selected.alpha, Is.EqualTo(n == count ? 1f : 0f).Within(.01f), "Only button " + count + " is highlighted (" + n + ").");
            }
        }

        /// <summary>Cards inside "Nomes e personagens", rows centred, no overlaps, field and swap button apart, piece inside.</summary>
        private static void AssertCards(int count)
        {
            Canvas.ForceUpdateCanvases();
            Rect area = ScreenRect(Find("PlayerCards"));
            Rect section = ScreenRect(Find("MembersColumn"));
            var cards = Enumerable.Range(1, count).Select(i => Find("PlayerRow" + i)).ToArray();
            var rects = cards.Select(ScreenRect).ToArray();
            for (int i = 0; i < count; i++)
            {
                Rect pill = ScreenRect((RectTransform)cards[i].Find("TitlePill"));
                Assert.That(Contains(section, rects[i]) && Contains(section, pill), Is.True, "Card " + (i + 1) + " stays inside its section.");
                for (int j = i + 1; j < count; j++) Assert.That(rects[i].Overlaps(rects[j]), Is.False, "Cards " + (i + 1) + " and " + (j + 1) + " overlap.");
                Rect field = ScreenRect((RectTransform)cards[i].Find("PlayerName" + (i + 1)));
                Rect swap = ScreenRect((RectTransform)cards[i].Find("ChoosePiece" + (i + 1)));
                TMP_InputField input = cards[i].GetComponentInChildren<TMP_InputField>(true);
                Rect viewport = ScreenRect(input.textViewport);
                Assert.That(viewport.xMax, Is.LessThanOrEqualTo(swap.xMin + .5f), "The name never runs under the swap button.");
                Assert.That(Contains(rects[i], field) && Contains(rects[i], swap), Is.True, "Field and button inside card " + (i + 1));
                Image piece = cards[i].Find("Portrait").GetComponent<Image>();
                Assert.That(piece.preserveAspect, Is.True, "The piece keeps its proportions.");
                Assert.That(Contains(rects[i], ScreenRect(piece.rectTransform)), Is.True, "The piece stays in its card.");
                Assert.That(Mathf.Abs(rects[i].width - rects[0].width), Is.LessThan(.5f), "All cards share one size.");
            }
            foreach (float y in rects.Select(r => Mathf.Round(r.center.y)).Distinct())
            {
                var row = rects.Where(r => Mathf.Abs(r.center.y - y) < 1f).ToArray();
                float middle = (row.Min(r => r.xMin) + row.Max(r => r.xMax)) * .5f;
                Assert.That(Mathf.Abs(middle - area.center.x), Is.LessThan(1.5f), count + " players: each row is centred.");
            }
            int rows = rects.Select(r => Mathf.Round(r.center.y)).Distinct().Count();
            Assert.That(rows, Is.EqualTo(count <= 3 ? 1 : 2), count + " players: rows");
            if (count >= 2) Assert.That(rects[0].width, Is.LessThanOrEqualTo(area.width * .5f), "Few cards are not stretched across the area.");
        }

        private static void AssertDifficultyCards()
        {
            Canvas.ForceUpdateCanvases();
            Rect section = ScreenRect(Find("DifficultyColumn"));
            Rect previous = default;
            foreach (GameDifficulty value in GameDifficulties.Selectable)
            {
                Rect card = ScreenRect(Find("DifficultyOption_" + value));
                Assert.That(Contains(section, card), Is.True, value + " stays inside Dificuldade.");
                if (previous != default) Assert.That(card.Overlaps(previous), Is.False, "Difficulty cards never overlap.");
                previous = card;
                foreach (TMP_Text label in Find("DifficultyOption_" + value).GetComponentsInChildren<TMP_Text>())
                {
                    label.ForceMeshUpdate();
                    Assert.That(label.textInfo.lineCount, Is.EqualTo(1), label.text + " stays on one line.");
                    Bounds bounds = label.textBounds;
                    Vector3 min = label.transform.TransformPoint(bounds.min), max = label.transform.TransformPoint(bounds.max);
                    Assert.That(min.x >= card.xMin && max.x <= card.xMax, Is.True, label.text + " fits its card.");
                    Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(16f), label.text + " keeps a readable size.");
                }
            }
        }

        private static void AssertPanelInside()
        {
            Canvas.ForceUpdateCanvases();
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            foreach (string name in new[] { "SetupPanel", "TitleRibbon", "StartButton", "BackButton" })
                Assert.That(Contains(screen, ScreenRect(Find(name))), Is.True, name + " fits the screen.");
            foreach (string name in new[] { "Heading", "Description" })
            {
                TMP_Text text = Text(name);
                text.ForceMeshUpdate();
                Assert.That(text.textInfo.lineCount, Is.EqualTo(1), name + " on one line.");
                Assert.That(text.isTextOverflowing, Is.False, name + " is not cut.");
            }
        }

        // =====================================================================================================
        // Helpers
        // =====================================================================================================

        private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - .5f && inner.xMax <= outer.xMax + .5f && inner.yMin >= outer.yMin - .5f && inner.yMax <= outer.yMax + .5f;
        private static float ColorDistance(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
        private static TMP_InputField[] Inputs() => Root().GetComponentsInChildren<TMP_InputField>(true).OrderBy(item => item.name).ToArray();
        private static RectTransform Find(string name) => Root().GetComponentsInChildren<RectTransform>(true).First(item => item.name == name);
        private static TMP_Text Text(string name) => Find(name).GetComponent<TMP_Text>();
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
        private static GameObject Root() => SceneManager.GetActiveScene().GetRootGameObjects().First(root => root.GetComponent<MenuSceneEntry>() != null);
        private static Button Button(string name) => Root().GetComponentsInChildren<Button>(true).First(button => button.name == name);

        private IEnumerator WaitForScene(string scene)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != scene || session == null || session.Loader.IsLoading)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("A tela não abriu: " + scene + "; atual=" + SceneManager.GetActiveScene().name);
                yield return null;
            }
            yield return null;
        }

        private void InjectSession(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu" || session != null) return;
            MenuSceneEntry entry = scene.GetRootGameObjects().Select(root => root.GetComponent<MenuSceneEntry>()).First(item => item != null);
            var serialized = new SerializedObject(entry);
            session = Object.Instantiate((MenuSession)serialized.FindProperty("sessionPrefab").objectReferenceValue);
            session.ConfigurePersistence(new SaveManager(directory));
            session.BindScreen(entry);
            SceneManager.sceneLoaded -= InjectSession;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            SceneManager.sceneLoaded -= InjectSession;
            if (Application.isPlaying) yield return new ExitPlayMode();
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory)) Directory.Delete(directory, true);
            session = null;
        }
    }
}
