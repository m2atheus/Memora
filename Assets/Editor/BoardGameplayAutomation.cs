using System;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Memora.Editor
{
    [InitializeOnLoad]
    public static class BoardGameplayAutomation
    {
        private const string Request = "Library/MemoraGameplay.request";
        static BoardGameplayAutomation()
        {
            EditorApplication.update += Update;
            TestRunnerApi.RegisterTestCallback(new Results());
        }
        private static void Update()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || !File.Exists(Request)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request = File.ReadAllText(Request).Trim(); File.Delete(Request);
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (request == "build") BoardGameplayBuilder.Build();
                    else if (request == "piece-layout") BoardPieceLayoutEditor.Apply();
                    else if (request == "setup-sprites")
                    {
                        GameSetupSpriteExporter.Export();
                        File.WriteAllText("Library/MemoraGameplay.status", "SUCCESS setup sprites exported to " + GameSetupSpriteExporter.Folder);
                    }
                    else if (request == "audio-export")
                    {
                        MemoraAudioExporter.Export();
                        File.WriteAllText("Library/MemoraGameplay.status", "SUCCESS audio exported to " + MemoraAudioExporter.EffectsFolder + " and " + MemoraAudioExporter.MusicFolder);
                    }
                    else if (request == "tests" || request == "piece-tests" || request.StartsWith("tests:", StringComparison.Ordinal))
                    {
                        // "tests:A,B" runs only those test classes (e.g. Memora.Tests.GameSetupRedesignTests).
                        string[] groups = null;
                        if (request.StartsWith("tests:", StringComparison.Ordinal))
                        {
                            groups = request.Substring(6).Split(',');
                            for (int i = 0; i < groups.Length; i++) groups[i] = "^" + System.Text.RegularExpressions.Regex.Escape(groups[i].Trim()) + "\\.";
                        }
                        File.WriteAllText("Library/MemoraGameplayTests.active", "running");
                        if (File.Exists("TestResults/Gameplay/test-progress.txt")) File.Delete("TestResults/Gameplay/test-progress.txt");
                        var runner = ScriptableObject.CreateInstance<TestRunnerApi>();
                        runner.Execute(new ExecutionSettings(new Filter
                        {
                            testMode = TestMode.EditMode, assemblyNames = new[] { "Memora.EditModeTests" },
                            testNames = request == "piece-tests" ? new[] { "Memora.Tests.BoardPieceLayoutTests" } : null,
                            groupNames = groups
                        }));
                    }
                    else throw new InvalidOperationException("Comando de gameplay desconhecido: " + request);
                }
                catch (Exception error) { File.WriteAllText("Library/MemoraGameplay.status", "ERROR " + error); UnityEngine.Debug.LogException(error); }
            };
        }

        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result)
            {
                if (!File.Exists("Library/MemoraGameplayTests.active") || result.HasChildren) return;
                Directory.CreateDirectory("TestResults/Gameplay");
                File.AppendAllText("TestResults/Gameplay/test-progress.txt", result.ResultState + " " + result.FullName + " " + result.Message + "\n");
            }
            public void RunFinished(ITestResultAdaptor result)
            {
                if (!File.Exists("Library/MemoraGameplayTests.active")) return;
                Directory.CreateDirectory("TestResults/Gameplay");
                TestRunnerApi.SaveResultToFile(result, "TestResults/Gameplay/results.xml");
                File.WriteAllText("Library/MemoraGameplayTests.status", result.ResultState + " passed=" + result.PassCount + " failed=" + result.FailCount + " skipped=" + result.SkipCount);
                File.Delete("Library/MemoraGameplayTests.active");
            }
        }
    }
}
