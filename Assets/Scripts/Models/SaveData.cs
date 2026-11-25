using System;
using System.Collections.Generic;
using Memora.Gameplay;
using UnityEngine;

namespace Memora.Models
{
    /// <summary>
    /// Compatible checkpoints: legacy level starts and board turn starts, never revealed cards.
    /// Version 5 stores the match's difficulty (and each unfinished challenge names the difficulty it was dealt in);
    /// version 4 stores each player's own special cards (player, house, effect, state) and unfinished challenges;
    /// version 3 had one shared list for the whole team; version 2 stores each player's own house; version 1
    /// (shared house) is migrated on load. Older saves are converted, never discarded: a save without a difficulty
    /// continues in <see cref="GameDifficulty.Classic"/>, the card counts it was played with.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 5;
        /// <summary>Individual special cards and unfinished challenges, no difficulty yet.</summary>
        public const int IndividualSpecialCardsVersion = 4;
        /// <summary>One special-card list shared by every player (replaced by an individual draw on continue).</summary>
        public const int SharedSpecialCardsVersion = 3;
        /// <summary>Individual houses without special cards.</summary>
        public const int IndividualHousesVersion = 2;
        public const int LegacyVersion = 1;
        public const int ArrivalHouse = 15;
        public int version;
        public string currentLevelId;
        public int completedLevels;
        /// <summary>Board: active player's house - 1 (v2) or the shared house - 1 (v1).</summary>
        public int levelProgress;
        public string checkpoint;
        public int cooperativeScore;
        /// <summary>Board: houses walked by the whole team (v2) or shared completed challenges (v1).</summary>
        public int boardCompletedChallenges;
        public int activePlayerIndex;
        public List<SavedPlayerData> players = new List<SavedPlayerData>();
        /// <summary>
        /// True when <see cref="specialCards"/> holds the match's distribution (even an empty one). False for saves
        /// migrated from versions 1-2: the distribution is drawn once on continue and saved from then on.
        /// </summary>
        public bool specialCardsPlanned;
        public List<SavedSpecialCard> specialCards = new List<SavedSpecialCard>();
        /// <summary>
        /// Each player's unfinished memory challenge (grid order, found pairs, used extra cards), resumed exactly
        /// when their turn comes back. Absent in older files: those players simply get a new challenge.
        /// </summary>
        public List<SavedChallenge> challenges = new List<SavedChallenge>();
        /// <summary>
        /// Difficulty of the match by name ("Easy", "Medium", "Hard" or "Classic"). Absent before version 5: those
        /// saves are migrated to "Classic" so their challenges keep the card counts they were dealt with.
        /// </summary>
        public string difficulty;
        /// <summary>
        /// Board: ids of the players who reached the arrival, in arrival order (1st place first). Optional: absent in
        /// older files, where the arrived players are ranked in roster order when the match continues.
        /// </summary>
        public List<string> arrivalOrder = new List<string>();
        /// <summary>Board: ids of the players who withdrew ("Desistir"), in withdrawal order. Absent in older files.</summary>
        public List<string> withdrawnPlayers = new List<string>();
        /// <summary>
        /// Board: id of the player classified because everyone else in the race withdrew (the last entry of
        /// <see cref="arrivalOrder"/>, not necessarily on the arrival). Empty when nobody was.
        /// </summary>
        public string lastStanding;
        /// <summary>
        /// "Memória das Conexões": each player's own history of the connection pairs already dealt to them (pair ids,
        /// oldest first), so a pair never comes back to the same player. Absent in older files: empty histories.
        /// </summary>
        public List<SavedConnectionHistory> connectionHistory = new List<SavedConnectionHistory>();
        /// <summary>
        /// Id of the match (unique per new match, kept by every save of it): with the player id it forms each result's
        /// unique id in the records. Absent in older files: such a match never produces an official record.
        /// </summary>
        public string matchId;
        /// <summary>
        /// Each player's individual play time (accumulated seconds, frozen state, completion, recorded flag). Absent in
        /// older files: their players continue from zero and are never eligible for the records.
        /// </summary>
        public List<SavedPlayerTime> playerTimes = new List<SavedPlayerTime>();

        /// <summary>Out of the race: on the arrival, withdrawn, or classified as the last standing.</summary>
        public bool IsOutOfRace(SavedPlayerData player)
            => player != null && (player.house == ArrivalHouse || (withdrawnPlayers != null && withdrawnPlayers.Contains(player.id))
                || (!string.IsNullOrEmpty(lastStanding) && lastStanding == player.id));

