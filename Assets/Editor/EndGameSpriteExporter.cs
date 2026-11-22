using System.IO;
using Memora.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Memora.Editor
{
    /// <summary>
    /// Writes the end-of-match sprites (<see cref="CelebrationSprites"/>, drawn by code at runtime) as transparent PNG
    /// files, e.g. for an artist to repaint them. The game itself does not need these files.
    /// </summary>
    public static class EndGameSpriteExporter
    {
        private const string Folder = "Assets/Art/UI/FimDePartida";

        [MenuItem("Memora/Exportar sprites da tela de fim de partida (PNG)")]
        public static void Export()
        {
            Directory.CreateDirectory(Folder);
            foreach (string name in CelebrationSprites.Names)
            {
                Texture2D texture = CelebrationSprites.Render(name, true);
                File.WriteAllBytes(Path.Combine(Folder, "fim_" + name + ".png"), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            AssetDatabase.Refresh();
            Debug.Log("MEMORA: " + CelebrationSprites.Names.Length + " sprites exportados para " + Folder + ".");
        }
    }
}
