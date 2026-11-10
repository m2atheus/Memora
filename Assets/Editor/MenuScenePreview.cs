using System;
using System.IO;
using System.Linq;
using Memora.UI;
using Memora.Views;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Editor
{
    /// <summary>Exports a real offscreen Unity rendering without running the game or touching saves.</summary>
    public static class MenuScenePreview
    {
        [MenuItem("Memora/Exportar prévias do menu")]
        public static void CaptureAll() => CaptureScenes(false);

        public static void CaptureMainMenu() => CaptureScenes(true);

        public static void CaptureSetupLayouts() => CaptureScenes(false, true);

        private static void CaptureScenes(bool mainMenuOnly, bool setupOnly = false)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("A prévia precisa de um dispositivo gráfico; execute sem -nographics.");
            if (mainMenuOnly || setupOnly)
            {
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                        throw new InvalidOperationException("A prévia isolada requer cenas sem alterações pendentes.");
            }
            else if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previous = EditorSceneManager.GetSceneManagerSetup();
            bool previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            string output = Path.GetFullPath("TestResults/Menu");
            Directory.CreateDirectory(output);
            try
            {
                if (setupOnly)
                {
                    File.WriteAllText(Path.Combine(output, "GameSetup-layout-validation.csv"), "Resolution,Players,PanelHeight,VisibleFields,NamesPreserved,CounterLimits,Bounds\n");
                    foreach (Vector2Int resolution in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(1024, 768) })
                        for (int count = 2; count <= 6; count++)
                            Capture("GameSetup", resolution.x, resolution.y, output, "Players" + count);
                    return;
                }
                Capture("MainMenu", 1920, 1080, output);
                Capture("MainMenu", 1024, 768, output);
                Capture("MainMenu", 1396, 612, output);
                Capture("MainMenu", 1141, 565, output);
                if (!mainMenuOnly)
                {
                    Capture("GameSetup", 1920, 1080, output);
                    Capture("GameSetup", 1199, 550, output);
                    Capture("GameplayPrototype", 1920, 1080, output);
                    Capture("GameplayPrototype", 1014, 594, output);
                    Capture("GameplayPrototype", 1024, 768, output, "SixPlayerTeam");
                    Capture("GameplayPrototype", 1014, 594, output, "SixPlayerTeam");
                    Capture("MainMenu", 1024, 768, output, "Confirmation");
                    Capture("MainMenu", 637, 387, output, "Confirmation");
                    Capture("GameSetup", 1024, 768, output, "SixPlayers");
                    Capture("GameSetup", 1199, 550, output, "SixPlayers");
                }
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
                if (previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
            Debug.Log("MEMORA: prévias renderizadas em " + output);
        }

        private static void Capture(string sceneName, int width, int height, string output, string variant = null)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity");
            GameObject root = scene.GetRootGameObjects().First(item => item.GetComponent<MenuSceneEntry>() != null);
            if (variant == "Confirmation")
                root.GetComponent<MainMenuView>().ShowConfirmation("Começar de novo?", "Já existe uma partida salva. Ao iniciar a nova equipe, ela será substituída.", "Novo jogo");
            int setupCount = sceneName == "GameSetup" ? (variant == "SixPlayers" ? 6
                : variant != null && variant.StartsWith("Players", StringComparison.Ordinal) ? int.Parse(variant.Substring(7)) : 2) : 0;
            if (setupCount > 0)
            {
                GameSetupLayoutEditor.PreparePreview(root, setupCount);
            }
            if (variant == "SixPlayerTeam")
                root.GetComponentsInChildren<TMP_Text>(true).First(item => item.name == "Players").text =
                    "1. Ana Clara de Oliveira\n2. João Pedro Fernandes\n3. Maria Eduarda Santos\n4. Gabriel Rodrigues\n5. Luísa Vitória Almeida\n6. Rafael Henrique Souza";
            Canvas canvas = root.GetComponentInChildren<Canvas>();
            Camera camera = root.GetComponentInChildren<Camera>();
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            camera.targetTexture = texture;
            camera.aspect = (float)width / height;
            camera.allowHDR = false;
            if (camera.GetComponent<UniversalAdditionalCameraData>() == null)
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            Vector2 reference = scaler.referenceResolution;
            canvas.scaleFactor = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(width / reference.x, 2f),
                Mathf.Log(height / reference.y, 2f), scaler.matchWidthOrHeight));
            Canvas.ForceUpdateCanvases();
            foreach (MenuLayoutFitter fitter in root.GetComponentsInChildren<MenuLayoutFitter>()) fitter.Refresh();
            foreach (LayoutGroup layout in root.GetComponentsInChildren<LayoutGroup>())
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)layout.transform);
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>()) label.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            if (setupCount > 0)
            {
                GameSetupLayoutEditor.Rebuild(root);
                string validation = GameSetupLayoutEditor.ValidatePreview(root, setupCount, width, height);
                File.AppendAllText(Path.Combine(output, "GameSetup-layout-validation.csv"), validation + "\n");
            }
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(output, sceneName + (variant == null ? "" : "-" + variant) + "-" + width + "x" + height + ".png"), image.EncodeToPNG());
            RenderTexture.active = old;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            texture.Release();
            Object.DestroyImmediate(texture);
            // Preview changes are deliberately discarded when the next scene is opened.
        }
    }
}
