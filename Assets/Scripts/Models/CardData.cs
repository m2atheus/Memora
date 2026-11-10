using UnityEngine;

namespace Memora.Models
{
    [CreateAssetMenu(fileName = "Card", menuName = "Memora/Card")]
    public sealed class CardData : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite image;
        [SerializeField] private string associationId;

        public string Id => id;
        public string DisplayName => displayName;
        public Sprite Image => image;
        public string AssociationId => associationId;
        public bool IsValid => !string.IsNullOrWhiteSpace(id)
            && !string.IsNullOrWhiteSpace(associationId);
    }
}
