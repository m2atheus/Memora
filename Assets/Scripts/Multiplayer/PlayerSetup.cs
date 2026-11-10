using System;
using System.Collections.Generic;
using Memora.Models;
using UnityEngine;

namespace Memora.Multiplayer
{
    public static class PlayerSetup
    {
        public static bool TryCreate(int count, IReadOnlyList<string> names, out List<PlayerData> players, out string error)
            => TryCreate(count, names, PlayerCharacters.Ids, out players, out error);

        public static bool TryCreate(int count, IReadOnlyList<string> names, IReadOnlyList<string> characterIds,
            out List<PlayerData> players, out string error)
        {
            players = null;
            error = "Escolha de 2 a 6 participantes.";
            if (count < PlayerManager.MinimumPlayers || count > PlayerManager.MaximumPlayers)
                return false;
            var roster = new List<PlayerData>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                if (characterIds == null || i >= characterIds.Count || !PlayerCharacters.IsValid(characterIds[i])
                    || !used.Add(characterIds[i]))
                {
                    error = "Cada participante precisa de uma peça diferente. Escolham os personagens.";
                    return false;
                }
                string name = names != null && i < names.Count ? names[i]?.Trim() : null;
                if (string.IsNullOrWhiteSpace(name)) name = $"Jogador {i + 1}";
                if (name.Length > 24)
                {
                    error = "Cada nome pode ter até 24 letras e espaços.";
                    return false;
                }
                roster.Add(new PlayerData(Guid.NewGuid().ToString("N"), name,
                    PlayerCharacters.Color(characterIds[i]), characterIds[i]));
            }
            if (!PlayerManager.TryValidate(roster, out error)) return false;
            players = roster;
            return true;
        }
    }
}