        public bool IsBoard => checkpoint == "board-round" || checkpoint == "board-finished";
        public static bool IsSupportedVersion(int value) => value >= LegacyVersion && value <= CurrentVersion;

        /// <summary>
        /// The match's difficulty. Saves older than version 5 have none and use <see cref="GameDifficulty.Classic"/>;
        /// a current save with a missing or unknown name returns false (it is reported as invalid, never guessed).
        /// </summary>
        public bool TryGetDifficulty(out GameDifficulty value)
        {
            if (version < CurrentVersion && string.IsNullOrEmpty(difficulty)) { value = GameDifficulty.Classic; return true; }
            return GameDifficulties.TryParse(difficulty, out value);
        }

        /// <summary>The match's difficulty, <see cref="ChallengePhases.DefaultDifficulty"/> for an invalid value.</summary>
        public GameDifficulty Difficulty => TryGetDifficulty(out GameDifficulty value) ? value : ChallengePhases.DefaultDifficulty;

        public void SetDifficulty(GameDifficulty value) => difficulty = GameDifficulties.ToSaved(value);

        public static SaveData CreateLevelStart(string levelId, int completedLevels, int score, IReadOnlyList<PlayerData> roster)
        {
            var data = new SaveData
            {
                version = CurrentVersion,
                checkpoint = "level-start",
                currentLevelId = levelId,
                completedLevels = completedLevels,
                cooperativeScore = score,
                difficulty = GameDifficulties.ToSaved(ChallengePhases.DefaultDifficulty)
            };
            foreach (PlayerData player in roster)
                data.players.Add(new SavedPlayerData(player));
            return data;
        }

        public static SaveData CreateBoardCheckpoint(string levelId, int levelIndex, int score,
            IReadOnlyList<PlayerData> roster, IReadOnlyList<int> houses, int activePlayer)
            => CreateBoardCheckpoint(levelId, levelIndex, score, roster, houses, activePlayer, new List<SavedSpecialCard>());

        public static SaveData CreateBoardCheckpoint(string levelId, int levelIndex, int score,
            IReadOnlyList<PlayerData> roster, IReadOnlyList<int> houses, int activePlayer, IEnumerable<SavedSpecialCard> specials)
        {
            SaveData data = CreateLevelStart(levelId, levelIndex, score, roster);
            data.activePlayerIndex = activePlayer;
            for (int i = 0; i < data.players.Count; i++) data.players[i].house = houses[i];
            data.specialCardsPlanned = true;
            data.specialCards = specials != null ? new List<SavedSpecialCard>(specials) : new List<SavedSpecialCard>();
            data.RefreshBoardSummary();
            return data;
        }

        /// <summary>Recomputes the derived board fields from the individual houses.</summary>
        public void RefreshBoardSummary()
        {
            bool finished = true;
            int steps = 0;
            foreach (SavedPlayerData player in players)
            {
                steps += player.house - 1;
                // Over when nobody is left in the race (arrived, withdrew or classified as the last standing).
                finished &= IsOutOfRace(player);
            }
            checkpoint = finished ? "board-finished" : "board-round";
            boardCompletedChallenges = steps;
            levelProgress = activePlayerIndex >= 0 && activePlayerIndex < players.Count ? players[activePlayerIndex].house - 1 : 0;
        }

