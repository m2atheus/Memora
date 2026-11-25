using System;
using System.Collections.Generic;
using System.Globalization;

namespace Memora.Audio
{
    /// <summary>Sound effects of the game (see <see cref="SoundSynth"/> for how each one sounds).</summary>
    public enum Sfx
    {
        UiHover, UiClick, UiBack, UiConfirm,
        Select, PiecePick,
        CardDeal, CardFlip, CardFlipBack, PairFound, PairMissed, ChallengeComplete, EmptyCard,
        SpecialReveal, SpecialForward, SpecialBack, SpecialSkip, Shuffle,
        PieceStep, PieceLand, TurnChange, Arrival, Victory, NewRecord,
        Pause, Resume, Withdraw
    }

    /// <summary>Looping music of each moment: menus, the board and the final celebration.</summary>
    public enum MusicTrack { None, Menu, Board, Celebration }

    /// <summary>
    /// Every sound of Memória em Equipe, drawn by code (no recorded files): a small synthesizer with the warm, wooden
    /// and sparkly palette of a cheerful classroom game. Marimba and music-box tones, soft bells, bubble pops, paper
    /// swishes for the cards and a wooden "tok" for the pieces; the three songs are composed here note by note
    /// (major keys, gentle tempo) and rendered as seamless loops (notes that ring past the end wrap to the start).
    /// Pure C# (System.Math only, no Unity calls), deterministic, safe to run on a worker thread.
    /// </summary>
    public static class SoundSynth
    {
        public const int SfxRate = 44100;
        public const int MusicRate = 32000;
        private const double TwoPi = Math.PI * 2.0;

        /// <summary>Semitones of the major scale (degree 0 = the root), extended over the octaves.</summary>
        public static int MajorDegree(int degree)
        {
            int[] steps = { 0, 2, 4, 5, 7, 9, 11 };
            int octave = (int)Math.Floor(degree / 7.0);
            return octave * 12 + steps[degree - octave * 7];
        }

