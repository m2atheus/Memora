using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>Visual footprint attached to an existing house anchor; never a logical board position.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardHouseVisual : MonoBehaviour
    {
        [Tooltip("Usable width and depth as fractions of the board image, independent of screen resolution.")]
        public Vector2 usableSize = new Vector2(.145f, .16f);
        [Tooltip("Local offset in fractions of usable width/depth. Does not move the house anchor.")]
        public Vector2 centerOffset;
        [Tooltip("Orientation of the surface in screen space. Characters remain upright.")]
        [Range(-45, 45)] public float angle;
        [Range(.7f, 1.25f)] public float pieceScale = 1f;

        public Vector2 Project(Vector2 slot, Vector2 boardSize)
        {
            Vector2 local = Vector2.Scale(slot + centerOffset, Vector2.Scale(usableSize, boardSize));
            Vector2 rotated = Quaternion.Euler(0, 0, angle) * local;
            return new Vector2(rotated.x / boardSize.x, rotated.y / boardSize.y);
        }
    }
}