        /// <summary>
        /// Converts a validated version 1-4 save in memory; the file is only rewritten by the next normal save.
        /// Versions 1-4 have no difficulty: they continue in <see cref="GameDifficulty.Classic"/> (the card counts
        /// they were played with), never in a newer table that would resize their challenges. Version 4 keeps its
        /// individual special cards and its unfinished challenges exactly as saved (each one is stamped "Classic").
        /// Version 1: all players moved together, so each one starts at the shared house. Versions 1-3: no individual
        /// special cards yet (version 3 had a single shared list, which cannot be split fairly between players), so
        /// the distribution is marked as missing: it is drawn once per player when the match continues, with each
        /// player's houses behind them already closed. Houses, turn, names and score are kept.
        /// </summary>
        public void MigrateLegacy()
        {
            if (version == CurrentVersion) return;
            if (version == LegacyVersion && IsBoard)
            {
                int shared = Math.Min(levelProgress + 1, ArrivalHouse);
                foreach (SavedPlayerData player in players) player.house = shared;
                RefreshBoardSummary();
            }
            SetDifficulty(GameDifficulty.Classic);
            if (version >= IndividualSpecialCardsVersion)
            {
                if (challenges == null) challenges = new List<SavedChallenge>();
                foreach (SavedChallenge challenge in challenges)
                    if (challenge != null && string.IsNullOrEmpty(challenge.difficulty)) challenge.difficulty = difficulty;
                version = CurrentVersion;
                return;
            }
            version = CurrentVersion;
            specialCardsPlanned = false;
            specialCards = new List<SavedSpecialCard>();
            challenges = new List<SavedChallenge>();
        }
    }

    /// <summary>
    /// One player's unfinished memory challenge, slot by slot in grid order, so it comes back exactly as it was
    /// left: same cards, same places, found pairs, used empty and special cards.
    /// </summary>
    [Serializable]
    public sealed class SavedChallenge
    {
        /// <summary>Id of the player (see <see cref="SavedPlayerData.id"/>) who owns this challenge.</summary>
        public string player;
        /// <summary>House where the challenge was opened (it keeps its pairs even if a card moved the piece).</summary>
        public int house;
        public int pairs;
        /// <summary>
        /// Difficulty the challenge was dealt in ("Easy", "Medium", "Hard", "Classic"). Empty in version-4 files:
        /// such a record belongs to the match's difficulty. It must match the match's difficulty, so a continue never
        /// resizes a challenge that already started.
        /// </summary>
        public string difficulty;
        public List<SavedChallengeSlot> slots = new List<SavedChallengeSlot>();
    }

    [Serializable]
    public sealed class SavedChallengeSlot
    {
        /// <summary>"Normal", "Empty" or "Special".</summary>
        public string kind;
        /// <summary>
        /// Normal cards: the card id (educational copies are "imageId#1"/"imageId#2"). Empty for other kinds: never
        /// null, because JsonUtility writes a null string as "" and a record must be the same before and after a save.
        /// </summary>
        public string card = string.Empty;
        /// <summary>Special cards: the effect name. Empty for other kinds (never null, see <see cref="card"/>).</summary>
        public string special = string.Empty;
        /// <summary>Normal: pair found. Empty/special: already revealed (and used).</summary>
        public bool done;
    }

    /// <summary>One player's connection pairs already dealt in the second phase (pair ids, oldest first).</summary>
    [Serializable]
    public sealed class SavedConnectionHistory
    {
        /// <summary>Id of the player (see <see cref="SavedPlayerData.id"/>) who owns this history.</summary>
        public string player;
        public List<string> pairs = new List<string>();
    }

    /// <summary>One player's individual play time (see Memora.Gameplay.PlayerTimeTracker).</summary>
    [Serializable]
    public sealed class SavedPlayerTime
    {
        /// <summary>Id of the player (see <see cref="SavedPlayerData.id"/>).</summary>
        public string player;
        /// <summary>Accumulated seconds of active play, full precision.</summary>
        public double seconds;
        /// <summary>Tracked since the first turn of the match (only such times may become records).</summary>
        public bool trackedFromStart;
        /// <summary>Reached the arrival: <see cref="seconds"/> is the final completion time.</summary>
        public bool completed;
        /// <summary>Frozen (completed, withdrew, or classified without arriving).</summary>
        public bool stopped;
        /// <summary>Already written to the records (never written again).</summary>
        public bool recorded;
        /// <summary>It became the best time of its category when recorded.</summary>
        public bool newRecord;
        /// <summary>Unique result id in the records ("matchId:playerId"), set on completion.</summary>
        public string resultId;
    }

    /// <summary>
    /// One player's special card. Effect and state are stored by name (e.g. "ForwardOneHouse", "Expired").
    /// </summary>
    [Serializable]
    public sealed class SavedSpecialCard
    {
        /// <summary>Id of the player (see <see cref="SavedPlayerData.id"/>) who owns this card.</summary>
        public string player;
        public int house;
        public string type;
        /// <summary>"Pending", "Activated" or "Expired" (completed without revealing it).</summary>
        public string state;
        /// <summary>Resolved (activated or expired). Kept for readers of version 3; <see cref="state"/> wins when present.</summary>
        public bool consumed;
    }

    [Serializable]
    public sealed class SavedPlayerData
    {
        public string id;
        public string name;
        public Color color;
        public string characterId;
        /// <summary>Individual board house (1-15). Zero outside board checkpoints and in version-1 saves.</summary>
        public int house;

        public SavedPlayerData(PlayerData player)
        {
            id = player.Id;
            name = player.DisplayName;
            color = player.Color;
            characterId = player.CharacterId;
        }

        public PlayerData ToPlayer() => new PlayerData(id, name, color, characterId);
    }
}
