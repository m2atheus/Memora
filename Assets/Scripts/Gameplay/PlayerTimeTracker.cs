using System;
using System.Collections.Generic;
using System.Globalization;
using Memora.Models;

namespace Memora.Gameplay
{
    /// <summary>
    /// Individual play time of each participant of one match (pure C#, no scene or clock of its own).
    ///
    /// Rules (version <see cref="RulesVersion"/>):
    ///   • Only the active player's own time grows, and only through <see cref="Accumulate"/>, which the board scene
    ///     calls once per frame with the frame's real (unscaled, monotonic) duration while that player is actually
    ///     playing their challenge: never during another player's turn, the pause menu, the withdrawal confirmation,
    ///     a blocking animation (special card, shuffle), a piece walking, a banner, a scene load or with the window
    ///     out of focus. Each step is clamped to <see cref="MaxStepSeconds"/>, so a hitch or a suspended app never
    ///     adds a long jump. The wall clock is never used for durations.
    ///   • Time is kept with full precision (double seconds); only <see cref="Format"/> rounds, for display.
    ///   • <see cref="Finish"/> freezes a player's final time when they reach the arrival (never changes again);
    ///     <see cref="Stop"/> freezes it without a completion (withdrawal, last player standing).
    ///   • A player counts for the records only when their time was tracked from the very start of the match
    ///     (<see cref="PlayerTime.TrackedFromStart"/>): a match continued from a save made before time tracking keeps
    ///     playing normally but never produces an official record.
    ///   • Each completion has a unique result id (match id + player id) and a "recorded" flag, both saved, so a
    ///     result enters the records at most once, even after save, continue or a failed write.
    /// </summary>
    public sealed class PlayerTimeTracker
    {
        /// <summary>Version of the timing rules stored with every record (records of other versions are not compared).</summary>
        public const int RulesVersion = 1;
        /// <summary>Largest single step added by one call (a frame hitch or a resumed app never adds more).</summary>
        public const double MaxStepSeconds = .25;
        /// <summary>Upper bound of a stored time (protects against damaged saves): 100 hours.</summary>
        public const double MaxSeconds = 100 * 3600;

        /// <summary>One participant's time.</summary>
        public sealed class PlayerTime
        {
            public string PlayerId { get; internal set; }
            /// <summary>Accumulated seconds (full precision). Frozen once <see cref="IsStopped"/>.</summary>
            public double Seconds { get; internal set; }
            /// <summary>Tracked since the first turn of the match (false for matches continued from older saves).</summary>
            public bool TrackedFromStart { get; internal set; }
            /// <summary>Reached the arrival: <see cref="Seconds"/> is the completion time.</summary>
            public bool Completed { get; internal set; }
            /// <summary>Frozen: completed, withdrew or classified without arriving.</summary>
            public bool IsStopped { get; internal set; }
            /// <summary>Already written to the records (or found there), never written again.</summary>
            public bool Recorded { get; internal set; }
            /// <summary>When recorded, it beat the best time of its category (or opened it).</summary>
            public bool NewRecord { get; internal set; }
            /// <summary>Unique id of this result in the records ("matchId:playerId"); empty until completed.</summary>
            public string ResultId { get; internal set; } = string.Empty;
            /// <summary>Eligible for the records: completed and tracked from the start.</summary>
            public bool CountsForRecords => Completed && TrackedFromStart;
        }

        private readonly List<PlayerTime> times = new List<PlayerTime>();

        /// <summary>Id of the match (new for every new match, kept by save and continue).</summary>
        public string MatchId { get; private set; } = string.Empty;
        public IReadOnlyList<PlayerTime> Times => times;

        /// <summary>New match: every player starts at zero, tracked from the start.</summary>
        public void Configure(IEnumerable<string> playerIds, string matchId)
        {
            times.Clear();
            MatchId = string.IsNullOrWhiteSpace(matchId) ? NewMatchId() : matchId;
            if (playerIds == null) return;
            foreach (string id in playerIds)
                if (!string.IsNullOrEmpty(id) && Find(id) == null)
                    times.Add(new PlayerTime { PlayerId = id, TrackedFromStart = true });
        }

        public static string NewMatchId() => Guid.NewGuid().ToString("N");

        public PlayerTime Find(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return null;
            foreach (PlayerTime time in times) if (time.PlayerId == playerId) return time;
            return null;
        }

        /// <summary>Seconds played so far by this player (0 when unknown).</summary>
        public double SecondsOf(string playerId) => Find(playerId)?.Seconds ?? 0d;

        /// <summary>
        /// Adds one step of active play to this player. Ignored for an unknown or frozen player and for a step that is
        /// not a positive finite number; larger steps are clamped to <see cref="MaxStepSeconds"/>. Returns the seconds added.
        /// </summary>
        public double Accumulate(string playerId, double seconds)
        {
            PlayerTime time = Find(playerId);
            if (time == null || time.IsStopped || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0d) return 0d;
            double step = Math.Min(seconds, MaxStepSeconds);
            double before = time.Seconds;
            time.Seconds = Math.Min(MaxSeconds, before + step);
            return time.Seconds - before;
        }

