using System.IO;
using Memora.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Memora.Tests
{
    public sealed class MenuAssetTests
    {
        [TestCase("MainMenu")]
        [TestCase("GameSetup")]
        [TestCase("GameplayPrototype")]
        [TestCase("BoardGameplay")]
        public void SavedSceneHasLinkedUiAndRenderableSymbols(string sceneName)
        {
            string path = "Assets/Scenes/" + sceneName + ".unity";
            if (!File.Exists(path)) Assert.Ignore("Gere as cenas do menu antes de validar os assets.");
            Scene scene = SceneManager.GetSceneByPath(path);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                bool foundEntry = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                        Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject), Is.Zero, child.name);
                    if (root.TryGetComponent(out MenuSceneEntry entry))
                    {
                        foundEntry = true;
                        Assert.That(entry.Screen, Is.Not.Null);
                        var serialized = new SerializedObject(entry);
                        Assert.That(serialized.FindProperty("sessionPrefab").objectReferenceValue, Is.Not.Null);
                    }
                    foreach (MenuSymbol symbol in root.GetComponentsInChildren<MenuSymbol>(true))
                        Assert.That(symbol.GetComponent<CanvasRenderer>(), Is.Not.Null, symbol.name);
                    foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        Assert.That(label.font, Is.Not.Null, label.name);
                        Assert.That(label.font.material.shader, Is.Not.Null, label.name);
                    }
                    foreach (Button button in root.GetComponentsInChildren<Button>(true))
                        Assert.That(button.targetGraphic, Is.Not.Null, button.name);
                }
                Assert.That(foundEntry, Is.True);
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
