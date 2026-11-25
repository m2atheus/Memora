using System.IO;
using Memora.UI;
using UnityEditor;
using UnityEngine;

namespace Memora.Editor
{
    /// <summary>
    /// Writes the "Preparar partida" sprites (<see cref="SetupSprites"/>, drawn by code at runtime) as transparent PNG
    /// files, for review or for an artist to repaint them. The game itself draws them and does not need these files.
    /// </summary>
    public static class GameSetupSpriteExporter
    {
        public const string Folder = "Assets/Art/UI/PrepararPartida";

        [MenuItem("Memora/Exportar sprites de Preparar partida (PNG)")]
        public static void Export()
        {
            Directory.CreateDirectory(Folder);
            foreach (string name in SetupSprites.Names)
            {
                Texture2D texture = SetupSprites.Render(name, true);
                File.WriteAllBytes(Path.Combine(Folder, "preparar_" + name + ".png"), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            AssetDatabase.Refresh();
            Debug.Log("MEMORA: " + SetupSprites.Names.Length + " sprites de Preparar partida exportados para " + Folder + ".");
        }
    }
}