        public static double Frequency(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

        // =============================================================================================================
        // Sound effects
        // =============================================================================================================

        /// <summary>Peak level each effect is normalised to (their loudness relative to each other).</summary>
        public static float Level(Sfx sound)
        {
            switch (sound)
            {
                case Sfx.UiHover: return .2f;
                case Sfx.UiClick: case Sfx.UiBack: return .5f;
                case Sfx.CardFlip: return .45f;
                case Sfx.CardFlipBack: return .36f;
                case Sfx.CardDeal: return .42f;
                case Sfx.PairMissed: case Sfx.Pause: case Sfx.Resume: case Sfx.Withdraw: case Sfx.EmptyCard: return .5f;
                case Sfx.PieceLand: return .5f;
                case Sfx.Victory: return .85f;
                case Sfx.Arrival: case Sfx.ChallengeComplete: return .78f;
                default: return .62f;
            }
        }

        /// <summary>Renders one effect (mono, <see cref="SfxRate"/>), normalised to its <see cref="Level"/>.</summary>
        public static float[] Render(Sfx sound)
        {
            var t = new Track(SfxRate, Duration(sound), false);
            var rng = new Rng(0x9E3779B9u ^ (uint)((int)sound * 7919 + 17));
            switch (sound)
            {
                case Sfx.UiHover:
                    t.Add(0, .12, Marimba(t.Rate, Frequency(84), .9, .22));
                    break;
                case Sfx.UiClick:
                    t.Add(0, .1, Pop(t.Rate, 380, 1150, .045, 1));
                    t.Add(.004, .3, Marimba(t.Rate, Frequency(79), .45, .35));
                    break;
                case Sfx.UiBack:
                    t.Add(0, .1, Pop(t.Rate, 950, 360, .05, 1));
                    t.Add(.006, .3, Marimba(t.Rate, Frequency(72), .45, .35));
                    break;
                case Sfx.UiConfirm:
                    t.Add(0, .1, Pop(t.Rate, 400, 1200, .045, .8));
                    t.Add(.0, .6, Marimba(t.Rate, Frequency(79), .7, .6));
                    t.Add(.085, .7, Marimba(t.Rate, Frequency(84), .8, .7));
                    t.Add(.085, .7, Bell(t.Rate, Frequency(96), .18, .5));
                    break;
                case Sfx.Select:
                    t.Add(0, .08, Pop(t.Rate, 500, 1100, .035, .45));
                    t.Add(.002, .5, Marimba(t.Rate, Frequency(72), .9, .6));
                    t.Add(.002, .5, Bell(t.Rate, Frequency(84), .2, .4));
                    break;
                case Sfx.PiecePick:
                    t.Add(0, .2, Slide(t.Rate, 330, 760, .13, .7, .03, 9, .02, .16));
                    t.Add(.1, .6, Marimba(t.Rate, Frequency(84), .75, .6));
                    t.Add(.1, .6, Bell(t.Rate, Frequency(91), .2, .45));
                    break;
                case Sfx.CardDeal:
                    for (int i = 0; i < 8; i++)
                        t.Add(i * .042 + rng.Next() * .006, .08, Swish(t.Rate, rng, 2600 + 500 * rng.Next(), 3400, .004, .018, .9 - i * .05));
                    break;
                case Sfx.CardFlip:
                    // A soft, warm "fwup" of thick card (no bright hiss, no high tick) landing with a gentle tap.
                    t.Add(0, .14, SoftSwish(t.Rate, rng, 650, 1500, .01, .04, 1));
                    t.Add(.055, .1, Tone(t.Rate, 420, .16, .012));
                    t.Add(.05, .12, Tone(t.Rate, 165, .45, .03));
                    break;
                case Sfx.CardFlipBack:
                    t.Add(0, .13, SoftSwish(t.Rate, rng, 1300, 600, .01, .035, 1));
                    t.Add(.045, .12, Tone(t.Rate, 150, .45, .028));
                    break;
                case Sfx.PairFound:
                    t.Add(0, .9, Marimba(t.Rate, Frequency(72), .9, .9));
                    t.Add(.09, .9, Marimba(t.Rate, Frequency(79), 1, .9));
                    t.Add(.09, 1, Bell(t.Rate, Frequency(88), .3, .8));
                    Sparkle(t, rng, .17, 3, new[] { 96, 100, 103, 108 }, .12);
                    break;
                case Sfx.PairMissed:
                    t.Add(0, .7, Marimba(t.Rate, Frequency(64), .8, .8));
                    t.Add(.17, .8, Marimba(t.Rate, Frequency(60), .8, .9));
                    break;
                case Sfx.ChallengeComplete:
                {
                    int[] arpeggio = { 72, 76, 79, 84, 88 };
                    for (int i = 0; i < arpeggio.Length; i++) t.Add(i * .07, 1, Marimba(t.Rate, Frequency(arpeggio[i]), .75 + i * .05, .9));
                    t.Add(.35, 1.2, Bell(t.Rate, Frequency(84), .45, 1.2));
                    t.Add(.35, 1.2, Bell(t.Rate, Frequency(91), .3, 1.1));
                    Sparkle(t, rng, .42, 6, new[] { 96, 98, 100, 103, 105, 108 }, .1);
                    break;
                }
                case Sfx.EmptyCard:
                    t.Add(0, .35, Puff(t.Rate, rng, 900, .012, .12, .7));
                    t.Add(.04, .4, Slide(t.Rate, 560, 300, .28, .45, .0, 0, .015, .1));
                    t.Add(.12, .6, Celesta(t.Rate, Frequency(67), .25, .6));
                    break;
                case Sfx.SpecialReveal:
                {
                    int[] notes = { 84, 86, 88, 91, 93, 96, 98, 100, 103, 105 };
                    for (int i = 0; i < notes.Length; i++) t.Add(i * .045, .7, Bell(t.Rate, Frequency(notes[i]), .28 - i * .012, .5));
                    t.Add(0, 1.05, Shimmer(t.Rate, Frequency(84), 1.0, .14));
                    break;
                }
                case Sfx.SpecialForward:
                    t.Add(0, .62, Slide(t.Rate, 520, 1250, .45, .55, .012, 7, .03, .12));
                    for (int i = 0; i < 4; i++) t.Add(.5 + i * .075, .6, Marimba(t.Rate, Frequency(new[] { 72, 76, 79, 84 }[i]), .7, .6));
                    break;
                case Sfx.SpecialBack:
                    t.Add(0, .7, Slide(t.Rate, 1100, 420, .55, .55, .012, 7, .03, .14));
                    t.Add(.6, .6, Marimba(t.Rate, Frequency(67), .6, .7));
                    t.Add(.72, .7, Marimba(t.Rate, Frequency(60), .6, .8));
                    break;
                case Sfx.SpecialSkip:
                    t.Add(0, .85, Boing(t.Rate, 270, .8));
                    break;
                case Sfx.Shuffle:
                {
                    // A riffle: quick paper flicks that speed up and slow down across the cards' slide.
                    double time = 0;
                    for (int i = 0; i < 16; i++)
                    {
                        double gap = .028 + .03 * Math.Abs(i - 8) / 8.0;
                        t.Add(time, .07, Swish(t.Rate, rng, 2400 + 900 * rng.Next(), 3600, .003, .014, .55 + .4 * Math.Sin(Math.PI * i / 15.0)));
                        time += gap;
                    }
                    t.Add(0, .75, Whoosh(t.Rate, rng, 500, 2400, .72, .35));
                    break;
                }
                case Sfx.PieceStep:
                    t.Add(0, .9, Marimba(t.Rate, Frequency(72), .9, .75));
                    break;
                case Sfx.PieceLand:
                    t.Add(0, .12, WoodBlock(t.Rate, 620, .9));
                    t.Add(0, .14, Tone(t.Rate, 150, .55, .05));
                    break;
                case Sfx.TurnChange:
                    t.Add(0, .9, Celesta(t.Rate, Frequency(79), .8, .8));
                    t.Add(0, .9, Marimba(t.Rate, Frequency(67), .35, .6));
                    t.Add(.2, 1, Celesta(t.Rate, Frequency(84), .9, .9));
                    t.Add(.2, 1, Marimba(t.Rate, Frequency(72), .35, .7));
                    break;
                case Sfx.Arrival:
                {
                    int[] rise = { 67, 72, 76, 79 };
                    for (int i = 0; i < rise.Length; i++) t.Add(i * .1, .7, Marimba(t.Rate, Frequency(rise[i]), .8, .7));
                    DrumRoll(t, rng, 0, .4, .35);
                    foreach (int note in new[] { 84, 88, 91 }) t.Add(.42, 1.6, Bell(t.Rate, Frequency(note), .32, 1.3));
                    foreach (int note in new[] { 60, 64, 67, 72 }) t.Add(.42, 1.55, Pad(t.Rate, Frequency(note), .16, .9, .03, .5));
                    t.Add(.42, 1.2, Crash(t.Rate, rng, .22, .7));
                    t.Add(.42, .5, Tone(t.Rate, 98, .6, .14));
                    Sparkle(t, rng, .55, 7, new[] { 96, 100, 103, 108, 112 }, .1);
                    break;
                }
                case Sfx.Victory:
                {
                    // "Ta-da-da-DAAA!": three quick notes and a long major chord, with a roll, a cymbal and sparkles.
                    double[] at = { 0, .13, .26 };
                    foreach (double start in at)
                    {
                        t.Add(start, .2, Brass(t.Rate, Frequency(79), .5, .1));
                        t.Add(start, .4, Marimba(t.Rate, Frequency(79), .5, .4));
                    }
                    DrumRoll(t, rng, 0, .4, .3);
                    foreach (int note in new[] { 72, 76, 79, 84 }) t.Add(.4, 2.2, Brass(t.Rate, Frequency(note), .28, 1.5));
                    t.Add(.4, 1.6, Marimba(t.Rate, Frequency(84), .8, 1.2));
                    foreach (int note in new[] { 48, 60, 64, 67 }) t.Add(.4, 2.3, Pad(t.Rate, Frequency(note), .14, 1.6, .02, .6));
                    t.Add(.4, 1.8, Crash(t.Rate, rng, .3, 1.1));
                    t.Add(.4, .6, Tone(t.Rate, 82, .8, .18));
                    foreach (int note in new[] { 96, 100, 103 }) t.Add(.45, 2, Bell(t.Rate, Frequency(note), .2, 1.4));
                    Sparkle(t, rng, .6, 10, new[] { 96, 98, 100, 103, 105, 108, 112 }, .09);
                    break;
                }
                case Sfx.NewRecord:
                {
                    int[] notes = { 79, 84, 86, 88, 91, 96, 100, 103 };
                    for (int i = 0; i < notes.Length; i++) t.Add(i * .04, .8, Bell(t.Rate, Frequency(notes[i]), .26, .6));
                    foreach (int note in new[] { 96, 100, 103 }) t.Add(.34, 1.2, Bell(t.Rate, Frequency(note), .3, 1.1));
                    t.Add(.34, 1.2, Shimmer(t.Rate, Frequency(96), 1.1, .1));
                    Sparkle(t, rng, .4, 6, new[] { 103, 108, 110, 112 }, .08);
                    break;
                }
                case Sfx.Pause:
                    t.Add(0, .5, Marimba(t.Rate, Frequency(79), .7, .5));
                    t.Add(.09, .6, Marimba(t.Rate, Frequency(72), .8, .6));
                    break;
                case Sfx.Resume:
                    t.Add(0, .5, Marimba(t.Rate, Frequency(72), .7, .5));
                    t.Add(.09, .6, Marimba(t.Rate, Frequency(79), .8, .6));
                    break;
                case Sfx.Withdraw:
                {
                    int[] fall = { 67, 64, 62, 60 };
                    for (int i = 0; i < fall.Length; i++) t.Add(i * .18, 1, Marimba(t.Rate, Frequency(fall[i]), .8, i == 3 ? 1.2 : .8));
                    t.Add(.54, .9, Pad(t.Rate, Frequency(48), .2, .5, .05, .3));
                    break;
                }
            }
            return t.Finish(Level(sound));
        }

        /// <summary>Length in seconds of each effect (the clip, tails included).</summary>
        public static double Duration(Sfx sound)
        {
            switch (sound)
            {
                case Sfx.UiHover: return .12;
                case Sfx.UiClick: case Sfx.UiBack: return .3;
                case Sfx.UiConfirm: return .8;
                case Sfx.Select: return .5;
                case Sfx.PiecePick: return .7;
                case Sfx.CardDeal: return .45;
                case Sfx.CardFlip: return .18;
                case Sfx.CardFlipBack: return .17;
                case Sfx.PairFound: return 1;
                case Sfx.PairMissed: return .95;
                case Sfx.ChallengeComplete: return 1.6;
                case Sfx.EmptyCard: return .75;
                case Sfx.SpecialReveal: return 1.1;
                case Sfx.SpecialForward: return 1.15;
                case Sfx.SpecialBack: return 1.35;
                case Sfx.SpecialSkip: return .85;
                case Sfx.Shuffle: return .8;
                case Sfx.PieceStep: return .9;
                case Sfx.PieceLand: return .15;
                case Sfx.TurnChange: return 1.2;
                case Sfx.Arrival: return 2.1;
                case Sfx.Victory: return 2.75;
                case Sfx.NewRecord: return 1.55;
                case Sfx.Pause: case Sfx.Resume: return .7;
                case Sfx.Withdraw: return 1.65;
                default: return 1;
            }
        }

        // =============================================================================================================
        // Music
        // =============================================================================================================

        private struct Chord
        {
            public readonly int Bass;
            public readonly int[] Pad;
            public Chord(int bass, params int[] pad) { Bass = bass; Pad = pad; }
        }

        private static readonly Dictionary<string, Chord> Chords = new Dictionary<string, Chord>
        {
            ["C"] = new Chord(48, 60, 64, 67),
            ["Am"] = new Chord(45, 57, 60, 64),
            ["F"] = new Chord(41, 57, 60, 65),
            ["G"] = new Chord(43, 59, 62, 67),
            ["Dm"] = new Chord(50, 57, 62, 65),
            ["Em"] = new Chord(52, 59, 64, 67),
            ["Bb"] = new Chord(46, 58, 62, 65),
            ["C7"] = new Chord(48, 58, 60, 64),
        };

        /// <summary>Exact loop length of a track in samples (whole bars at <see cref="MusicRate"/>).</summary>
        public static int MusicLength(MusicTrack track)
        {
            Song song = SongOf(track);
            return song == null ? 0 : (int)Math.Round(song.Bars * 4 * 60.0 / song.Bpm * MusicRate);
        }

        /// <summary>Renders a song as a seamless loop (mono, <see cref="MusicRate"/>), peak .85.</summary>
        public static float[] RenderMusic(MusicTrack track)
        {
            Song song = SongOf(track);
            if (song == null) return new float[0];
            var t = new Track(MusicRate, 0, true, MusicLength(track));
            double beat = 60.0 / song.Bpm;
            var rng = new Rng(0x51ED27u + (uint)track * 101u);
            for (int bar = 0; bar < song.Bars; bar++)
            {
                Chord chord = Chords[song.Chords[bar % song.Chords.Length]];
                double barStart = bar * 4 * beat;
                // Pad: the chord held through the bar, soft and warm.
                foreach (int note in chord.Pad) t.Add(barStart, 4 * beat + .6, Pad(t.Rate, Frequency(note), song.PadLevel, 4 * beat, .35, .5));
                // Bass: bouncy pizzicato on the root and the fifth.
                foreach (var (at, interval, velocity) in song.BassPattern)
                    t.Add(barStart + at * beat + rng.Next() * .004, beat * 1.2, Bass(t.Rate, Frequency(chord.Bass + interval), song.BassLevel * velocity, beat * .9));
                // Marimba: the chord broken in eighth notes.
                if (song.ArpLevel > 0)
                {
                    int[] tones = { chord.Pad[0], chord.Pad[1], chord.Pad[2], chord.Pad[0] + 12 };
                    for (int i = 0; i < 8; i++)
                    {
                        int note = tones[song.ArpPattern[i % song.ArpPattern.Length]] + 12;
                        double accent = i % 2 == 0 ? 1 : .72;
                        t.Add(barStart + i * beat * .5 + rng.Next() * .005, 1.2, Marimba(t.Rate, Frequency(note), song.ArpLevel * accent * (1 + rng.Next() * .08), .55));
                    }
                }
                // Off-beat chords: the chord an octave up, short and crisp, on the "and" of every beat.
                if (song.StabLevel > 0)
                    for (int i = 0; i < 4; i++)
                        foreach (int note in chord.Pad)
                            t.Add(barStart + (i + .5) * beat + rng.Next() * .003, .5, Marimba(t.Rate, Frequency(note + 12), song.StabLevel * (i % 2 == 1 ? 1 : .85), .32));
                // Light percussion.
                for (int i = 0; i < 8 && song.ShakerLevel > 0; i++)
                    t.Add(barStart + i * beat * .5, .08, Shaker(t.Rate, rng, song.ShakerLevel * (i % 2 == 1 ? 1 : .6)));
                if (song.KickLevel > 0)
                    for (int i = 0; i < 4; i += 2) t.Add(barStart + i * beat, .3, Kick(t.Rate, song.KickLevel));
                if (song.ClapLevel > 0)
                    for (int i = 1; i < 4; i += 2) t.Add(barStart + i * beat, .2, Clap(t.Rate, rng, song.ClapLevel));
            }
            // Melody: music box (celesta), doubled by a soft bell or marimba.
            foreach (MelodyNote note in song.Melody)
            {
                double start = (note.Bar * 4 + note.Beat) * beat + rng.Next() * .004;
                double length = note.Length * beat;
                double velocity = song.MelodyLevel * (.92 + .08 * rng.Next());
                t.Add(start, Math.Max(1.4, length + 1.1), Celesta(t.Rate, Frequency(note.Midi), velocity, Math.Max(.55, Math.Min(1.4, length))));
                if (song.DoubleLevel > 0)
                    t.Add(start, 1.2, song.DoubleWithBell ? Bell(t.Rate, Frequency(note.Midi + 12), song.DoubleLevel, .5)
                        : Marimba(t.Rate, Frequency(note.Midi), song.DoubleLevel, .6));
            }
            return t.Finish(.85f);
        }

        private struct MelodyNote
        {
            public int Bar; public double Beat, Length; public int Midi;
        }

        private sealed class Song
        {
            public double Bpm;
            public int Bars;
            public string[] Chords;
            public List<MelodyNote> Melody;
            public (double at, int interval, double velocity)[] BassPattern;
            public int[] ArpPattern = { 0, 1, 2, 1, 3, 2, 1, 2 };
            public double PadLevel = .07, BassLevel = .42, ArpLevel = .16, MelodyLevel = .5, DoubleLevel, ShakerLevel, KickLevel, ClapLevel;
            /// <summary>Short marimba chords on the off-beats (0 = none): the bouncy "upbeat" of a cheerful tune.</summary>
            public double StabLevel;
            public bool DoubleWithBell;
        }

        /// <summary>Melody written bar by bar: "beat:length:midi" separated by spaces.</summary>
        private static List<MelodyNote> Melody(params string[] bars)
        {
            var notes = new List<MelodyNote>();
            for (int bar = 0; bar < bars.Length; bar++)
                foreach (string item in bars[bar].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = item.Split(':');
                    notes.Add(new MelodyNote
                    {
                        Bar = bar,
                        Beat = double.Parse(parts[0], CultureInfo.InvariantCulture),
                        Length = double.Parse(parts[1], CultureInfo.InvariantCulture),
                        Midi = int.Parse(parts[2], CultureInfo.InvariantCulture)
                    });
                }
            return notes;
        }

        private static Song SongOf(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Menu:
                    // "Vamos jogar?": C major, 118 BPM, a lively tune for the menus: a bouncing bass, claps on 2 and 4
                    // and short marimba chords on the off-beats under the music-box melody.
                    return new Song
                    {
                        Bpm = 118, Bars = 16,
                        Chords = new[] { "C", "Am", "F", "G", "C", "Am", "Dm", "G", "F", "G", "Em", "Am", "F", "G", "C", "G" },
                        BassPattern = new[] { (0.0, 0, 1.0), (0.5, 12, .45), (1.0, 7, .75), (1.5, 12, .45), (2.0, 0, .9), (2.5, 12, .45), (3.0, 7, .75), (3.5, 12, .5) },
                        ArpLevel = 0, StabLevel = .085, DoubleLevel = .12, ShakerLevel = .06, KickLevel = .36, ClapLevel = .13,
                        Melody = Melody(
                            "0:1:76 1:.5:79 1.5:.5:76 2:1:72 3:1:74",
                            "0:1.5:76 1.5:.5:72 2:2:69",
                            "0:1:77 1:.5:81 1.5:.5:77 2:1:72 3:1:77",
                            "0:1.5:79 1.5:.5:77 2:.5:76 2.5:.5:74 3:1:71",
                            "0:1:76 1:.5:79 1.5:.5:76 2:1:84 3:1:79",
                            "0:1:81 1:.5:79 1.5:.5:76 2:2:72",
                            "0:.5:74 .5:.5:77 1:1:81 2:.5:79 2.5:.5:77 3:1:74",
                            "0:1:71 1:1:74 2:2:79",
                            "0:1.5:81 1.5:.5:79 2:1:77 3:1:72",
                            "0:.5:74 .5:.5:76 1:.5:77 1.5:1.5:79",
                            "0:1:79 1:.5:76 1.5:.5:71 2:1:76 3:1:79",
                            "0:1.5:81 1.5:.5:84 2:1:81 3:1:76",
                            "0:.5:77 .5:.5:79 1:1:81 2:1:84 3:1:81",
                            "0:1:79 1:.5:83 1.5:.5:81 2:1:79 3:1:74",
                            "0:.5:76 .5:.5:74 1:.5:72 1.5:.5:76 2:1.5:79 3.5:.5:76",
                            "0:1:74 1:1:71 2:.5:67 2.5:.5:69 3:.5:71 3.5:.5:74")
                    };
                case MusicTrack.Board:
                    // On the board: F major, 84 BPM, calm and airy so the team can think.
                    return new Song
                    {
                        Bpm = 84, Bars = 16,
                        Chords = new[] { "F", "Dm", "Bb", "C", "F", "Am", "Bb", "C", "Dm", "Bb", "F", "C", "Bb", "C7", "F", "C" },
                        BassPattern = new[] { (0.0, 0, 1.0), (2.0, 7, .7) },
                        ArpPattern = new[] { 0, 2, 1, 2, 3, 2, 1, 2 },
                        PadLevel = .075, BassLevel = .36, ArpLevel = .12, MelodyLevel = .42, ShakerLevel = .025,
                        DoubleLevel = .07, DoubleWithBell = true,
                        Melody = Melody(
                            "0:1:72 1:1:77 2:2:81",
                            "0:1:81 1:1:77 2:2:74",
                            "0:1:74 1:1:77 2:1.5:82 3.5:.5:81",
                            "0:2:79 2:1:76 3:1:72",
                            "0:1:77 1:1:81 2:2:84",
                            "0:1:84 1:1:81 2:2:76",
                            "0:1:77 1:1:74 2:1:70 3:1:74",
                            "0:3:72",
                            "0:1:74 1:1:77 2:2:81",
                            "0:1.5:82 1.5:.5:81 2:2:77",
                            "0:1:81 1:1:79 2:1:77 3:1:72",
                            "0:1:76 1:1:79 2:2:84",
                            "0:1.5:86 1.5:.5:84 2:1:82 3:1:77",
                            "0:1:79 1:1:76 2:1:79 3:1:82",
                            "0:2:81 2:2:77",
                            "0:1:76 1:1:74 2:2:72")
                    };
                case MusicTrack.Celebration:
                    // The final screen: C major, 116 BPM, claps and bells.
                    return new Song
                    {
                        Bpm = 116, Bars = 8,
                        Chords = new[] { "C", "F", "G", "C", "Am", "F", "G", "C" },
                        BassPattern = new[] { (0.0, 0, 1.0), (1.0, 12, .55), (1.5, 7, .7), (2.0, 0, .9), (3.0, 7, .7), (3.5, 12, .5) },
                        PadLevel = .06, ArpLevel = .1, MelodyLevel = .5, DoubleLevel = .12, DoubleWithBell = true,
                        ShakerLevel = .05, KickLevel = .34, ClapLevel = .16,
                        Melody = Melody(
                            "0:.5:72 .5:.5:76 1:.5:79 1.5:1:84 2.5:.5:79 3:1:84",
                            "0:1:81 1:.5:77 1.5:.5:81 2:1:84 3:1:81",
                            "0:.5:79 .5:.5:83 1:1:86 2:.5:83 2.5:.5:79 3:1:74",
                            "0:1.5:76 1.5:.5:79 2:2:84",
                            "0:1:81 1:.5:84 1.5:.5:81 2:1:76 3:1:72",
                            "0:.5:77 .5:.5:81 1:1:84 2:1:81 3:1:77",
                            "0:.5:79 .5:.5:81 1:.5:83 1.5:.5:86 2:1:83 3:1:79",
                            "0:2:84 2:1:79 3:.5:74 3.5:.5:71")
                    };
                default: return null;
            }
        }

