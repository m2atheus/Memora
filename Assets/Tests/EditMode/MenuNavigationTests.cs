using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Memora.Core;
using Memora.Models;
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
    public sealed class MenuNavigationTests
    {
        private string directory;
        private MenuSession session;

        [UnityTest]
        public IEnumerator RealScenesNavigateConfirmSaveRestoreAndExitSafely()
        {
            if (!File.Exists("Assets/Scenes/MainMenu.unity"))
                Assert.Ignore("Gere as cenas em Memora > Criar cenas do menu antes deste teste.");
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            foreach (MenuSession existing in Resources.FindObjectsOfTypeAll<MenuSession>())
                if (existing.gameObject.scene.IsValid()) Object.Destroy(existing.gameObject);
            yield return null;
            directory = Path.Combine(Path.GetTempPath(), "MemoraMenuTests-" + Guid.NewGuid().ToString("N"));
            SceneManager.sceneLoaded += InjectIsolatedSession;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScreen("MainMenu");
            Assert.That(Button("ContinueButton").interactable, Is.False);
            Button("NewGameButton").onClick.Invoke();
            yield return WaitForScreen("GameSetup");
            Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.Preparing));
            GameSetupView setup = Root().GetComponent<GameSetupView>();
            Button("PlayerCountOption_6").onClick.Invoke();
            Assert.That(setup.PlayerCount, Is.EqualTo(6));
            setup.SetPlayerCount(9);
            Assert.That(setup.PlayerCount, Is.EqualTo(6), "Never more than six.");
            Button("PlayerCountOption_1").onClick.Invoke();
            Assert.That(setup.PlayerCount, Is.EqualTo(1), "Solo matches are allowed.");
            setup.SetPlayerCount(0);
            Assert.That(setup.PlayerCount, Is.EqualTo(1), "Never fewer than one.");
            Button("PlayerCountOption_3").onClick.Invoke();
            TMP_InputField[] inputs = Root().GetComponentsInChildren<TMP_InputField>(true).OrderBy(input => input.name).ToArray();
            inputs[0].text = "Ana"; inputs[1].text = "Bia"; inputs[2].text = "Caio";
            Button("StartButton").onClick.Invoke();
            yield return WaitForScreen("BoardGameplay");
            Assert.That(session.Game.IsPlaying, Is.True);
            Assert.That(session.Game.Players.Players.Count, Is.EqualTo(3));
            SaveData original = session.Saves.Load().Data;
            Assert.That(original.players.Select(player => player.name), Is.EqualTo(new[] { "Ana", "Bia", "Caio" }));
            string bytes = File.ReadAllText(session.Saves.FilePath);
            Button("PauseButton").onClick.Invoke();
            Button("SaveExitButton").onClick.Invoke();
            yield return WaitForScreen("MainMenu");
            Assert.That(Button("ContinueButton").interactable, Is.True);
            Button("NewGameButton").onClick.Invoke();
            Assert.That(Confirmation().activeSelf, Is.True);
            Button("CancelButton").onClick.Invoke();
            Assert.That(File.ReadAllText(session.Saves.FilePath), Is.EqualTo(bytes));
            Button("NewGameButton").onClick.Invoke();
            Button("ConfirmButton").onClick.Invoke();
            yield return WaitForScreen("GameSetup");
            Button("BackButton").onClick.Invoke();
            yield return WaitForScreen("MainMenu");
            Assert.That(File.ReadAllText(session.Saves.FilePath), Is.EqualTo(bytes), "Back must keep the previous save.");
            Button("ExitButton").onClick.Invoke();
            Assert.That(Confirmation().activeSelf, Is.True);
            Button("CancelButton").onClick.Invoke();
            Button("ExitButton").onClick.Invoke();
            Button("ConfirmButton").onClick.Invoke();
            Assert.That(Application.isPlaying, Is.True, "Sair must not stop Play Mode in the Editor.");
            original.currentLevelId = "logic";
            original.checkpoint = "level-start";
            original.completedLevels = 1;
            original.cooperativeScore = 80;
            Assert.That(session.Saves.TrySave(original, true, out string error), Is.True, error);
            Button("ContinueButton").onClick.Invoke();
            yield return WaitForScreen("GameplayPrototype");
            Assert.That(session.Game.Levels.CurrentLevel.Id, Is.EqualTo("logic"));
            Assert.That(session.Game.Scores.Score, Is.EqualTo(80));
            Assert.That(session.Game.Players.Players[0].Id, Is.EqualTo(original.players[0].id));
            Assert.That(session.Game.Players.Players[2].DisplayName, Is.EqualTo("Caio"));
            Assert.That(Resources.FindObjectsOfTypeAll<MenuSession>().Count(item => item.gameObject.scene.IsValid()), Is.EqualTo(1));
            Button("ReturnToMenuButton").onClick.Invoke();
            yield return WaitForScreen("MainMenu");
            original.currentLevelId = "missing-level";
            original.completedLevels = 0;
            session.Saves.TrySave(original, true, out _);
            Assert.That(Button("ContinueButton").interactable, Is.False);
            Button("ContinueButton").onClick.Invoke();
            Assert.That(session.Game.StateMachine.CurrentState, Is.EqualTo(GameState.MainMenu));
            yield return new ExitPlayMode();
        }

        private void InjectIsolatedSession(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu" || session != null) return;
            MenuSceneEntry entry = scene.GetRootGameObjects().Select(root => root.GetComponent<MenuSceneEntry>()).First(item => item != null);
            var serialized = new SerializedObject(entry);
            var prefab = (MenuSession)serialized.FindProperty("sessionPrefab").objectReferenceValue;
            session = Object.Instantiate(prefab);
            session.ConfigurePersistence(new SaveManager(directory));
            session.BindScreen(entry);
            SceneManager.sceneLoaded -= InjectIsolatedSession;
        }

        private IEnumerator WaitForScreen(string name)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (SceneManager.GetActiveScene().name != name || session == null || session.Loader.IsLoading)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("A tela não abriu: " + name
                    + "; actual=" + SceneManager.GetActiveScene().name + "; state=" + session?.Game.StateMachine.CurrentState
                    + "; loading=" + session?.Loader.IsLoading + "; editorPaused=" + EditorApplication.isPaused);
                yield return null;
            }
            yield return null;
        }

        private static GameObject Root() => SceneManager.GetActiveScene().GetRootGameObjects().First(root => root.GetComponent<MenuSceneEntry>() != null);
        private static Button Button(string name) => Root().GetComponentsInChildren<Button>(true).First(button => button.name == name);
        private static GameObject Confirmation() => Root().GetComponentsInChildren<Transform>(true).First(item => item.name == "ConfirmationPanel").gameObject;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            SceneManager.sceneLoaded -= InjectIsolatedSession;
            if (Application.isPlaying) yield return new ExitPlayMode();
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory)) Directory.Delete(directory, true);
            session = null;
        }
    }
}
