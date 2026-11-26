using UnityEngine;

namespace Memora.Audio
{
    // NOVO: os dois canais do som. Tudo o que vem de Assets/Audio/Music toca em Music; tudo de Assets/Audio/SFX, em Effects.
    public enum SoundChannel { Music, Effects }

    /// <summary>
    /// NOVO: volume (0 a 1) e mute de um canal, guardados no PlayerPrefs (cada um na sua chave). O mute não apaga o volume:
    /// ao desmutar, o canal volta ao nível de antes. Regras (pedido do jogador):
    /// - volume 0 conta como "mudo" para o ícone (<see cref="Silent"/>);
    /// - mexer no volume de um canal mutado desmuta o canal;
    /// - desmutar com o volume em 0 volta a <see cref="RestoreLevel"/> (50%).
    /// </summary>
    public sealed class ChannelSettings
    {
        /// <summary>100% = a mistura que o jogo já tinha (os níveis de base continuam em <see cref="MemoraAudio"/>).</summary>
        public const float DefaultLevel = 1f;
        /// <summary>Nível ao desmutar um canal que estava com o volume em 0.</summary>
        public const float RestoreLevel = .5f;

        private readonly string levelKey, mutedKey;

        public float Level { get; private set; }
        public bool Muted { get; private set; }
        /// <summary>Não se ouve: mutado ou com o volume em 0 (é o que o ícone mostra).</summary>
        public bool Silent => Muted || Level <= 0f;
        /// <summary>Multiplicador aplicado nos AudioSources do canal (o volume do slider, linear; 0 se mudo).</summary>
        public float Gain => Silent ? 0f : Level;

        /// <param name="legacyMutedKey">O "Sem som" antigo: quem já tinha o som desligado começa com o canal mutado.</param>
        public ChannelSettings(string levelKey, string mutedKey, string legacyMutedKey)
        {
            this.levelKey = levelKey;
            this.mutedKey = mutedKey;
            Level = PlayerPrefs.HasKey(levelKey) ? Mathf.Clamp01(PlayerPrefs.GetFloat(levelKey)) : DefaultLevel;
            Muted = PlayerPrefs.HasKey(mutedKey)
                ? PlayerPrefs.GetInt(mutedKey) == 1
                : !string.IsNullOrEmpty(legacyMutedKey) && PlayerPrefs.GetInt(legacyMutedKey, 0) == 1;
        }

        /// <summary>Novo volume (o jogador arrastou o slider): se o canal estava mutado, desmuta. True se mudou algo.</summary>
        public bool SetLevel(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, Level) && !Muted) return false;
            Level = value;
            Muted = false;
            Write();
            return true;
        }

        /// <summary>Muta ou desmuta sem perder o volume; desmutar com o volume em 0 volta a 50%. True se mudou algo.</summary>
        public bool SetMuted(bool mute)
        {
            bool restore = !mute && Level <= 0f;
            if (mute == Muted && !restore) return false;
            Muted = mute;
            if (restore) Level = RestoreLevel;
            Write();
            return true;
        }

        /// <summary>O botão de mute do canal: se não se ouve (mutado ou em 0), volta a soar; senão, muta.</summary>
        public bool ToggleMuted() => SetMuted(!Silent);

        private void Write()
        {
            PlayerPrefs.SetFloat(levelKey, Level);
            PlayerPrefs.SetInt(mutedKey, Muted ? 1 : 0);
        }
    }
}