        // =============================================================================================================
        // Instruments (each returns the sample at local time t, in seconds, for one note)
        // =============================================================================================================

        private static double Attack(double t, double seconds) => t >= seconds ? 1 : t / seconds;

        /// <summary>Wooden bar: the fundamental, the bright 3.93x overtone of a marimba and a short mallet tick.</summary>
        private static Func<double, double> Marimba(int rate, double f, double amp, double decay)
        {
            double tau = .42 * Math.Sqrt(Clamp(523.25 / f, .35, 2.5)) * decay;
            double second = f * 3.932 < rate * .45 ? .3 : 0, third = f * 9.24 < rate * .45 ? .06 : 0;
            return t => amp * Attack(t, .0015) * (Math.Exp(-t / tau) * Math.Sin(TwoPi * f * t)
                + second * Math.Exp(-t / (tau * .16)) * Math.Sin(TwoPi * f * 3.932 * t)
                + third * Math.Exp(-t / .01) * Math.Sin(TwoPi * f * 9.24 * t));
        }

        /// <summary>Music box / celesta: a pure, sweet tone with a few soft harmonics.</summary>
        private static Func<double, double> Celesta(int rate, double f, double amp, double decay)
        {
            double h4 = f * 4.2 < rate * .45 ? .05 : 0;
            return t => amp * Attack(t, .002) * (Math.Exp(-t / (.9 * decay)) * Math.Sin(TwoPi * f * t)
                + .26 * Math.Exp(-t / (.32 * decay)) * Math.Sin(TwoPi * 2 * f * t)
                + .07 * Math.Exp(-t / .14) * Math.Sin(TwoPi * 3 * f * t)
                + h4 * Math.Exp(-t / .04) * Math.Sin(TwoPi * 4.2 * f * t));
        }

