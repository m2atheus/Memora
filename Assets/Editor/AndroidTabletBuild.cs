using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Memora.Editor
{
    /// <summary>Local, sideloadable tablet APK. No upload, store publishing or runtime components.</summary>
    [InitializeOnLoad]
    public static class AndroidTabletBuild
    {
        private const string Request = "Library/MemoraAndroid.request";
        private const string Status = "Library/MemoraAndroid.status";
        private const string Output = "Builds/Android/Memora-tablet.apk";
        private static bool busy;
        static AndroidTabletBuild() => EditorApplication.update += ProcessRequest;

        [MenuItem("Memora/Build/APK para tablet Android")]
        public static void QueueBuild() => File.WriteAllText(Request, "configure");

        // Used with -buildTarget Android -executeMethod on an isolated copy of the project.
        public static void BuildFromCommandLine()
        {
            try
            {
                Configure();
                Build();
                EditorApplication.Exit(File.Exists(Output) && File.ReadAllText(Status).StartsWith("Succeeded") ? 0 : 1);
            }
            catch (Exception error)
            {
                File.WriteAllText(Status, "ERROR " + error.Message);
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void ProcessRequest()
        {
            if (busy || AssetDatabase.IsAssetImportWorkerProcess() || !File.Exists(Request)
                || EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                return;
            }
            busy = true;
            EditorApplication.delayCall += () =>
            {
                try
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                        if (SceneManager.GetSceneAt(i).isDirty)
                            throw new InvalidOperationException("Salve as alterações da cena aberta antes de compilar o APK.");
                    if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                        throw new InvalidOperationException("Android Build Support indisponível. Instale o módulo e reinicie este Editor.");

                    string stage = File.ReadAllText(Request).Trim();
                    if (stage == "configure")
                    {
                        Configure();
                        File.WriteAllText(Request, "build"); // Survives the domain reload caused by switching platforms.
                        File.WriteAllText(Status, "PREPARING Android asset import and compilation");
                        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                        {
                            if (!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Android, BuildTarget.Android))
                                throw new InvalidOperationException("Não foi possível ativar a plataforma Android.");
                            return;
                        }
                    }
                    if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return;
                    File.Delete(Request);
                    Build();
                }
                catch (Exception error)
                {
                    if (File.Exists(Request)) File.Delete(Request);
                    File.WriteAllText(Status, "ERROR " + error.Message);
                    Debug.LogException(error);
                }
                finally { busy = false; }
            };
        }

        private static void Configure()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.memora.memoriaemequipe");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            AssetDatabase.SaveAssets();
        }

        private static void Build()
        {
            Directory.CreateDirectory("Builds/Android");
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0 || scenes.Any(scene => !File.Exists(scene)))
                throw new InvalidOperationException("Confira as cenas habilitadas no Build Settings.");
            File.WriteAllText(Status, "BUILDING " + Output);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = Output, target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.CompressWithLz4
            });
            string summary = report.summary.result + " | errors=" + report.summary.totalErrors
                + " | warnings=" + report.summary.totalWarnings + " | bytes=" + report.summary.totalSize
                + " | duration=" + report.summary.totalTime + "\n" + Path.GetFullPath(Output);
            File.WriteAllText("Builds/Android/build-report.txt", summary + "\nScenes:\n" + string.Join("\n", scenes));
            File.WriteAllText("Builds/Android/build-messages.txt", string.Join("\n", report.steps.SelectMany(step => step.messages)
                .Where(message => message.type == LogType.Error || message.type == LogType.Warning || message.type == LogType.Exception)
                .Select(message => message.type + ": " + message.content)));
            File.WriteAllText(Status, summary);
            if (report.summary.result != BuildResult.Succeeded) Debug.LogError("Falha ao gerar APK: " + summary);
        }
    }
}
