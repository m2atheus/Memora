using System;
using System.Collections.Generic;

namespace Memora.Multiplayer
{
    /// <summary>Exclusive character ownership in the lobby, independent of views and names.</summary>
    public sealed class PieceSelection
    {
        private readonly List<string> selected = new List<string>();
        public IReadOnlyList<string> Selected => selected.AsReadOnly();

        public void SetPlayerCount(int count) => SetPlayerCount(count, null);

        /// <summary>
        /// Same as <see cref="SetPlayerCount(int)"/>, but each added slot first gets <paramref name="preferred"/>(slot)
        /// when that piece is valid and free; otherwise the first free piece that no later added slot prefers, then any
        /// free piece. Exclusivity is unchanged: a piece is never given to two players.
        /// </summary>
        public void SetPlayerCount(int count, Func<int, string> preferred)
        {
            if (count < PlayerManager.MinimumPlayers || count > PlayerManager.MaximumPlayers)
                throw new ArgumentOutOfRangeException(nameof(count));
            while (selected.Count > count) selected.RemoveAt(selected.Count - 1);
            while (selected.Count < count)
            {
                int slot = selected.Count;
                string wish = preferred?.Invoke(slot);
                if (PlayerCharacters.IsValid(wish) && !selected.Contains(wish)) { selected.Add(wish); continue; }
                string anyFree = null, unclaimed = null;
                foreach (string id in PlayerCharacters.Ids)
                {
                    if (selected.Contains(id)) continue;
                    if (anyFree == null) anyFree = id;
                    bool wantedLater = false;
                    for (int later = slot + 1; later < count && preferred != null; later++) if (preferred(later) == id) wantedLater = true;
                    if (!wantedLater) { unclaimed = id; break; }
                }
                selected.Add(unclaimed ?? anyFree);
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