        /// <summary>Glockenspiel bell (inharmonic partials of a metal bar).</summary>
        private static Func<double, double> Bell(int rate, double f, double amp, double decay)
        {
            double[] ratio = { 1, 2.756, 5.404, 8.933 }, gain = { 1, .42, .2, .09 }, tau = { 1.1, .42, .2, .1 };
            for (int i = 0; i < ratio.Length; i++) if (f * ratio[i] > rate * .45) gain[i] = 0;
            return t =>
            {
                double sum = 0;
                for (int i = 0; i < ratio.Length; i++)
                    if (gain[i] > 0) sum += gain[i] * Math.Exp(-t / (tau[i] * decay)) * Math.Sin(TwoPi * f * ratio[i] * t);
                return amp * Attack(t, .001) * sum;
            };
        }

        /// <summary>Plucked bass (pizzicato): warm harmonics that fade, released at the end of the note.</summary>
        private static Func<double, double> Bass(int rate, double f, double amp, double length)
            => t => amp * Attack(t, .006) * Release(t, length, .06) * Math.Exp(-t / .55)
                * (Math.Sin(TwoPi * f * t) + .45 * Math.Sin(TwoPi * 2 * f * t) + .16 * Math.Sin(TwoPi * 3 * f * t)
                   + .22 * Math.Exp(-t / .03) * Math.Sin(TwoPi * 4 * f * t));

