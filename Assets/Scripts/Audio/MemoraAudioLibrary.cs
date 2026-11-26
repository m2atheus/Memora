using UnityEngine;

namespace Memora.Audio
{
    /// <summary>
    /// NOVO: os arquivos de áudio do projeto que o jogo toca. Aponta para os WAVs de Assets/Audio/Music (canal Música) e
    /// Assets/Audio/SFX (canal Efeitos) sem movê-los nem renomeá-los; fica em Resources para o <see cref="MemoraAudio"/>
    /// (criado por código, sem Inspector) achá-lo. Atualizado pelo menu "Memora/Atualizar biblioteca de sons".
    /// Um som que falte aqui continua sendo gerado por <see cref="SoundSynth"/>, como antes.
    /// </summary>
    public sealed class MemoraAudioLibrary : ScriptableObject
    {
        public const string ResourcePath = "MemoraAudio/MemoraAudioLibrary";

        [Tooltip("Assets/Audio/Music: Music_Menu, Music_Board, Music_Celebration.")]
        [SerializeField] private AudioClip[] music = new AudioClip[0];
        [Tooltip("Assets/Audio/SFX: um clipe por efeito, com o nome do efeito (CardFlip, PairFound...).")]
        [SerializeField] private AudioClip[] effects = new AudioClip[0];

        public AudioClip[] Music => music;
        public AudioClip[] Effects => effects;

        /// <summary>Clipe do efeito (mesmo nome do <see cref="Sfx"/>), ou null.</summary>
        public AudioClip Effect(Sfx sound) => Find(effects, sound.ToString());
        /// <summary>Clipe da música ("Music_" + faixa), ou null.</summary>
        public AudioClip Song(MusicTrack track) => Find(music, "Music_" + track);

        /// <summary>Usado pelo Editor ao atualizar a biblioteca.</summary>
        public void Assign(AudioClip[] musicClips, AudioClip[] effectClips)
        {
            music = musicClips ?? new AudioClip[0];
            effects = effectClips ?? new AudioClip[0];
        }

        private static AudioClip Find(AudioClip[] list, string name)
        {
            if (list == null) return null;
            foreach (AudioClip clip in list)
                if (clip != null && clip.name == name) return clip;
            return null;
        }
    }
}
