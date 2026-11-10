using System;
using UnityEngine;

namespace Memora.Models
{
    [Serializable]
    public sealed class PlayerData
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Color color = Color.white;
        [SerializeField] private string characterId;

        public string Id => id;
        public string DisplayName => displayName;
        public Color Color => color;
        public string CharacterId => characterId;
        public bool IsValid => !string.IsNullOrWhiteSpace(id)
            && !string.IsNullOrWhiteSpace(displayName);

        public PlayerData(string id, string displayName, Color color, string characterId = null)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A player must have an id.", nameof(id));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("A player must have a name.", nameof(displayName));
            this.id = id;
            this.displayName = displayName;
            this.color = color;
            this.characterId = characterId;
        }
    }
}
