using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using Memora.Gameplay;
using Memora.Models;
using Memora.Multiplayer;
using UnityEngine;

namespace Memora.Core
{
    public enum SaveStatus { Missing, Valid, Corrupt, Incompatible, Unavailable }

    public readonly struct SaveLoadResult
    {
        public SaveStatus Status { get; }
        public SaveData Data { get; }
        public string Message { get; }
        public bool IsValid => Status == SaveStatus.Valid;

        public SaveLoadResult(SaveStatus status, SaveData data, string message)
        {
            Status = status;
            Data = data;
            Message = message;
        }
    }

    /// <summary>JSON persistence with validation and atomic replacement. No scene/UI dependencies.</summary>
    public sealed class SaveManager
    {
        private const long MaximumFileBytes = 1024 * 1024;
        public string FilePath { get; }
        public event Action SaveChanged;

        public SaveManager(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("A save directory is required.", nameof(directory));
            FilePath = Path.Combine(directory, "memora-save.json");
        }

        public SaveLoadResult Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new SaveLoadResult(SaveStatus.Missing, null, "Comece uma nova aventura em equipe!");
                if (new FileInfo(FilePath).Length > MaximumFileBytes)
                    return new SaveLoadResult(SaveStatus.Corrupt, null, "O progresso salvo não pôde ser lido.");
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    return new SaveLoadResult(SaveStatus.Corrupt, null, "O progresso salvo não pôde ser lido.");
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data != null && !SaveData.IsSupportedVersion(data.version))
                    return new SaveLoadResult(SaveStatus.Incompatible, null, "O progresso salvo é de outra versão do jogo.");
                if (!TryValidate(data, out string error))
                    return new SaveLoadResult(SaveStatus.Corrupt, null, error);
                // Version-1 progress (shared house) is converted to individual houses, versions 1-3 receive their
                // individual special cards on continue and versions 1-4 continue in the "Classic" difficulty (their
                // own card counts): old progress is kept, never discarded.
                data.MigrateLegacy();
                if (!TryValidate(data, out error))
                    return new SaveLoadResult(SaveStatus.Corrupt, null, error);
                return new SaveLoadResult(SaveStatus.Valid, data, "Sua equipe pode continuar de onde parou.");
            }
            catch (ArgumentException)
            {
                return new SaveLoadResult(SaveStatus.Corrupt, null, "O progresso salvo está danificado. Você pode começar um novo jogo.");
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                return new SaveLoadResult(SaveStatus.Unavailable, null, "Não foi possível acessar o progresso salvo neste dispositivo.");
            }
        }

        public bool TrySave(SaveData data, bool allowOverwrite, out string error)
        {
            if (!TryValidate(data, out error))
                return false;
            string temporaryPath = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (File.Exists(FilePath) && !allowOverwrite)
                {
                    error = "Já existe um progresso salvo. Volte ao menu e confirme um novo jogo.";
                    return false;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // A failed write never truncates the previous save. Move also rejects a racing new file.
                if (allowOverwrite && File.Exists(FilePath))
                    File.Replace(temporaryPath, FilePath, null);
                else
                    File.Move(temporaryPath, FilePath);
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                error = "Não foi possível salvar. Verifique o espaço e a permissão de gravação e tente novamente.";
                return false;
            }
            finally
            {
                try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
                catch (Exception exception) when (IsFileError(exception)) { /* The original save remains intact. */ }
            }
            error = string.Empty;
            SaveChanged?.Invoke();
            return true;
        }

        public static bool TryValidate(SaveData data, out string error)
        {
            error = "O progresso salvo contém dados inválidos. Você pode começar um novo jogo.";
            if (data == null || !SaveData.IsSupportedVersion(data.version)
                || string.IsNullOrWhiteSpace(data.currentLevelId) || data.currentLevelId.Length > 128
                || data.completedLevels < 0 || data.cooperativeScore < 0
                || data.players == null || data.players.Count < PlayerManager.MinimumPlayers
                || data.players.Count > PlayerManager.MaximumPlayers)
                return false;
            bool board = data.IsBoard;
            if (!board && (data.checkpoint != "level-start" || data.levelProgress != 0)) return false;
            if (board && (data.activePlayerIndex < 0 || data.activePlayerIndex >= data.players.Count)) return false;
            if (board && data.version == SaveData.LegacyVersion && (data.levelProgress < 0 || data.levelProgress > 14
                || data.boardCompletedChallenges < 0 || data.boardCompletedChallenges > 15
                || data.levelProgress != Math.Min(data.boardCompletedChallenges, 14)
                || (data.checkpoint == "board-finished") != (data.boardCompletedChallenges == 15))) return false;
            if (board && data.version >= SaveData.IndividualHousesVersion && !ValidIndividualBoard(data)) return false;
            // Current version: a planned distribution must be well formed (houses 1-14, one card per player and
            // house, known effects and states) and every card must belong to a player of this save. Version 3's
            // shared list is not checked here: it is replaced on load (see SaveData.MigrateLegacy).
            if (data.version == SaveData.CurrentVersion && data.specialCardsPlanned)
            {
                if (!SpecialCardPlan.TryFromSaved(data.specialCards, out List<SpecialCardEvent> events)) return false;
                foreach (SpecialCardEvent item in events)
                    if (!data.players.Exists(player => player != null && player.id == item.PlayerId)) return false;
            }
            if (!ValidStandings(data, board)) return false;
            // Difficulty: a known name in current saves; older saves have none and continue in "Classic".
            if (!data.TryGetDifficulty(out GameDifficulty difficulty)) return false;
            // Unfinished challenges: well formed for the match's difficulty (never resized), one per player at most,
            // owned by a player of this save.
            if (data.challenges != null)
            {
                var owners = new HashSet<string>(StringComparer.Ordinal);
                foreach (SavedChallenge challenge in data.challenges)
                    if (!ChallengeRecords.IsValid(challenge, difficulty) || !owners.Add(challenge.player)
                        || !data.players.Exists(player => player != null && player.id == challenge.player)) return false;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var characters = new HashSet<string>(StringComparer.Ordinal);
            foreach (SavedPlayerData player in data.players)
            {
                if (player == null || string.IsNullOrWhiteSpace(player.id) || player.id.Length > 128
                    || string.IsNullOrWhiteSpace(player.name) || player.name.Length > 24 || !ids.Add(player.id)
                    || !ValidColor(player.color.r) || !ValidColor(player.color.g)
                    || !ValidColor(player.color.b) || !ValidColor(player.color.a))
                    return false;
                if (!string.IsNullOrEmpty(player.characterId)
                    && (!PlayerCharacters.IsValid(player.characterId) || !characters.Add(player.characterId))) return false;
            }
            // Old saves have no character identifiers; partial or duplicate rosters are invalid.
            if ((characters.Count != 0 || board) && characters.Count != data.players.Count) return false;
            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Each player has a house in 1-15; the board is finished exactly when nobody is left in the race (arrived,
        /// withdrew or classified as the last standing); a running board has an active player still in the race.
        /// </summary>
        private static bool ValidIndividualBoard(SaveData data)
        {
            int steps = 0, outOfRace = 0;
            foreach (SavedPlayerData player in data.players)
            {
                if (player == null || player.house < 1 || player.house > SaveData.ArrivalHouse) return false;
                steps += player.house - 1;
                if (data.IsOutOfRace(player)) outOfRace++;
            }
            bool finished = outOfRace == data.players.Count;
            SavedPlayerData active = data.players[data.activePlayerIndex];
            return (data.checkpoint == "board-finished") == finished
                && (finished || !data.IsOutOfRace(active))
                && data.boardCompletedChallenges == steps
                && data.levelProgress == active.house - 1;
        }

        /// <summary>
        /// Optional placements and withdrawals (absent in older files):
        ///   • withdrawn players: distinct players of this save, not on the arrival;
        ///   • last standing: a player of this save who did not withdraw, not on the arrival, last of the arrival order,
        ///     and only when nobody else is left in the race;
        ///   • arrival order: distinct players, each on the arrival (or the last standing), never a withdrawn one.
        /// Only a board checkpoint has any of them.
        /// </summary>
        private static bool ValidStandings(SaveData data, bool board)
        {
            bool hasOrder = data.arrivalOrder != null && data.arrivalOrder.Count > 0;
            bool hasWithdrawn = data.withdrawnPlayers != null && data.withdrawnPlayers.Count > 0;
            bool hasLast = !string.IsNullOrEmpty(data.lastStanding);
            if (!hasOrder && !hasWithdrawn && !hasLast) return true;
            if (!board) return false;
            SavedPlayerData Find(string id) => data.players.Find(player => player != null && player.id == id);
            var withdrawn = new HashSet<string>(StringComparer.Ordinal);
            if (hasWithdrawn)
                foreach (string id in data.withdrawnPlayers)
                {
                    SavedPlayerData player = string.IsNullOrEmpty(id) ? null : Find(id);
                    if (player == null || player.house == SaveData.ArrivalHouse || !withdrawn.Add(id)) return false;
                }
            if (hasLast)
            {
                SavedPlayerData last = Find(data.lastStanding);
                if (last == null || last.house == SaveData.ArrivalHouse || withdrawn.Contains(last.id)) return false;
                if (!hasOrder || data.arrivalOrder[data.arrivalOrder.Count - 1] != last.id) return false;
                foreach (SavedPlayerData player in data.players)
                    if (player != last && player.house != SaveData.ArrivalHouse && !withdrawn.Contains(player.id)) return false;
            }
            if (hasOrder)
            {
                var placed = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in data.arrivalOrder)
                {
                    SavedPlayerData player = string.IsNullOrEmpty(id) ? null : Find(id);
                    if (player == null || !placed.Add(id) || withdrawn.Contains(id)) return false;
                    if (player.house != SaveData.ArrivalHouse && id != data.lastStanding) return false;
                }
            }
            return true;
        }

        private static bool ValidColor(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f && value <= 1f;
        private static bool IsFileError(Exception exception) => exception is IOException
            || exception is UnauthorizedAccessException || exception is SecurityException
            || exception is NotSupportedException;
    }
}
