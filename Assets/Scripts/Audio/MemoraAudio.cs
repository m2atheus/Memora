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
    /// of each scene. Every clip comes from <see cref="SoundSynth"/>, rendered on a worker thread at start-up (an effect
    /// asked for before it is ready is rendered at once); a clip named like the sound in Resources/MemoraAudio
    /// replaces the synthesized one. The music cross-fades between scenes, ducks under the pause menu and gives way to
    /// the victory fanfare. "Sem som" is kept between sessions (PlayerPrefs, never in the match save).
    /// Every button gets its click and hover sound automatically (<see cref="UISoundHook"/>).
    /// Calls are safe anywhere: outside Play Mode they do nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MemoraAudio : MonoBehaviour
    {
        public const string MutedKey = "Memora.Audio.Muted";
        /// <summary>Music sits under the effects; the board track is a little quieter so the team can think.</summary>
        public const float MusicVolume = .4f, EffectsVolume = .9f;
        private const float PausedDuck = .35f, FadeIn = 1.2f, FadeOut = .7f;
        private const int VoiceCount = 14;
        private const string OverrideFolder = "MemoraAudio/";

        private static MemoraAudio instance;
        private static bool quitting;
        private static readonly int[] counts = new int[Enum.GetValues(typeof(Sfx)).Length];
        private static readonly List<Sfx> history = new List<Sfx>();
        /// <summary>Raised when "Sem som" changes (the speaker buttons follow it).</summary>
        public static event Action<bool> MutedChanged;

        private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<MusicTrack, AudioClip> songs = new Dictionary<MusicTrack, AudioClip>();
        private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
        private readonly float[] lastPlayed = new float[Enum.GetValues(typeof(Sfx)).Length];
        private AudioSource[] voices;
        private float[] voiceBusyUntil;
        private AudioSource musicA, musicB, activeMusic;
        private float levelA, levelB;
        private MusicTrack wanted = MusicTrack.None, playing = MusicTrack.None;
        private float duck = 1f, duckTarget = 1f;
        private bool muted;
        private Coroutine sting;
        private float stingStarted = -10f;
        private float nextScan;

        // ---------------------------------------------------------------------------------------------------------
        // Public API
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>The running instance (null outside Play Mode).</summary>
        public static MemoraAudio Instance => instance;

        /// <summary>"Sem som": everything silent (the music keeps its place and comes back where it was).</summary>
        public static bool Muted
        {
            get => instance != null ? instance.muted : PlayerPrefs.GetInt(MutedKey, 0) == 1;
            set
            {
                MemoraAudio audio = Ensure();
                if (audio != null) audio.muted = value;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                MutedChanged?.Invoke(value);
            }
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
            muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            voices = new AudioSource[VoiceCount];
            voiceBusyUntil = new float[VoiceCount];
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
            if (instance == this) instance = null;
        }

        private static void OnQuitting() => quitting = true;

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

        /// <summary>Renders every effect, then the songs (menu first), off the main thread; clips are made on it.</summary>
        private void Prepare()
        {
            var effects = (Sfx[])Enum.GetValues(typeof(Sfx));
            MusicTrack[] tracks = { MusicTrack.Menu, MusicTrack.Board, MusicTrack.Celebration };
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

        private void StoreEffect(Sfx sound, float[] data)
        {
            if (clips.ContainsKey(sound)) return;
            clips[sound] = Override(sound.ToString()) ?? MakeClip("Sfx_" + sound, data, SoundSynth.SfxRate);
        }

        private void StoreSong(MusicTrack track, float[] data)
        {
            if (songs.ContainsKey(track)) return;
            songs[track] = Override("Music_" + track) ?? MakeClip("Music_" + track, data, SoundSynth.MusicRate);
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
            return clip;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Effects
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
            if (muted) return;
            AudioClip clip = ClipOf(sound);
            float pitch = Mathf.Pow(2f, semitones / 12f);
            AudioSource voice = voices[NextVoice(now + Mathf.Max(0f, delay) + clip.length / pitch)];
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = EffectsVolume * Mathf.Clamp01(volume);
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

        // ---------------------------------------------------------------------------------------------------------
        // Music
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
                else if (songs.TryGetValue(wanted, out AudioClip clip) && clip != null)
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

            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 1f;
                ScanButtons();
            }
        }

        private float Fade(AudioSource source, float level, float dt)
        {
            bool on = source == activeMusic && playing != MusicTrack.None;
            level = Mathf.MoveTowards(level, on ? 1f : 0f, dt / (on ? FadeIn : FadeOut));
            if (level <= 0f && source.isPlaying && !on) source.Stop();
            float trackVolume = playing == MusicTrack.Board ? .85f : 1f;
            source.volume = muted ? 0f : level * level * MusicVolume * duck * trackVolume;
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
