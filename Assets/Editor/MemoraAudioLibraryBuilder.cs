using System.IO;
using System.Linq;
using Memora.Audio;
using UnityEditor;
using UnityEngine;

namespace Memora.Editor
{
    /// <summary>
    /// NOVO: monta a <see cref="MemoraAudioLibrary"/> (Assets/Resources/MemoraAudio/MemoraAudioLibrary.asset) com os WAVs
    /// de Assets/Audio/Music (canal Música) e Assets/Audio/SFX (canal Efeitos), sem mover nem renomear os arquivos, e
    /// deixa a importação deles no nível certo: sem "Normalize" (cada som mantém o volume com que foi mixado) e com
    /// "Preload Audio Data" (o primeiro virar de carta não espera o disco). Roda sozinho depois de "Exportar sons".
    /// </summary>
    public static class MemoraAudioLibraryBuilder
    {
        public const string LibraryFolder = "Assets/Resources/MemoraAudio";
        public const string LibraryPath = LibraryFolder + "/MemoraAudioLibrary.asset";

        [MenuItem("Memora/Atualizar biblioteca de sons")]
        public static void BuildFromMenu()
        {
            MemoraAudioLibrary library = Build();
            Debug.Log("MEMORA: biblioteca de sons atualizada (" + library.Music.Length + " músicas, " + library.Effects.Length + " efeitos).");
            Selection.activeObject = library;
        }

        public static MemoraAudioLibrary Build()
        {
            AudioClip[] music = ClipsIn(MemoraAudioExporter.MusicFolder, true);
            AudioClip[] effects = ClipsIn(MemoraAudioExporter.EffectsFolder, false);

            Directory.CreateDirectory(LibraryFolder);
            AssetDatabase.Refresh();
            var library = AssetDatabase.LoadAssetAtPath<MemoraAudioLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<MemoraAudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Assign(music, effects);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return library;
        }

        /// <summary>Os clipes da pasta, por nome, já com a importação ajustada.</summary>
        private static AudioClip[] ClipsIn(string folder, bool isMusic)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return new AudioClip[0];
            string[] paths = AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Path.GetDirectoryName(path).Replace('\\', '/') == folder)
                .OrderBy(path => path, System.StringComparer.Ordinal)
                .ToArray();
            foreach (string path in paths) ConfigureImport(path, isMusic);
            return paths.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(clip => clip != null).ToArray();
        }

        /// <summary>Sem normalizar; dados carregados junto; a música carrega em segundo plano (é maior).</summary>
        public static void ConfigureImport(string path, bool isMusic)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return;
            bool changed = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (!settings.preloadAudioData)
            {
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                changed = true;
            }
            if (importer.loadInBackground != isMusic)
            {
                importer.loadInBackground = isMusic;
                changed = true;
            }
            // "Normalize" não tem propriedade pública no AudioImporter.
            var serialized = new SerializedObject(importer);
            SerializedProperty normalize = serialized.FindProperty("m_Normalize") ?? serialized.FindProperty("normalize");
            if (normalize != null && normalize.boolValue)
            {
                normalize.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }
    }
}