        /// <summary>The player reached the arrival: the completion time is frozen and gets its unique result id.</summary>
        public bool Finish(string playerId)
        {
            PlayerTime time = Find(playerId);
            if (time == null || time.IsStopped) return false;
            time.IsStopped = true;
            time.Completed = true;
            time.ResultId = ResultIdFor(MatchId, playerId);
            return true;
        }

        /// <summary>Freezes the time without a completion (withdrawal, or classified because the others withdrew).</summary>
        public bool Stop(string playerId)
        {
            PlayerTime time = Find(playerId);
            if (time == null || time.IsStopped) return false;
            time.IsStopped = true;
            return true;
        }

        /// <summary>Marks a result as written to the records (it is never written again).</summary>
        public void MarkRecorded(string playerId, bool newRecord)
        {
            PlayerTime time = Find(playerId);
            if (time == null || !time.Completed) return;
            time.Recorded = true;
            time.NewRecord = newRecord;
        }

        /// <summary>Completed, eligible results not yet in the records.</summary>
        public List<PlayerTime> PendingRecords()
        {
            var pending = new List<PlayerTime>();
            foreach (PlayerTime time in times) if (time.CountsForRecords && !time.Recorded) pending.Add(time);
            return pending;
        }

        public static string ResultIdFor(string matchId, string playerId) => (matchId ?? string.Empty) + ":" + (playerId ?? string.Empty);

        // ---------- Save ----------

        public List<SavedPlayerTime> ToSaved()
        {
            var list = new List<SavedPlayerTime>();
            foreach (PlayerTime time in times)
                list.Add(new SavedPlayerTime
                {
                    player = time.PlayerId,
                    seconds = time.Seconds,
                    trackedFromStart = time.TrackedFromStart,
                    completed = time.Completed,
                    stopped = time.IsStopped,
                    recorded = time.Recorded,
                    newRecord = time.NewRecord,
                    resultId = time.ResultId
                });
            return list;
        }

        /// <summary>
        /// Continue: the saved times of the roster, as they were (never reset). A save without time data (older
        /// versions, or a missing player) continues from zero for that player but is never eligible for the records.
        /// Invalid values (negative, not finite, too large) are treated the same way. Returns how many were restored.
        /// </summary>
        public int Restore(IEnumerable<string> playerIds, string matchId, IEnumerable<SavedPlayerTime> saved)
        {
            bool hasMatch = !string.IsNullOrWhiteSpace(matchId) && matchId.Length <= 64;
            Configure(playerIds, hasMatch ? matchId : NewMatchId());
            var byPlayer = new Dictionary<string, SavedPlayerTime>(StringComparer.Ordinal);
            if (saved != null && hasMatch)
                foreach (SavedPlayerTime entry in saved)
                    if (entry != null && !string.IsNullOrEmpty(entry.player) && !byPlayer.ContainsKey(entry.player)) byPlayer[entry.player] = entry;
            int restored = 0;
            foreach (PlayerTime time in times)
            {
                if (!byPlayer.TryGetValue(time.PlayerId, out SavedPlayerTime entry) || !IsValid(entry))
                {
                    time.TrackedFromStart = false;
                    continue;
                }
                time.Seconds = entry.seconds;
                time.TrackedFromStart = entry.trackedFromStart;
                time.Completed = entry.completed;
                time.IsStopped = entry.stopped || entry.completed;
                time.Recorded = entry.completed && entry.recorded;
                time.NewRecord = time.Recorded && entry.newRecord;
                time.ResultId = entry.completed ? ResultIdFor(MatchId, time.PlayerId) : string.Empty;
                restored++;
            }
            return restored;
        }

        private static bool IsValid(SavedPlayerTime entry)
            => !double.IsNaN(entry.seconds) && !double.IsInfinity(entry.seconds) && entry.seconds >= 0d && entry.seconds <= MaxSeconds;

        // ---------- Display ----------

        /// <summary>
        /// "12min 35s", "08min 42s", "00min 45s", "1h 05min 12s": whole seconds (truncated, never rounded up), only for
        /// display. Values below zero or not finite show as "00min 00s".
        /// </summary>
        public static string Format(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0d) seconds = 0d;
            long total = (long)Math.Floor(Math.Min(seconds, MaxSeconds));
            long hours = total / 3600, minutes = total / 60 % 60, rest = total % 60;
            CultureInfo culture = CultureInfo.InvariantCulture;
            return hours > 0
                ? string.Format(culture, "{0}h {1:00}min {2:00}s", hours, minutes, rest)
                : string.Format(culture, "{0:00}min {1:00}s", minutes, rest);
        }
    }
}
