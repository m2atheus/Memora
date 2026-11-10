using System;
using System.Collections.Generic;

namespace Memora.Multiplayer
{
    /// <summary>Exclusive character ownership in the lobby, independent of views and names.</summary>
    public sealed class PieceSelection
    {
        private readonly List<string> selected = new List<string>();
        public IReadOnlyList<string> Selected => selected.AsReadOnly();

        public void SetPlayerCount(int count)
        {
            if (count < PlayerManager.MinimumPlayers || count > PlayerManager.MaximumPlayers)
                throw new ArgumentOutOfRangeException(nameof(count));
            while (selected.Count > count) selected.RemoveAt(selected.Count - 1);
            while (selected.Count < count)
            {
                foreach (string id in PlayerCharacters.Ids)
                    if (!selected.Contains(id)) { selected.Add(id); break; }
            }
        }

        public int OwnerOf(string id) => selected.IndexOf(id);
        public bool TrySelect(int player, string id)
        {
            if (player < 0 || player >= selected.Count || !PlayerCharacters.IsValid(id)) return false;
            int owner = OwnerOf(id);
            if (owner >= 0 && owner != player) return false;
            selected[player] = id;
            return true;
        }
    }
}