        /// <summary>Soft pad: two slightly detuned triangles and a sine, slow attack, released after the note.</summary>
        private static Func<double, double> Pad(int rate, double f, double amp, double length, double attack, double release)
            => t =>
            {
                double env = Smooth(Attack(t, attack)) * Release(t, length, release);
                return amp * env * (.32 * Triangle(f * 1.003 * t) + .32 * Triangle(f * .997 * t) + .5 * Math.Sin(TwoPi * f * t));
            };

        /// <summary>Bright, brassy fanfare voice (falling harmonics, a gentle swell and vibrato).</summary>
        private static Func<double, double> Brass(int rate, double f, double amp, double length)
            => t =>
            {
                double env = Attack(t, .025) * Release(t, length, .18) * (.85 + .15 * Math.Exp(-t / .1));
                double vibrato = 1 + .004 * Math.Sin(TwoPi * 5.5 * t) * Math.Min(1, t / .3);
                double sum = 0;
                for (int n = 1; n <= 7; n++)
                    if (f * n < rate * .45) sum += Math.Sin(TwoPi * f * n * vibrato * t) / (n * (1 + .35 * n));
                return amp * env * sum;
            };

        /// <summary>A short sine "tick" or "thump".</summary>
        private static Func<double, double> Tone(int rate, double f, double amp, double tau)
            => t => amp * Attack(t, .001) * Math.Exp(-t / tau) * Math.Sin(TwoPi * f * t);

