using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Memora.Audio
{
    /// <summary>
    /// The game's sound: one persistent object (created before the first scene) that plays the effects and the music
    /// of each scene. The clips are the project's WAV files (Assets/Audio/Music and Assets/Audio/SFX, listed in
    /// <see cref="MemoraAudioLibrary"/>); a sound missing there is rendered by <see cref="SoundSynth"/> on a worker
    /// thread at start-up (an effect asked for before it is ready is rendered at once); a clip named like the sound in
    /// Resources/MemoraAudio replaces both. The music cross-fades between scenes, ducks under the pause menu and gives
    /// way to the victory fanfare. Two channels — Música (the songs) and Efeitos (every effect) — each with its own
    /// volume and mute, kept between sessions (PlayerPrefs, never in the match save).
    /// Every button gets its click and hover sound automatically (<see cref="UISoundHook"/>).
    /// Calls are safe anywhere: outside Play Mode they do nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MemoraAudio : MonoBehaviour
    {
        // ALTERADO: o "Sem som" antigo continua salvo nesta chave, agora como "os dois canais mudos" (compatibilidade);
        // na primeira vez, cada canal herda dele o seu mute.
        public const string MutedKey = "Memora.Audio.Muted";
        // NOVO: uma chave de volume e uma de mute para cada canal.
        public const string MusicVolumeKey = "Memora.Audio.Music.Volume", MusicMutedKey = "Memora.Audio.Music.Muted";
        public const string EffectsVolumeKey = "Memora.Audio.Effects.Volume", EffectsMutedKey = "Memora.Audio.Effects.Muted";
        /// <summary>Music sits under the effects; the board track is a little quieter so the team can think.</summary>
        public const float MusicVolume = .4f, EffectsVolume = .9f;
        private const float PausedDuck = .35f, FadeIn = 1.2f, FadeOut = .7f;
        private const int VoiceCount = 14;
        private const string OverrideFolder = "MemoraAudio/";
        // NOVO: enquanto o jogador arrasta um slider, o PlayerPrefs é gravado em disco só depois de uma pausa.
        private const float SaveDelay = .5f;

        private static MemoraAudio instance;
        private static bool quitting;
        private static readonly int[] counts = new int[Enum.GetValues(typeof(Sfx)).Length];
        private static readonly List<Sfx> history = new List<Sfx>();
        /// <summary>Raised when "Sem som" changes (the speaker buttons follow it).</summary>
        // ALTERADO: disparado a cada mudança dos canais, com true quando nenhum dos dois se ouve.
        public static event Action<bool> MutedChanged;
        // NOVO: volume ou mute de algum canal mudou (o painel de som acompanha).
        public static event Action SettingsChanged;
        // NOVO: configuração de cada canal (carregada do PlayerPrefs na primeira consulta; vale também fora do Play Mode).
        private static ChannelSettings musicChannel, effectsChannel;
        private static bool settingsDirty;
        private static float settingsChangedAt;

        private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<MusicTrack, AudioClip> songs = new Dictionary<MusicTrack, AudioClip>();
        private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
        private readonly float[] lastPlayed = new float[Enum.GetValues(typeof(Sfx)).Length];
        // Canal Efeitos: as vozes dos efeitos (várias, porque cada efeito pode ter tom e atraso próprios).
        private AudioSource[] voices;
        private float[] voiceBusyUntil;
        // NOVO: volume de cada voz antes do volume do canal (para o slider mudar o que já está tocando).
        private float[] voiceBase;
        private float appliedEffectsGain = -1f;
        // Canal Música: duas fontes em loop que se revezam no cross-fade.
        private AudioSource musicA, musicB, activeMusic;
        private float levelA, levelB;
        private MusicTrack wanted = MusicTrack.None, playing = MusicTrack.None;
        private float duck = 1f, duckTarget = 1f;
        // ALTERADO: o campo "muted" saiu; o mute agora é de cada canal (musicChannel / effectsChannel).
        private Coroutine sting;
        private float stingStarted = -10f;
        private float nextScan;

        // ---------------------------------------------------------------------------------------------------------
        // Public API
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>The running instance (null outside Play Mode).</summary>
        public static MemoraAudio Instance => instance;

        /// <summary>"Sem som": everything silent (the music keeps its place and comes back where it was).</summary>
        // ALTERADO: true quando os dois canais estão sem som; mudar o valor muta/desmuta os dois sem perder os volumes.
        public static bool Muted
        {
            get => IsSilent(SoundChannel.Music) && IsSilent(SoundChannel.Effects);
            set
            {
                Channel(SoundChannel.Music).SetMuted(value);
                Channel(SoundChannel.Effects).SetMuted(value);
                SettingsWereChanged(true);
            }
        }

        // NOVO: volume do canal, de 0 a 1 (o valor do slider; continua guardado enquanto o canal está mutado).
        public static float Volume(SoundChannel channel) => Channel(channel).Level;
        // NOVO: o canal está mutado (o botão de mute).
        public static bool IsMuted(SoundChannel channel) => Channel(channel).Muted;
        // NOVO: o canal não se ouve: mutado ou com o volume em 0 (o ícone mostra "mutado").
        public static bool IsSilent(SoundChannel channel) => Channel(channel).Silent;

        // NOVO: muda o volume em tempo real; um canal mutado desmuta ao mexer no slider.
        public static void SetVolume(SoundChannel channel, float volume)
        {
            if (Channel(channel).SetLevel(volume)) SettingsWereChanged(false);
        }

        // NOVO: muta/desmuta o canal sem apagar o volume (desmutar com o volume em 0 volta a 50%).
        public static void SetMuted(SoundChannel channel, bool muted)
        {
            if (Channel(channel).SetMuted(muted)) SettingsWereChanged(true);
        }

        // NOVO: o botão de mute de cada canal.
        public static void ToggleMuted(SoundChannel channel)
        {
            if (Channel(channel).ToggleMuted()) SettingsWereChanged(true);
        }

        /// <summary>Track the music is playing or about to play.</summary>
        public static MusicTrack CurrentMusic => instance != null ? instance.wanted : MusicTrack.None;
        /// <summary>The current track's clip is playing (ready and started).</summary>
        public static bool MusicStarted => instance != null && instance.playing != MusicTrack.None && instance.activeMusic != null && instance.activeMusic.isPlaying;
        /// <summary>Times each effect was played in this session (tests).</summary>
        public static int PlayCount(Sfx sound) => counts[(int)sound];
        /// <summary>Effects played so far, oldest first (last 64; tests).</summary>
        public static IReadOnlyList<Sfx> History => history;
        /// <summary>The music is lowered (pause menu).</summary>
        public static bool Ducked => instance != null && instance.duckTarget < 1f;

        /// <summary>
        /// Plays an effect. <paramref name="semitones"/> transposes it (scales, rising pairs), <paramref name="delay"/>
        /// (seconds) lines it up with an animation.
        /// </summary>
        public static void Play(Sfx sound, float semitones = 0f, float volume = 1f, float delay = 0f)
        {
            MemoraAudio audio = Ensure();
            if (audio != null) audio.PlayEffect(sound, semitones, volume, delay);
        }

        /// <summary>Changes the music (cross-fade). None fades it out.</summary>
        public static void PlayMusic(MusicTrack track)
        {
            MemoraAudio audio = Ensure();
            if (audio == null) return;
            audio.CancelSting();
            audio.wanted = track;
        }

        /// <summary>A short piece (the victory fanfare) over silence, then <paramref name="after"/> fades in.</summary>
        public static void PlaySting(Sfx sound, MusicTrack after)
        {
            MemoraAudio audio = Ensure();
            if (audio == null) return;
            audio.CancelSting();
            audio.stingStarted = Time.unscaledTime;
            audio.sting = audio.StartCoroutine(audio.Sting(sound, after));
        }

        /// <summary>Lowers the music while the pause menu is open.</summary>
        public static void SetDucked(bool ducked)
        {
            MemoraAudio audio = Ensure();
            if (audio != null) audio.duckTarget = ducked ? PausedDuck : 1f;
        }

        /// <summary>Music of each scene: menus share one song (it keeps playing between them), the board has its own.</summary>
        public static MusicTrack MusicFor(string scene)
        {
            switch (scene)
            {
                case "MainMenu": case "GameSetup": return MusicTrack.Menu;
                case "BoardGameplay": return MusicTrack.Board;
                default: return MusicTrack.None;
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // NOVO: configurações dos canais (PlayerPrefs)
        // ---------------------------------------------------------------------------------------------------------

        private static ChannelSettings Channel(SoundChannel channel)
        {
            if (channel == SoundChannel.Music)
                return musicChannel ?? (musicChannel = new ChannelSettings(MusicVolumeKey, MusicMutedKey, MutedKey));
            return effectsChannel ?? (effectsChannel = new ChannelSettings(EffectsVolumeKey, EffectsMutedKey, MutedKey));
        }

        /// <summary>Carrega os dois canais do PlayerPrefs (relê se já estavam carregados).</summary>
        private static void LoadSettings()
        {
            musicChannel = null;
            effectsChannel = null;
            Channel(SoundChannel.Music);
            Channel(SoundChannel.Effects);
        }

        /// <summary>
        /// Avisa a interface e guarda: o mute é gravado em disco na hora; o volume (que muda a cada quadro enquanto o
        /// slider é arrastado) logo depois que o jogador solta.
        /// </summary>
        private static void SettingsWereChanged(bool saveNow)
        {
            PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
            if (saveNow || instance == null) SaveSettings();
            else
            {
                settingsDirty = true;
                settingsChangedAt = Time.unscaledTime;
            }
            SettingsChanged?.Invoke();
            MutedChanged?.Invoke(Muted);
        }

        private static void SaveSettings()
        {
            settingsDirty = false;
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------------------------------------------------
        // Lifetime
        // ---------------------------------------------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            quitting = false;
            Array.Clear(counts, 0, counts.Length);
            history.Clear();
            MutedChanged = null;
            SettingsChanged = null;   // NOVO
            musicChannel = null;      // NOVO
            effectsChannel = null;    // NOVO
            settingsDirty = false;    // NOVO
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot() => Ensure();

        private static MemoraAudio Ensure()
        {
            if (instance != null) return instance;
            if (!Application.isPlaying || quitting) return null;
            var root = new GameObject("MemoraAudio");
            DontDestroyOnLoad(root);
            return root.AddComponent<MemoraAudio>();
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            // ALTERADO: carrega volume e mute dos dois canais (antes: só o "Sem som"). Fica no Awake, e não no Start,
            // porque este objeto nasce antes da primeira cena e os botões dela já perguntam o estado no OnEnable.
            LoadSettings();
            voices = new AudioSource[VoiceCount];
            voiceBusyUntil = new float[VoiceCount];
            voiceBase = new float[VoiceCount];   // NOVO
            for (int i = 0; i < VoiceCount; i++) voices[i] = NewSource("Voice" + i, false);
            musicA = NewSource("MusicA", true);
            musicB = NewSource("MusicB", true);
            activeMusic = musicA;
            for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = -10f;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.quitting += OnQuitting;
            Prepare();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.quitting -= OnQuitting;
            if (instance == this)
            {
                if (settingsDirty) SaveSettings();   // NOVO
                instance = null;
            }
        }

        // NOVO: no celular o jogo pode ser fechado em segundo plano; o volume que estava pendente é gravado antes.
        private void OnApplicationPause(bool paused)
        {
            if (paused && settingsDirty) SaveSettings();
        }

        private static void OnQuitting()
        {
            quitting = true;
            if (settingsDirty) SaveSettings();   // NOVO
        }

        private AudioSource NewSource(string name, bool loop)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = loop ? 32 : 128;
            return source;
        }

        /// <summary>
        /// Takes every clip it can from the project's files (override folder, then the WAV library); renders only the
        /// missing ones (effects first, then the songs, menu first) off the main thread; clips are made on it.
        /// </summary>
        private void Prepare()
        {
            // NOVO: os WAVs de Assets/Audio/Music e Assets/Audio/SFX entram primeiro; o sintetizador só cobre o que faltar.
            MemoraAudioLibrary library = Resources.Load<MemoraAudioLibrary>(MemoraAudioLibrary.ResourcePath);
            var effects = new List<Sfx>();
            foreach (Sfx sound in (Sfx[])Enum.GetValues(typeof(Sfx)))
            {
                AudioClip clip = Either(Override(sound.ToString()), library != null ? library.Effect(sound) : null);
                if (clip != null) clips[sound] = clip;
                else effects.Add(sound);
            }
            var tracks = new List<MusicTrack>();
            foreach (MusicTrack track in new[] { MusicTrack.Menu, MusicTrack.Board, MusicTrack.Celebration })
            {
                AudioClip clip = Either(Override("Music_" + track), library != null ? library.Song(track) : null);
                if (clip != null)
                {
                    songs[track] = clip;
                    if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                }
                else tracks.Add(track);
            }
            if (effects.Count == 0 && tracks.Count == 0) return;

            void Work()
            {
                foreach (Sfx sound in effects)
                {
                    float[] data = SoundSynth.Render(sound);
                    mainThread.Enqueue(() => StoreEffect(sound, data));
                }
                foreach (MusicTrack track in tracks)
                {
                    float[] data = SoundSynth.RenderMusic(track);
                    mainThread.Enqueue(() => StoreSong(track, data));
                }
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            Work();
#else
            Task.Run(() =>
            {
                try { Work(); }
                catch (Exception error) { mainThread.Enqueue(() => Debug.LogException(error)); }
            });
#endif
        }

        // NOVO: o primeiro clipe que existir (um asset que sumiu volta como "null" da Unity, por isso não usa ??).
        private static AudioClip Either(AudioClip first, AudioClip second) => first != null ? first : second;

        private void StoreEffect(Sfx sound, float[] data)
        {
            if (clips.TryGetValue(sound, out AudioClip existing) && existing != null) return;   // ALTERADO
            clips[sound] = Either(Override(sound.ToString()), MakeClip("Sfx_" + sound, data, SoundSynth.SfxRate));
        }

        private void StoreSong(MusicTrack track, float[] data)
        {
            if (songs.TryGetValue(track, out AudioClip existing) && existing != null) return;   // ALTERADO
            songs[track] = Either(Override("Music_" + track), MakeClip("Music_" + track, data, SoundSynth.MusicRate));
        }

        private static AudioClip Override(string name) => Resources.Load<AudioClip>(OverrideFolder + name);

        private static AudioClip MakeClip(string name, float[] data, int rate)
        {
            AudioClip clip = AudioClip.Create(name, Math.Max(1, data.Length), 1, rate, false);
            if (data.Length > 0) clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        private AudioClip ClipOf(Sfx sound)
        {
            if (!clips.TryGetValue(sound, out AudioClip clip) || clip == null)
            {
                StoreEffect(sound, SoundSynth.Render(sound));
                clip = clips[sound];
            }
            // NOVO: um WAV sem "Preload Audio Data" é carregado aqui, antes de tocar.
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Effects (canal Efeitos)
        // ---------------------------------------------------------------------------------------------------------

        private static float MinimumGap(Sfx sound) => sound == Sfx.UiHover ? .06f : sound == Sfx.PieceLand || sound == Sfx.PieceStep ? .02f : .035f;

        private void PlayEffect(Sfx sound, float semitones, float volume, float delay)
        {
            int index = (int)sound;
            float now = Time.unscaledTime;
            // The same sound twice in the same instant (two buttons, a repeated event) is played once.
            if (now - lastPlayed[index] < MinimumGap(sound) && delay <= 0f) return;
            lastPlayed[index] = now;
            counts[index]++;
            history.Add(sound);
            if (history.Count > 64) history.RemoveAt(0);
            if (IsSilent(SoundChannel.Effects)) return;   // ALTERADO: antes "if (muted) return;" (agora só o canal Efeitos)
            AudioClip clip = ClipOf(sound);
            float pitch = Mathf.Pow(2f, semitones / 12f);
            int slot = NextVoice(now + Mathf.Max(0f, delay) + clip.length / pitch);   // ALTERADO: guarda o índice da voz
            AudioSource voice = voices[slot];
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voiceBase[slot] = EffectsVolume * Mathf.Clamp01(volume);                    // NOVO
            voice.volume = voiceBase[slot] * Channel(SoundChannel.Effects).Gain;        // ALTERADO: × volume do canal Efeitos
            if (delay > 0f) voice.PlayDelayed(delay);
            else voice.Play();
        }

        /// <summary>A free voice (also counting the ones waiting for a delayed start), or the one that ends first.</summary>
        private int NextVoice(float busyUntil)
        {
            float now = Time.unscaledTime;
            int first = 0;
            for (int i = 0; i < voices.Length; i++)
            {
                if (voiceBusyUntil[i] <= now) { voiceBusyUntil[i] = busyUntil; return i; }
                if (voiceBusyUntil[i] < voiceBusyUntil[first]) first = i;
            }
            voiceBusyUntil[first] = busyUntil;
            return first;
        }

        // NOVO: o slider de Efeitos também muda (ou cala) os efeitos que já estão tocando.
        private void ApplyEffectsVolume()
        {
            float gain = Channel(SoundChannel.Effects).Gain;
            if (Mathf.Approximately(gain, appliedEffectsGain)) return;
            appliedEffectsGain = gain;
            for (int i = 0; i < voices.Length; i++) voices[i].volume = voiceBase[i] * gain;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Music (canal Música)
        // ---------------------------------------------------------------------------------------------------------

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            ScanButtons();
            duckTarget = 1f;
            // A fanfare started by the new scene itself (a finished match reopened) keeps its turn.
            if (sting != null && Time.unscaledTime - stingStarted < .5f) return;
            CancelSting();
            wanted = MusicFor(scene.name);
        }

        private IEnumerator Sting(Sfx sound, MusicTrack after)
        {
            wanted = MusicTrack.None;
            PlayEffect(sound, 0f, 1f, .15f);
            float length = ClipOf(sound).length;
            yield return new WaitForSecondsRealtime(Mathf.Max(.5f, length - .35f));
            sting = null;
            wanted = after;
        }

        private void CancelSting()
        {
            if (sting != null) StopCoroutine(sting);
            sting = null;
        }

        private void Update()
        {
            while (mainThread.TryDequeue(out Action action)) action();
            float dt = Time.unscaledDeltaTime;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * 2f);

            if (wanted != playing)
            {
                if (wanted == MusicTrack.None) playing = MusicTrack.None;
                // ALTERADO: um WAV só começa depois de carregado (os gerados em código já nascem prontos).
                else if (songs.TryGetValue(wanted, out AudioClip clip) && clip != null && Loaded(clip))
                {
                    // Cross-fade: the other source starts the new song while this one fades out.
                    activeMusic = activeMusic == musicA ? musicB : musicA;
                    activeMusic.clip = clip;
                    activeMusic.time = 0f;
                    activeMusic.Play();
                    playing = wanted;
                }
            }
            levelA = Fade(musicA, levelA, dt);
            levelB = Fade(musicB, levelB, dt);
            ApplyEffectsVolume();   // NOVO

            // NOVO: grava o volume no disco um instante depois que o jogador para de arrastar o slider.
            if (settingsDirty && Time.unscaledTime - settingsChangedAt >= SaveDelay) SaveSettings();

            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                ScanButtons();
            }
        }

        // NOVO
        private static bool Loaded(AudioClip clip)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip.loadState == AudioDataLoadState.Loaded;
        }

        private float Fade(AudioSource source, float level, float dt)
        {
            bool on = source == activeMusic && playing != MusicTrack.None;
            level = Mathf.MoveTowards(level, on ? 1f : 0f, dt / (on ? FadeIn : FadeOut));
            if (level <= 0f && source.isPlaying && !on) source.Stop();
            float trackVolume = playing == MusicTrack.Board ? .85f : 1f;
            // ALTERADO: × volume do canal Música (0 se mutado). A fonte não para quando muta: ao desmutar, a música
            // continua de onde estava, sem reiniciar.
            source.volume = level * level * MusicVolume * duck * trackVolume * Channel(SoundChannel.Music).Gain;
            return level;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Buttons
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Every button in the open scenes (built in code too) gets its sound hook once.</summary>
        private static void ScanButtons()
        {
            foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (button.GetComponent<UISoundHook>() == null) button.gameObject.AddComponent<UISoundHook>();
        }
    }
}
