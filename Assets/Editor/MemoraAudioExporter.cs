using System;
using System.IO;
using Memora.Audio;
using UnityEditor;
using UnityEngine;

namespace Memora.Editor
{
    /// <summary>
    /// Writes every sound of the game (<see cref="SoundSynth"/>) as 16-bit WAV files in Assets/Audio/SFX and
    /// Assets/Audio/Music. ALTERADO: o jogo toca estes arquivos (pela <see cref="MemoraAudioLibrary"/>, atualizada no fim
    /// da exportação); o que faltar continua sintetizado. A clip with the same name in Assets/Resources/MemoraAudio
    /// replaces both (effects by their name, e.g. "CardFlip"; songs as "Music_Menu", "Music_Board", "Music_Celebration").
    /// </summary>
    public static class MemoraAudioExporter
    {
        public const string EffectsFolder = "Assets/Audio/SFX";
        public const string MusicFolder = "Assets/Audio/Music";

        [MenuItem("Memora/Exportar sons (WAV)")]
        public static void Export()
        {
            Directory.CreateDirectory(EffectsFolder);
            Directory.CreateDirectory(MusicFolder);
            int count = 0;
            foreach (Sfx sound in (Sfx[])Enum.GetValues(typeof(Sfx)))
            {
                WriteWav(Path.Combine(EffectsFolder, sound + ".wav"), SoundSynth.Render(sound), SoundSynth.SfxRate);
                count++;
            }
            foreach (MusicTrack track in new[] { MusicTrack.Menu, MusicTrack.Board, MusicTrack.Celebration })
            {
                WriteWav(Path.Combine(MusicFolder, "Music_" + track + ".wav"), SoundSynth.RenderMusic(track), SoundSynth.MusicRate);
                count++;
            }
            AssetDatabase.Refresh();
            MemoraAudioLibraryBuilder.Build();   // NOVO: o jogo toca estes arquivos; a biblioteca acompanha a exportação.
            Debug.Log("MEMORA: " + count + " sons exportados para " + EffectsFolder + " e " + MusicFolder + ".");
        }

        /// <summary>Mono 16-bit PCM WAV.</summary>
        public static void WriteWav(string path, float[] samples, int rate)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
            {
                int bytes = samples.Length * 2;
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + bytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(bytes);
                foreach (float sample in samples) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * 32767f));
            }
        }
    }
}