        /// <summary>Wooden piece landing on the board: a hollow "tok" whose pitch drops right after the hit.</summary>
        private static Func<double, double> WoodBlock(int rate, double f, double amp)
        {
            double phase = 0, phase2 = 0;
            return t =>
            {
                double bend = 1 + .45 * Math.Exp(-t / .004);
                phase += TwoPi * f * bend / rate;
                phase2 += TwoPi * f * 2.71 * bend / rate;
                return amp * Attack(t, .0007) * (Math.Exp(-t / .04) * Math.Sin(phase) + .3 * Math.Exp(-t / .015) * Math.Sin(phase2));
            };
        }

        /// <summary>Bubble pop: a sine sweeping quickly from <paramref name="from"/> to <paramref name="to"/>.</summary>
        private static Func<double, double> Pop(int rate, double from, double to, double seconds, double amp)
        {
            double phase = 0;
            return t =>
            {
                double k = Math.Min(1, t / seconds);
                phase += TwoPi * from * Math.Pow(to / from, k) / rate;
                return amp * Attack(t, .001) * Math.Exp(-t / (seconds * .8)) * Math.Sin(phase);
            };
        }

        /// <summary>Slide whistle: a gliding tone with vibrato (forward, back, a happy "bwip").</summary>
        private static Func<double, double> Slide(int rate, double from, double to, double seconds, double amp, double vibrato,
            double vibratoRate, double attack, double release)
        {
            double phase = 0;
            return t =>
            {
                double k = Smooth(Math.Min(1, t / seconds));
                double f = from * Math.Pow(to / from, k) * (1 + vibrato * Math.Sin(TwoPi * vibratoRate * t));
                phase += TwoPi * f / rate;
                double env = Attack(t, attack) * Release(t, seconds, release);
                return amp * env * (Math.Sin(phase) + .18 * Math.Sin(2 * phase));
            };
        }

