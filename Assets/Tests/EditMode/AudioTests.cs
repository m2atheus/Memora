using System;
using System.Collections;
using System.IO;
using System.Linq;
using Memora.Audio;
using Memora.Controllers;
using Memora.Core;
using Memora.Editor;
using Memora.Gameplay;
using Memora.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Memora.Tests
{
    /// <summary>
    /// The game's sound: every synthesized effect and song renders cleanly (no silence, no clipping, no click at the
    /// ends, songs loop without a seam, the same every time), buttons sound by their role, the piece's steps climb the
    /// scale, and, in the real scenes, the music follows the screens while the effects follow the play.
    /// </summary>
    public sealed class AudioTests
    {
        // =====================================================================================================
        // Synthesis
        // =====================================================================================================

        [Test]
        public void EveryEffectRendersCleanly()
        {
            foreach (Sfx sound in (Sfx[])Enum.GetValues(typeof(Sfx)))
            {
                float[] data = SoundSynth.Render(sound);
                Assert.That(data.Length, Is.EqualTo((int)Math.Ceiling(SoundSynth.Duration(sound) * SoundSynth.SfxRate)), sound + ": length");
                Assert.That(data.All(value => !float.IsNaN(value) && !float.IsInfinity(value)), Is.True, sound + ": finite samples");
                float peak = data.Max(Math.Abs);
                // Normalised to its level (the 3 ms fades at the ends may trim a peak sitting right on them), never clipped.
                Assert.That(peak, Is.InRange(SoundSynth.Level(sound) * .7f, SoundSynth.Level(sound) + 1e-3f), sound + ": level");
                double rms = Math.Sqrt(data.Average(value => (double)value * value));
                Assert.That(rms, Is.GreaterThan(peak * .02), sound + ": clearly audible, not a lone spike");
                Assert.That(Math.Abs(data[0]), Is.LessThan(1e-3f), sound + ": starts from silence (no click)");
                Assert.That(Math.Abs(data[data.Length - 1]), Is.LessThan(1e-3f), sound + ": ends in silence (no click)");
            }
        }

        [Test]
        public void SongsLoopSeamlessly()
        {
            foreach (MusicTrack track in new[] { MusicTrack.Menu, MusicTrack.Board, MusicTrack.Celebration })
            {
                float[] data = SoundSynth.RenderMusic(track);
                Assert.That(data.Length, Is.EqualTo(SoundSynth.MusicLength(track)), track + ": whole bars");
                Assert.That(data.Length / (float)SoundSynth.MusicRate, Is.InRange(15f, 60f), track + ": loop length");
                Assert.That(data.All(value => !float.IsNaN(value) && !float.IsInfinity(value)), Is.True, track + ": finite samples");
                Assert.That(data.Max(Math.Abs), Is.EqualTo(.85f).Within(1e-3f), track + ": peak");
                double rms = Math.Sqrt(data.Average(value => (double)value * value));
                Assert.That(rms, Is.InRange(.05, .4), track + ": steady level");
                // The end joins the start like any two neighbouring samples (notes ringing past the end wrap around).
                float largestStep = 0f;
                for (int i = 1; i < data.Length; i++) largestStep = Math.Max(largestStep, Math.Abs(data[i] - data[i - 1]));
                Assert.That(Math.Abs(data[0] - data[data.Length - 1]), Is.LessThanOrEqualTo(largestStep), track + ": seamless loop");
                // No long silent hole anywhere in the loop (every quarter of a second has sound).
                int window = SoundSynth.MusicRate / 4;
                for (int start = 0; start + window <= data.Length; start += window)
                {
                    double local = 0;
                    for (int i = start; i < start + window; i++) local += data[i] * data[i];
                    Assert.That(Math.Sqrt(local / window), Is.GreaterThan(.01), track + ": sound at " + start / (float)SoundSynth.MusicRate + " s");
                }
            }
            Assert.That(SoundSynth.RenderMusic(MusicTrack.None), Is.Empty);
        }

        [Test]
        public void RenderingIsDeterministic()
        {
            Assert.That(SoundSynth.Render(Sfx.CardDeal), Is.EqualTo(SoundSynth.Render(Sfx.CardDeal)));
            Assert.That(SoundSynth.Render(Sfx.Victory), Is.EqualTo(SoundSynth.Render(Sfx.Victory)));
            Assert.That(SoundSynth.RenderMusic(MusicTrack.Celebration), Is.EqualTo(SoundSynth.RenderMusic(MusicTrack.Celebration)));
        }

        [Test]
        public void PieceStepsAndCountsClimbTheScale()
        {
            Assert.That(BoardPathView.StepSemitones(1), Is.EqualTo(-12f));
            Assert.That(BoardPathView.StepSemitones(8), Is.EqualTo(0f));
            Assert.That(BoardPathView.StepSemitones(15), Is.EqualTo(12f));
            for (int house = 2; house <= 15; house++)
                Assert.That(BoardPathView.StepSemitones(house), Is.GreaterThan(BoardPathView.StepSemitones(house - 1)), "house " + house);
            int[] major = { 0, 2, 4, 5, 7, 9, 11, 12 };
            for (int degree = 0; degree < major.Length; degree++) Assert.That(SoundSynth.MajorDegree(degree), Is.EqualTo(major[degree]));
            Assert.That(SoundSynth.MajorDegree(-1), Is.EqualTo(-1));
        }

        [Test]
        public void ButtonsSoundByTheirRole()
        {
            var root = new GameObject("Root");
            try
            {
                UISoundHook.Cue Cue(string name)
                {
                    var item = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                    item.transform.SetParent(root.transform, false);
                    return UISoundHook.CueFor(item.GetComponent<Button>());
                }
                Assert.That(Cue("NewGameButton").Click, Is.EqualTo(Sfx.UiConfirm));
                Assert.That(Cue("StartButton").Click, Is.EqualTo(Sfx.UiConfirm));
                Assert.That(Cue("PlayAgainButton").Click, Is.EqualTo(Sfx.UiConfirm));
                Assert.That(Cue("BackButton").Click, Is.EqualTo(Sfx.UiBack));
                Assert.That(Cue("SaveExitButton").Click, Is.EqualTo(Sfx.UiBack));
                Assert.That(Cue("CancelButton").Click, Is.EqualTo(Sfx.UiBack));
                Assert.That(Cue("RecordsButton").Click, Is.EqualTo(Sfx.UiClick));
                Assert.That(Cue("PauseButton").Click, Is.Null, "Pause has its own sound (played by the match).");
                Assert.That(Cue("ConfirmWithdrawButton").Click, Is.Null);
                Assert.That(Cue("CharacterChoice_red").Click, Is.Null, "Choosing a character plays its own sound.");
                UISoundHook.Cue three = Cue("PlayerCountOption_3");
                Assert.That(three.Click, Is.EqualTo(Sfx.Select));
                Assert.That(three.Semitones, Is.EqualTo(4f), "Count 3 is the third note of the scale.");
                Assert.That(Cue("PlayerCountOption_6").Semitones, Is.EqualTo(9f));
                Assert.That(Cue("DifficultyOption_Hard").Semitones, Is.GreaterThan(Cue("DifficultyOption_Easy").Semitones));
                Assert.That(Cue("PauseButton").Hover, Is.True, "Every button ticks softly on hover.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        // NOVO: as regras de volume e mute de um canal, com chaves de teste no PlayerPrefs.
        [Test]
        public void ChannelVolumeAndMuteFollowThePlayer()
        {
            const string level = "Memora.Tests.Audio.Level", muted = "Memora.Tests.Audio.Muted", legacy = "Memora.Tests.Audio.Legacy";
            void Clear() { PlayerPrefs.DeleteKey(level); PlayerPrefs.DeleteKey(muted); PlayerPrefs.DeleteKey(legacy); }
            Clear();
            try
            {
                PlayerPrefs.SetInt(legacy, 1);
                var channel = new ChannelSettings(level, muted, legacy);
                Assert.That(channel.Level, Is.EqualTo(ChannelSettings.DefaultLevel), "Starts at the old mix (100%).");
                Assert.That(channel.Muted && channel.Silent && channel.Gain == 0f, Is.True, "The old \"Sem som\" carries over.");

                Assert.That(channel.SetLevel(.3f), Is.True);
                Assert.That(channel.Muted, Is.False, "Moving the slider of a muted channel unmutes it.");
                Assert.That(channel.Gain, Is.EqualTo(.3f).Within(1e-5f));

                channel.SetMuted(true);
                Assert.That(channel.Level, Is.EqualTo(.3f).Within(1e-5f), "Muting keeps the slider's value.");
                Assert.That(channel.Gain, Is.Zero);
                channel.ToggleMuted();
                Assert.That(channel.Muted, Is.False);
                Assert.That(channel.Level, Is.EqualTo(.3f).Within(1e-5f), "Unmuting goes back to where it was.");

                channel.SetLevel(0f);
                Assert.That(channel.Silent && !channel.Muted, Is.True, "Slider at 0: shown as muted.");
                channel.ToggleMuted();
                Assert.That(channel.Level, Is.EqualTo(ChannelSettings.RestoreLevel), "Unmuting at 0 goes back to 50%.");
                Assert.That(channel.Silent, Is.False);

                channel.ToggleMuted();
                var reloaded = new ChannelSettings(level, muted, legacy);
                Assert.That(reloaded.Muted, Is.True, "Mute kept for the next session.");
                Assert.That(reloaded.Level, Is.EqualTo(ChannelSettings.RestoreLevel), "Volume kept for the next session.");
            }
            finally { Clear(); }
        }

        // NOVO: o jogo toca os WAVs das pastas Music e SFX, cada um no seu canal, com o volume com que foram mixados.
        [Test]
        public void LibraryPlaysTheProjectFiles()
        {
            var library = Resources.Load<MemoraAudioLibrary>(MemoraAudioLibrary.ResourcePath);
            Assert.That(library, Is.Not.Null, "Memora/Atualizar biblioteca de sons");
            foreach (Sfx sound in (Sfx[])Enum.GetValues(typeof(Sfx)))
            {
                AudioClip clip = library.Effect(sound);
                Assert.That(clip, Is.Not.Null, sound + ": in the library");
                AssertImported(AssetDatabase.GetAssetPath(clip), MemoraAudioExporter.EffectsFolder + "/" + sound + ".wav");
            }
            foreach (MusicTrack track in new[] { MusicTrack.Menu, MusicTrack.Board, MusicTrack.Celebration })
            {
                AudioClip clip = library.Song(track);
                Assert.That(clip, Is.Not.Null, track + ": in the library");
                AssertImported(AssetDatabase.GetAssetPath(clip), MemoraAudioExporter.MusicFolder + "/Music_" + track + ".wav");
            }
            Assert.That(library.Music.All(clip => AssetDatabase.GetAssetPath(clip).StartsWith(MemoraAudioExporter.MusicFolder + "/")), Is.True, "Música = Music folder only.");
            Assert.That(library.Effects.All(clip => AssetDatabase.GetAssetPath(clip).StartsWith(MemoraAudioExporter.EffectsFolder + "/")), Is.True, "Efeitos = SFX folder only.");
        }

        private static void AssertImported(string path, string expected)
        {
            Assert.That(path, Is.EqualTo(expected));
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.True, path + ": preloaded");
            SerializedProperty normalize = new SerializedObject(importer).FindProperty("m_Normalize");
            if (normalize != null) Assert.That(normalize.boolValue, Is.False, path + ": not normalized (keeps its mix level)");
        }

        [Test]
        public void WavExportWritesPlayableFiles()
        {
            string path = Path.Combine(Path.GetTempPath(), "memora-audio-" + Guid.NewGuid().ToString("N") + ".wav");
            try
            {
                float[] data = SoundSynth.Render(Sfx.PairFound);
                MemoraAudioExporter.WriteWav(path, data, SoundSynth.SfxRate);
                byte[] bytes = File.ReadAllBytes(path);
                Assert.That(bytes.Length, Is.EqualTo(44 + data.Length * 2));
                Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("RIFF"));
                Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 8, 4), Is.EqualTo("WAVE"));
                Assert.That(BitConverter.ToInt32(bytes, 24), Is.EqualTo(SoundSynth.SfxRate));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        // =====================================================================================================
        // In the real scenes
        // =====================================================================================================

        private string directory;
        private MenuSession session;
        // ALTERADO: antes só "int mutedBefore"; agora guarda as chaves de som do jogador (volume e mute de cada canal).
        private static readonly string[] SoundKeys =
        {
            MemoraAudio.MutedKey, MemoraAudio.MusicVolumeKey, MemoraAudio.MusicMutedKey, MemoraAudio.EffectsVolumeKey, MemoraAudio.EffectsMutedKey
        };
        private string[] soundBefore;

        [UnityTest]
        public IEnumerator MusicAndEffectsFollowTheGame()
        {
            if (!File.Exists("Assets/Scenes/MainMenu.unity")) Assert.Ignore("Gere as cenas do menu antes deste teste.");
            yield return new EnterPlayMode();
            Application.runInBackground = true;
            // The player's own choice is put back afterwards; the test plays with the sound on.
            soundBefore = SoundKeys.Select(SavedSoundKey).ToArray();
            MemoraAudio.Muted = false;
            MemoraAudio.SetVolume(SoundChannel.Music, 1f);
            MemoraAudio.SetVolume(SoundChannel.Effects, 1f);
            foreach (MenuSession existing in Resources.FindObjectsOfTypeAll<MenuSession>())
                if (existing.gameObject.scene.IsValid()) Object.Destroy(existing.gameObject);
            yield return null;
            directory = Path.Combine(Path.GetTempPath(), "MemoraAudioTests-" + Guid.NewGuid().ToString("N"));
            SceneManager.sceneLoaded += InjectSession;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitForScene("MainMenu");

            // ---- Menu: one audio object, the menu song, every button with its sound, the speaker button. ----
            Assert.That(Object.FindObjectsByType<MemoraAudio>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(MemoraAudio.CurrentMusic, Is.EqualTo(MusicTrack.Menu));
            yield return WaitUntil(() => MemoraAudio.MusicStarted, 25f, "the menu song starts");
            Assert.That(SceneButtons().All(button => button.GetComponent<UISoundHook>() != null), Is.True, "Every button has its sound.");
            // ALTERADO: o alto-falante abre o painel de som (Música e Efeitos separados) em vez de mutar tudo.
            SoundToggle toggle = Object.FindObjectsByType<SoundToggle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Single();
            Assert.That(toggle.ShowsMuted, Is.False);
            toggle.Button.onClick.Invoke();
            SoundPanel panel = toggle.Panel;
            Assert.That(panel, Is.Not.Null, "One click opens the sound panel.");
            Assert.That(panel.PercentOf(SoundChannel.Music), Is.EqualTo("100%"));

            panel.MuteButtonOf(SoundChannel.Music).onClick.Invoke();
            Assert.That(MemoraAudio.IsMuted(SoundChannel.Music) && panel.ShowsMuted(SoundChannel.Music), Is.True, "Music muted.");
            Assert.That(MemoraAudio.IsSilent(SoundChannel.Effects) || toggle.ShowsMuted, Is.False, "The effects go on: the speaker still shows sound.");
            Assert.That(MemoraAudio.MusicStarted, Is.True, "Muted music keeps its place (it never restarts).");
            Assert.That(panel.SliderOf(SoundChannel.Music).value, Is.EqualTo(1f), "Muting keeps the slider.");
            Assert.That(PlayerPrefs.GetInt(MemoraAudio.MusicMutedKey), Is.EqualTo(1), "Kept for the next session.");

            panel.SliderOf(SoundChannel.Music).value = .3f;
            Assert.That(MemoraAudio.IsMuted(SoundChannel.Music), Is.False, "Moving the slider unmutes.");
            Assert.That(MemoraAudio.Volume(SoundChannel.Music), Is.EqualTo(.3f).Within(1e-4f));
            Assert.That(panel.PercentOf(SoundChannel.Music), Is.EqualTo("30%"));

            int preview = MemoraAudio.PlayCount(SoundPanel.PreviewSound);
            panel.SliderOf(SoundChannel.Effects).value = 0f;
            Assert.That(MemoraAudio.PlayCount(SoundPanel.PreviewSound), Is.EqualTo(preview + 1), "The effects slider plays a sample.");
            Assert.That(panel.ShowsMuted(SoundChannel.Effects), Is.True, "Slider at 0: shown as muted.");
            panel.MuteButtonOf(SoundChannel.Effects).onClick.Invoke();
            Assert.That(MemoraAudio.Volume(SoundChannel.Effects), Is.EqualTo(ChannelSettings.RestoreLevel), "Unmuting at 0 goes back to 50%.");

            panel.MuteButtonOf(SoundChannel.Music).onClick.Invoke();
            panel.MuteButtonOf(SoundChannel.Effects).onClick.Invoke();
            Assert.That(MemoraAudio.Muted && toggle.ShowsMuted, Is.True, "Both channels off: the speaker shows no sound.");
            Assert.That(PlayerPrefs.GetInt(MemoraAudio.MutedKey), Is.EqualTo(1), "The old key still says \"Sem som\".");
            MemoraAudio.Muted = false;
            Assert.That(MemoraAudio.Volume(SoundChannel.Music), Is.EqualTo(.3f).Within(1e-4f), "Unmuted at its own level.");
            MemoraAudio.SetVolume(SoundChannel.Music, 1f);
            MemoraAudio.SetVolume(SoundChannel.Effects, 1f);
            yield return null;
            BoardGameplayPreview.CaptureCurrent("audio-menu-sound-panel");
            toggle.Button.onClick.Invoke();
            Assert.That(toggle.PanelOpen, Is.False, "Another click closes it.");
            yield return null;

            int confirm = MemoraAudio.PlayCount(Sfx.UiConfirm);
            Button("NewGameButton").onClick.Invoke();
            Assert.That(MemoraAudio.PlayCount(Sfx.UiConfirm), Is.EqualTo(confirm + 1), "\"Novo jogo\" rings forward.");
            yield return WaitForScene("GameSetup");

            // ---- Setup: the menu song goes on; each count plays its note. ----
            Assert.That(MemoraAudio.CurrentMusic, Is.EqualTo(MusicTrack.Menu), "The menus share one song.");
            int select = MemoraAudio.PlayCount(Sfx.Select);
            Button("PlayerCountOption_3").onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            Button("PlayerCountOption_2").onClick.Invoke();
            Assert.That(MemoraAudio.PlayCount(Sfx.Select), Is.EqualTo(select + 2));
            yield return new WaitForSecondsRealtime(.5f);
            int deal = MemoraAudio.PlayCount(Sfx.CardDeal);
            Button("StartButton").onClick.Invoke();
            yield return WaitForScene("BoardGameplay");

            // ---- Board: its own song, the cards dealt, flips, a pair, a miss and the turn passing. ----
            Assert.That(MemoraAudio.CurrentMusic, Is.EqualTo(MusicTrack.Board));
            var controller = Object.FindAnyObjectByType<BoardGameplayController>();
            MemoryChallenge challenge = controller.Challenge;
            yield return WaitUntil(() => controller.UI.ChallengeVisible && !controller.IsTransitioning && !challenge.IsResolving, 15f, "first challenge");
            Assert.That(MemoraAudio.PlayCount(Sfx.CardDeal), Is.GreaterThan(deal), "The grid is dealt with its sound.");
            yield return WaitUntil(() => MemoraAudio.MusicStarted, 25f, "the board song starts");

            int flips = MemoraAudio.PlayCount(Sfx.CardFlip), found = MemoraAudio.PlayCount(Sfx.PairFound);
            int[] pair = Pairs(challenge).First();
            Click(challenge, pair[0]);
            yield return WaitUntil(() => !challenge.IsResolving, 5f, "first card");
            Click(challenge, pair[1]);
            Assert.That(MemoraAudio.PlayCount(Sfx.CardFlip), Is.EqualTo(flips + 2), "Each card turns with a swish.");
            Assert.That(MemoraAudio.PlayCount(Sfx.PairFound), Is.EqualTo(found + 1), "A pair rings.");
            yield return WaitUntil(() => !challenge.IsResolving, 5f, "pair found");

            int missed = MemoraAudio.PlayCount(Sfx.PairMissed), back = MemoraAudio.PlayCount(Sfx.CardFlipBack), turn = MemoraAudio.PlayCount(Sfx.TurnChange);
            int[] open = challenge.Session.Cards.Select((card, index) => new { card, index }).Where(item => !item.card.IsMatched).Select(item => item.index).ToArray();
            int other = open.First(i => challenge.Session.Cards[i].Data.AssociationId != challenge.Session.Cards[open[0]].Data.AssociationId);
            Click(challenge, open[0]);
            yield return WaitUntil(() => !challenge.IsResolving, 5f, "first card of the miss");
            Click(challenge, other);
            Assert.That(MemoraAudio.PlayCount(Sfx.PairMissed), Is.EqualTo(missed + 1), "A miss sounds gentle.");
            yield return WaitUntil(() => MemoraAudio.PlayCount(Sfx.CardFlipBack) > back, 5f, "cards turned back");
            yield return WaitUntil(() => MemoraAudio.PlayCount(Sfx.TurnChange) > turn, 5f, "the turn passes with a chime");

            // ---- Pause: its sound, the music lowered, the speaker in the header; resume brings it back. ----
            yield return WaitUntil(() => controller.UI.ChallengeVisible && !controller.IsTransitioning && !challenge.IsResolving, 15f, "second player's challenge");
            int pause = MemoraAudio.PlayCount(Sfx.Pause), resume = MemoraAudio.PlayCount(Sfx.Resume);
            Button("PauseButton").onClick.Invoke();
            Assert.That(MemoraAudio.PlayCount(Sfx.Pause), Is.EqualTo(pause + 1));
            Assert.That(MemoraAudio.Ducked, Is.True, "The music steps back under the pause card.");
            yield return new WaitForSecondsRealtime(.5f);
            SoundToggle pauseToggle = Object.FindObjectsByType<SoundToggle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Single();
            Assert.That(pauseToggle.transform.parent.name, Is.EqualTo("Header"), "The speaker sits in the pause header.");
            AssertInside(pauseToggle.transform as RectTransform, pauseToggle.transform.parent as RectTransform);
            BoardGameplayPreview.CaptureCurrent("audio-pause-speaker");
            // NOVO: o mesmo painel de som na pausa, por cima do cartão e dentro da tela.
            pauseToggle.Button.onClick.Invoke();
            Assert.That(pauseToggle.Panel, Is.Not.Null, "The sound panel opens in the pause menu too.");
            yield return null;
            AssertInside(pauseToggle.Panel.transform.Find("Card") as RectTransform, pauseToggle.Panel.transform as RectTransform);
            BoardGameplayPreview.CaptureCurrent("audio-pause-sound-panel");
            pauseToggle.ClosePanel();
            yield return null;
            Button("ResumeButton").onClick.Invoke();
            Assert.That(MemoraAudio.PlayCount(Sfx.Resume), Is.EqualTo(resume + 1));
            Assert.That(MemoraAudio.Ducked, Is.False);

            // ---- A whole challenge: its fanfare, then the piece hops with a step on the scale. ----
            int complete = MemoraAudio.PlayCount(Sfx.ChallengeComplete), step = MemoraAudio.PlayCount(Sfx.PieceStep), land = MemoraAudio.PlayCount(Sfx.PieceLand);
            yield return new WaitForSecondsRealtime(.3f);
            foreach (int[] next in Pairs(challenge))
            {
                yield return WaitUntil(() => !challenge.IsResolving, 5f, "ready");
                Click(challenge, next[0]);
                yield return WaitUntil(() => !challenge.IsResolving, 5f, "flip");
                Click(challenge, next[1]);
            }
            yield return WaitUntil(() => MemoraAudio.PlayCount(Sfx.ChallengeComplete) > complete, 8f, "challenge complete");
            yield return WaitUntil(() => MemoraAudio.PlayCount(Sfx.PieceStep) > step, 8f, "the piece hops");
            Assert.That(MemoraAudio.PlayCount(Sfx.PieceLand), Is.GreaterThan(land), "It lands with a wooden tok.");

            // ---- The end: the fanfare over silence, then the celebration song. ----
            int victory = MemoraAudio.PlayCount(Sfx.Victory);
            MemoraAudio.PlaySting(Sfx.Victory, MusicTrack.Celebration);
            Assert.That(MemoraAudio.PlayCount(Sfx.Victory), Is.EqualTo(victory + 1));
            Assert.That(MemoraAudio.CurrentMusic, Is.EqualTo(MusicTrack.None), "The fanfare plays alone.");
            yield return WaitUntil(() => MemoraAudio.CurrentMusic == MusicTrack.Celebration && MemoraAudio.MusicStarted, 8f, "the celebration song follows");
            yield return new ExitPlayMode();
        }

        // =====================================================================================================
        // Helpers
        // =====================================================================================================

        private static int[][] Pairs(MemoryChallenge challenge)
            => challenge.Session.Cards.Select((card, index) => new { card, index }).Where(item => !item.card.IsMatched)
                .GroupBy(item => item.card.Data.AssociationId).Select(group => group.Select(item => item.index).ToArray()).ToArray();

        private static void Click(MemoryChallenge challenge, int sessionIndex)
            => Assert.That(challenge.TrySelect(challenge.SlotOf(sessionIndex)), Is.True, "card " + sessionIndex);

        private static Button[] SceneButtons()
        {
            Scene scene = SceneManager.GetActiveScene();
            return Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(button => button.gameObject.scene == scene).ToArray();
        }

        private static Button Button(string name) => SceneButtons().First(button => button.name == name);

        private static void AssertInside(RectTransform inner, RectTransform outer)
        {
            var a = new Vector3[4];
            var b = new Vector3[4];
            inner.GetWorldCorners(a);
            outer.GetWorldCorners(b);
            Assert.That(a[0].x >= b[0].x - .5f && a[0].y >= b[0].y - .5f && a[2].x <= b[2].x + .5f && a[2].y <= b[2].y + .5f, Is.True,
                inner.name + " inside " + outer.name);
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Tempo esgotado: " + what);
                yield return null;
            }
        }

        private IEnumerator WaitForScene(string scene)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != scene || session == null || session.Loader.IsLoading)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("A tela não abriu: " + scene + "; atual=" + SceneManager.GetActiveScene().name);
                yield return null;
            }
            yield return null;
        }

        private void InjectSession(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu" || session != null) return;
            MenuSceneEntry entry = scene.GetRootGameObjects().Select(root => root.GetComponent<MenuSceneEntry>()).First(item => item != null);
            var serialized = new SerializedObject(entry);
            session = Object.Instantiate((MenuSession)serialized.FindProperty("sessionPrefab").objectReferenceValue);
            session.ConfigurePersistence(new SaveManager(directory));
            session.BindScreen(entry);
            SceneManager.sceneLoaded -= InjectSession;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            SceneManager.sceneLoaded -= InjectSession;
            if (Application.isPlaying) yield return new ExitPlayMode();
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory)) Directory.Delete(directory, true);
            if (soundBefore != null) RestoreSoundKeys(soundBefore);   // ALTERADO
            soundBefore = null;
            session = null;
            directory = null;
        }

        // NOVO: o valor salvo de uma chave de som (null = não existia), para devolver ao jogador depois do teste.
        private static string SavedSoundKey(string key)
        {
            if (!PlayerPrefs.HasKey(key)) return null;
            return key.EndsWith(".Volume") ? PlayerPrefs.GetFloat(key).ToString("R", System.Globalization.CultureInfo.InvariantCulture) : PlayerPrefs.GetInt(key).ToString();
        }

        private static void RestoreSoundKeys(string[] values)
        {
            for (int i = 0; i < SoundKeys.Length; i++)
            {
                string key = SoundKeys[i], value = values[i];
                if (value == null) PlayerPrefs.DeleteKey(key);
                else if (key.EndsWith(".Volume")) PlayerPrefs.SetFloat(key, float.Parse(value, System.Globalization.CultureInfo.InvariantCulture));
                else PlayerPrefs.SetInt(key, int.Parse(value));
            }
            PlayerPrefs.Save();
        }
    }
}
