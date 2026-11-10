using System.Collections.Generic;
using UnityEngine;

namespace Memora.Models
{
    [CreateAssetMenu(fileName = "Board", menuName = "Memora/Board")]
    public sealed class BoardData : ScriptableObject
    {
        [SerializeField] private List<BoardTileData> tiles = new List<BoardTileData>();

        public IReadOnlyList<BoardTileData> Tiles => tiles.AsReadOnly();
    }
}
