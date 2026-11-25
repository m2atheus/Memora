using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Memora.Controllers;
using Memora.Core;
using Memora.Gameplay;
using Memora.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Tests
{
    /// <summary>
    /// Measurement probe (not a pass/fail check of speed): plays the real scenes in the Editor and records, frame by
    /// frame, the time spent in Unity's own profiler markers (canvas rebuilds, scripts), the number of GC allocations
    /// and the card textures loaded by the board, then writes them to TestResults/Gameplay/performance-*.json.
    /// Editor numbers include the Editor's own work: they are only meant to compare two runs on the same machine.
    /// Run it explicitly (test filter "Memora.Tests.PerformanceProbeTests"); the label comes from the
    /// MEMORA_PROBE_LABEL environment variable or the file Library/MemoraProbe.label (default "run").
    /// </summary>
    [Explicit("Sonda de medição: rode sob demanda.")]
    public sealed class PerformanceProbeTests
    {
        private const int Frames = 300;
        private static readonly string[] Markers =
        {
            "Canvas.BuildBatch", "Canvas.SendWillRenderCanvases", "PostLateUpdate.PlayerUpdateCanvases",
            "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "GC.Alloc"
        };
        private string directory;
        private MenuSession session;

        [UnityTest, Timeout(300000)]
        public IEnumerator MeasureMenuAndChallenge()
        {
            string label = Environment.GetEnvironmentVariable("MEMORA_PROBE_LABEL");
            if (string.IsNullOrEmpty(label) && File.Exists("Library/MemoraProbe.label")) label = File.ReadAllText("Library/MemoraProbe.label").Trim();
            if (string.IsNullOrEmpty(label)) label = "run";
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            foreach (MenuSession existing in Resources.FindObjectsOfTypeAll<MenuSession>())
                if (existing.gameObject.scene.IsValid()) Object.Destroy(existing.gameObject);
            yield return null;
            directory = Path.Combine(Path.GetTempPath(), "MemoraProbe-" + Guid.NewGuid().ToString("N"));
            var report = new StringBuilder("{\n  \"label\": \"" + label + "\",\n  \"unity\": \"" + Application.unityVersion + "\",\n");
            report.Append("  \"screen\": \"" + Screen.width + "x" + Screen.height + "\",\n");

            // Baseline: an empty scene (only a camera). What it shows is the Editor's and the engine's own cost.
            Scene empty = SceneManager.CreateScene("ProbeEmpty");
            SceneManager.SetActiveScene(empty);
            foreach (Scene other in Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s != empty).ToArray())
                yield return SceneManager.UnloadSceneAsync(other);
            new GameObject("ProbeCamera").AddComponent<Camera>();
            yield return new WaitForSecondsRealtime(1f);
            var baseline = new Dictionary<string, List<double>>();
            yield return Sample(baseline);
            report.Append(Section("emptyScene", baseline)).Append(",\n");

            SceneManager.sceneLoaded += InjectSession;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScene("MainMenu");
            yield return new WaitForSecondsRealtime(2f);
            var menu = new Dictionary<string, List<double>>();
            yield return Sample(menu);
            report.Append(Section("menu", menu)).Append(",\n");

            Button("NewGameButton").onClick.Invoke();
            yield return WaitForScene("GameSetup");
            Button("PlayerCountOption_4").onClick.Invoke();
            Button("DifficultyOption_Hard").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.6f);
            Button("StartButton").onClick.Invoke();
            yield return WaitForScene("BoardGameplay");
            var controller = Object.FindAnyObjectByType<BoardGameplayController>();
            MemoryChallenge challenge = controller.Challenge;
            yield return Until(() => controller.UI.ChallengeVisible && !controller.IsTransitioning && !challenge.IsResolving, 20f);
            // One pair found: its glow keeps animating while the rest of the grid waits, as in real play.
            int[] pair = challenge.Session.Cards.Select((card, index) => new { card, index }).GroupBy(item => item.card.Data.AssociationId)
                .First().Select(item => item.index).ToArray();
            challenge.TrySelect(challenge.SlotOf(pair[0]));
            yield return Until(() => !challenge.IsResolving, 5f);
            challenge.TrySelect(challenge.SlotOf(pair[1]));
            yield return Until(() => !challenge.IsResolving, 5f);
            yield return new WaitForSecondsRealtime(1f);
            var board = new Dictionary<string, List<double>>();
            yield return Sample(board);
            report.Append(Section("challenge", board)).Append(",\n");
            report.Append(Textures()).Append("\n}\n");

            Directory.CreateDirectory("TestResults/Gameplay");
            File.WriteAllText("TestResults/Gameplay/performance-" + label + ".json", report.ToString());
            yield return new ExitPlayMode();
        }

        /// <summary>Per-frame values of every marker (ms, or count for GC.Alloc) and the frame time.</summary>
        private static IEnumerator Sample(Dictionary<string, List<double>> values)
        {
            var recorders = Markers.Select(Recorder.Get).ToArray();
            foreach (Recorder recorder in recorders) recorder.enabled = true;
            yield return null;
            yield return null;
            values["frameMs"] = new List<double>();
            foreach (string marker in Markers) values[marker] = new List<double>();
            for (int frame = 0; frame < Frames; frame++)
            {
                yield return null;
                values["frameMs"].Add(Time.unscaledDeltaTime * 1000.0);
                for (int i = 0; i < Markers.Length; i++)
                {
                    if (!recorders[i].isValid) continue;
                    values[Markers[i]].Add(Markers[i] == "GC.Alloc" ? recorders[i].sampleBlockCount : recorders[i].elapsedNanoseconds / 1e6);
                }
            }
            foreach (Recorder recorder in recorders) recorder.enabled = false;
        }

        private static string Section(string name, Dictionary<string, List<double>> values)
        {
            var parts = new List<string>();
            foreach (var pair in values)
            {
                if (pair.Value.Count == 0) { parts.Add("    \"" + pair.Key + "\": null"); continue; }
                List<double> sorted = pair.Value.OrderBy(v => v).ToList();
                double p95 = sorted[(int)Math.Min(sorted.Count - 1, Math.Floor(sorted.Count * .95))];
                parts.Add(string.Format(CultureInfo.InvariantCulture, "    \"{0}\": {{ \"mean\": {1:0.0000}, \"median\": {2:0.0000}, \"p95\": {3:0.0000}, \"max\": {4:0.0000} }}",
                    pair.Key, pair.Value.Average(), sorted[sorted.Count / 2], p95, sorted[sorted.Count - 1]));
            }
            return "  \"" + name + "\": {\n" + string.Join(",\n", parts) + "\n  }";
        }

        /// <summary>Card textures loaded right now (path under Art/Gameplay/Cards) and their runtime size.</summary>
        private static string Textures()
        {
            long cards = 0, all = 0;
            int cardCount = 0, allCount = 0;
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                string path = AssetDatabase.GetAssetPath(texture);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)) continue;
                long size = Profiler.GetRuntimeMemorySizeLong(texture);
                all += size; allCount++;
                if (path.StartsWith("Assets/Art/Gameplay/Cards/", StringComparison.Ordinal)) { cards += size; cardCount++; }
            }
            return string.Format(CultureInfo.InvariantCulture,
                "  \"textures\": {{ \"projectTextures\": {0}, \"projectMB\": {1:0.0}, \"cardTextures\": {2}, \"cardMB\": {3:0.0}, \"monoUsedMB\": {4:0.0} }}",
                allCount, all / 1048576.0, cardCount, cards / 1048576.0, Profiler.GetMonoUsedSizeLong() / 1048576.0);
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Tempo esgotado.");
                yield return null;
            }
        }

        private static Button Button(string name)
        {
            Scene scene = SceneManager.GetActiveScene();
            return Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(button => button.gameObject.scene == scene && button.name == name);
        }

        private IEnumerator WaitForScene(string scene)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != scene || session == null || session.Loader.IsLoading)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("A tela não abriu: " + scene);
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