        /// <summary>Cartoon "boing": a spring that wobbles and sinks.</summary>
        private static Func<double, double> Boing(int rate, double f, double amp)
        {
            double phase = 0;
            return t =>
            {
                double wobble = 1 + .28 * Math.Exp(-t / .3) * Math.Sin(TwoPi * 13 * t);
                double freq = f * wobble * Math.Pow(.62, t);
                phase += TwoPi * freq / rate;
                return amp * Attack(t, .004) * Math.Exp(-t / .32) * (Math.Sin(phase) + .3 * Math.Sin(2 * phase) + .1 * Math.Sin(3 * phase));
            };
        }

        /// <summary>Two soft tones beating slowly: the magic shimmer behind a special card.</summary>
        private static Func<double, double> Shimmer(int rate, double f, double seconds, double amp)
            => t =>
            {
                double env = Math.Sin(Math.PI * Math.Min(1, t / seconds));
                return amp * env * env * (.6 * Math.Sin(TwoPi * f * t) + .4 * Math.Sin(TwoPi * f * 1.5 * t)) * (.75 + .25 * Math.Sin(TwoPi * 9 * t));
            };

        /// <summary>Paper swish (a card turning): noise through a band-pass that sweeps.</summary>
        private static Func<double, double> Swish(int rate, Rng rng, double from, double to, double attack, double tau, double amp)
        {
            var filter = new Biquad();
            double span = attack + tau * 2;
            return t =>
            {
                double k = Math.Min(1, t / span);
                filter.BandPass(from + (to - from) * k, 1.1, rate);
                double env = Attack(t, attack) * Math.Exp(-Math.Max(0, t - attack) / tau);
                return amp * 2.2 * env * filter.Process(rng.Next());
            };
        }

        /// <summary>
        /// Muffled swish for the cards turning in play: a wide, low band of noise, then a low-pass at 1.8 kHz so
        /// nothing bright or sharp is left.
        /// </summary>
        private static Func<double, double> SoftSwish(int rate, Rng rng, double from, double to, double attack, double tau, double amp)
        {
            var band = new Biquad();
            var soft = new Biquad();
            soft.LowPass(1800, .7, rate);
            double span = attack + tau * 2;
            return t =>
            {
                double k = Math.Min(1, t / span);
                band.BandPass(from + (to - from) * k, .75, rate);
                double env = Smooth(Attack(t, attack)) * Math.Exp(-Math.Max(0, t - attack) / tau);
                return amp * 2.4 * env * soft.Process(band.Process(rng.Next()));
            };
        }

        /// <summary>Airy whoosh: band-passed noise rising and fading.</summary>
        private static Func<double, double> Whoosh(int rate, Rng rng, double from, double to, double seconds, double amp)
        {
            var filter = new Biquad();
            return t =>
            {
                double k = Math.Min(1, t / seconds);
                filter.BandPass(from * Math.Pow(to / from, k), .9, rate);
                double env = Math.Sin(Math.PI * k);
                return amp * env * env * filter.Process(rng.Next());
            };
        }

        /// <summary>Soft "poof" of air (an empty card).</summary>
        private static Func<double, double> Puff(int rate, Rng rng, double cutoff, double attack, double tau, double amp)
        {
            var filter = new Biquad();
            filter.LowPass(cutoff, .7, rate);
            return t => amp * 1.6 * Attack(t, attack) * Math.Exp(-Math.Max(0, t - attack) / tau) * filter.Process(rng.Next());
        }

        private static Func<double, double> Shaker(int rate, Rng rng, double amp)
        {
            var filter = new Biquad();
            filter.HighPass(6500, .8, rate);
            return t => amp * Attack(t, .003) * Math.Exp(-t / .028) * filter.Process(rng.Next());
        }

        private static Func<double, double> Kick(int rate, double amp)
        {
            double phase = 0;
            return t =>
            {
                double f = 48 + 72 * Math.Exp(-t / .035);
                phase += TwoPi * f / rate;
                return amp * Attack(t, .002) * Math.Exp(-t / .13) * Math.Sin(phase);
            };
        }

        private static Func<double, double> Clap(int rate, Rng rng, double amp)
        {
            var filter = new Biquad();
            filter.BandPass(1500, 1.1, rate);
            return t =>
            {
                double env = 0;
                for (int i = 0; i < 3; i++) { double local = t - i * .011; if (local >= 0) env += Math.Exp(-local / (i == 2 ? .06 : .008)); }
                return amp * 2.5 * env * filter.Process(rng.Next());
            };
        }

