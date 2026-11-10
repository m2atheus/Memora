using Memora.Multiplayer;
using UnityEngine;

namespace Memora.Models
{
    [CreateAssetMenu(fileName = "Characters", menuName = "Memora/Characters")]
    public sealed class CharacterCatalog : ScriptableObject
    {
        [Tooltip("Blue, red, green, yellow, purple, orange; original player sprites.")]
        [SerializeField] private Sprite[] sprites = new Sprite[6];
        public Sprite GetSprite(string characterId)
        {
            int index = PlayerCharacters.IndexOf(characterId);
            return index >= 0 && index < sprites.Length ? sprites[index] : null;
        }
        public bool IsComplete
        {
            get
            {
                if (sprites.Length != PlayerCharacters.Ids.Count) return false;
                foreach (Sprite sprite in sprites) if (sprite == null) return false;
                return true;
            }
        }
    }
}
