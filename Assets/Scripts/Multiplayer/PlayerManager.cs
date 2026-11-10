using System;
using System.Collections.Generic;
using Memora.Models;

namespace Memora.Multiplayer
{
    /// <summary>Local roster and round-robin turn order. Empty rosters are valid in a lobby; one player is a solo match.</summary>
    public sealed class PlayerManager
    {
        public const int MinimumPlayers = 1;
        public const int MaximumPlayers = 6;
        /// <summary>Initial selection in GameSetup; the cooperative group remains the default experience.</summary>
        public const int DefaultPlayers = 2;
        private readonly List<PlayerData> players = new List<PlayerData>();

        public IReadOnlyList<PlayerData> Players => players.AsReadOnly();
        public bool CanStart => players.Count >= MinimumPlayers && players.Count <= MaximumPlayers;
        public int CurrentPlayerIndex { get; private set; } = -1;
        public PlayerData CurrentPlayer => CurrentPlayerIndex >= 0 ? players[CurrentPlayerIndex] : null;
        public event Action PlayersChanged;
        public event Action<PlayerData> TurnChanged;

        public static bool TryValidate(IReadOnlyList<PlayerData> roster, out string error)
        {
            if (roster == null || roster.Count < MinimumPlayers || roster.Count > MaximumPlayers)
            {
                error = "Uma partida requer de 1 a 6 participantes locais.";
                return false;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerData player in roster)
            {
                if (player == null || !player.IsValid || !ids.Add(player.Id))
                {
                    error = "Participantes precisam de nome e id único.";
                    return false;
                }
            }
            error = string.Empty;
            return true;
        }

        public void Configure(IReadOnlyList<PlayerData> roster)
        {
            if (!TryValidate(roster, out string error))
                throw new ArgumentException(error, nameof(roster));
            var copy = new List<PlayerData>(roster);
            players.Clear();
            players.AddRange(copy);
            CurrentPlayerIndex = 0;
            PlayersChanged?.Invoke();
            TurnChanged?.Invoke(CurrentPlayer);
        }

        public bool TryRegister(PlayerData player)
        {
            if (player == null || !player.IsValid || players.Count >= MaximumPlayers
                || players.Exists(existing => existing.Id == player.Id))
                return false;
            players.Add(player);
            if (CurrentPlayerIndex < 0)
                CurrentPlayerIndex = 0;
            PlayersChanged?.Invoke();
            if (players.Count == 1)
                TurnChanged?.Invoke(CurrentPlayer);
            return true;
        }

        public bool TryAdvanceTurn()
        {
            if (!CanStart)
                return false;
            CurrentPlayerIndex = (CurrentPlayerIndex + 1) % players.Count;
            TurnChanged?.Invoke(CurrentPlayer);
            return true;
        }

        public bool TrySetTurn(int index)
        {
            if (index < 0 || index >= players.Count) return false;
            CurrentPlayerIndex = index;
            TurnChanged?.Invoke(CurrentPlayer);
            return true;
        }
    }
}