        /// <summary>Cymbal: bright noise with a long fade.</summary>
        private static Func<double, double> Crash(int rate, Rng rng, double amp, double tau)
        {
            var filter = new Biquad();
            filter.HighPass(4200, .7, rate);
            return t => amp * Attack(t, .003) * Math.Exp(-t / tau) * filter.Process(rng.Next());
        }

        /// <summary>Snare roll: quick strokes growing louder up to <paramref name="start"/> + <paramref name="seconds"/>.</summary>
        private static void DrumRoll(Track track, Rng rng, double start, double seconds, double amp)
        {
            for (double at = 0; at < seconds; at += .032)
            {
                var filter = new Biquad();
                filter.BandPass(1900, .8, track.Rate);
                double level = amp * (.25 + .75 * at / seconds);
                track.Add(start + at, .06, t => level * 1.8 * Attack(t, .001) * Math.Exp(-t / .018) * filter.Process(rng.Next()));
            }
        }

        /// <summary>A few tiny high bells scattered after <paramref name="start"/> (twinkles).</summary>
        private static void Sparkle(Track track, Rng rng, double start, int count, int[] notes, double amp)
        {
            for (int i = 0; i < count; i++)
            {
                int note = notes[(int)(Math.Abs(rng.Next()) * notes.Length) % notes.Length];
                track.Add(start + i * .045 + Math.Abs(rng.Next()) * .02, .5, Bell(track.Rate, Frequency(note), amp * (1 - i * .05), .35));
            }
        }

        private static double Triangle(double cycles)
        {
            double x = cycles - Math.Floor(cycles);
            return 4 * Math.Abs(x - .5) - 1;
        }

        private static double Release(double t, double length, double release)
            => t <= length ? 1 : Math.Max(0, 1 - (t - length) / release);

        private static double Smooth(double x) => x * x * (3 - 2 * x);
        private static double Clamp(double x, double min, double max) => x < min ? min : x > max ? max : x;

        // =============================================================================================================
        // Plumbing
        // =============================================================================================================

        /// <summary>Mixing buffer. A looping track wraps notes that ring past its end back to its start.</summary>
        private sealed class Track
        {
            public readonly int Rate;
            private readonly double[] data;
            private readonly bool loop;

            public Track(int rate, double seconds, bool loop, int samples = 0)
            {
                Rate = rate;
                this.loop = loop;
                data = new double[samples > 0 ? samples : (int)Math.Ceiling(seconds * rate)];
            }

            /// <summary>Mixes one note; its last 30 ms fade out, so a voice cut at its length never clicks.</summary>
            public void Add(double start, double seconds, Func<double, double> voice)
            {
                int first = (int)Math.Round(start * Rate), count = (int)Math.Ceiling(seconds * Rate);
                int fade = Math.Max(1, Math.Min(count / 4, (int)(.03 * Rate)));
                for (int i = 0; i < count; i++)
                {
                    int index = first + i;
                    if (loop) index = ((index % data.Length) + data.Length) % data.Length;
                    else if (index < 0) continue;
                    else if (index >= data.Length) break;
                    double value = voice((double)i / Rate);
                    int left = count - i;
                    data[index] += left < fade ? value * left / fade : value;
                }
            }

            /// <summary>
            /// Normalised to <paramref name="peak"/>; a one-shot also gets a 3 ms fade at both ends (never a click),
            /// a loop is left untouched so its end joins its start.
            /// </summary>
            public float[] Finish(float peak)
            {
                double max = 0;
                foreach (double value in data) max = Math.Max(max, Math.Abs(value));
                double gain = max > 1e-9 ? peak / max : 0;
                int fade = loop ? 0 : Math.Min(data.Length / 4, (int)(.003 * Rate));
                var result = new float[data.Length];
                for (int i = 0; i < data.Length; i++)
                {
                    double edge = 1;
                    if (fade > 0)
                    {
                        if (i < fade) edge = (double)i / fade;
                        int fromEnd = data.Length - 1 - i;
                        if (fromEnd < fade) edge = Math.Min(edge, (double)fromEnd / fade);
                    }
                    result[i] = (float)(data[i] * gain * edge);
                }
                return result;
            }
        }

        /// <summary>Deterministic noise (xorshift), values in [-1, 1].</summary>
        private sealed class Rng
        {
            private uint state;
            public Rng(uint seed) { state = seed == 0 ? 1u : seed; }
            public double Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return state / (double)uint.MaxValue * 2.0 - 1.0;
            }
        }

        /// <summary>RBJ biquad filter (band-pass, low-pass, high-pass).</summary>
        private sealed class Biquad
        {
            private double b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public void BandPass(double f, double q, int rate)
            {
                double w = TwoPi * Math.Min(f, rate * .45) / rate, alpha = Math.Sin(w) / (2 * q), a0 = 1 + alpha;
                b0 = alpha / a0; b1 = 0; b2 = -alpha / a0; a1 = -2 * Math.Cos(w) / a0; a2 = (1 - alpha) / a0;
            }

            public void LowPass(double f, double q, int rate)
            {
                double w = TwoPi * Math.Min(f, rate * .45) / rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w), a0 = 1 + alpha;
                b0 = (1 - c) * .5 / a0; b1 = (1 - c) / a0; b2 = b0; a1 = -2 * c / a0; a2 = (1 - alpha) / a0;
            }

            public void HighPass(double f, double q, int rate)
            {
                double w = TwoPi * Math.Min(f, rate * .45) / rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w), a0 = 1 + alpha;
                b0 = (1 + c) * .5 / a0; b1 = -(1 + c) / a0; b2 = b0; a1 = -2 * c / a0; a2 = (1 - alpha) / a0;
            }

            public double Process(double x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }
    }
}
