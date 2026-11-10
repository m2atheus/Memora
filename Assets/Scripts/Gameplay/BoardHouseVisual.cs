using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>Visual footprint attached to an existing house anchor; never a logical board position.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardHouseVisual : MonoBehaviour
    {
        [Tooltip("Usable width and depth as fractions of the board image, independent of screen resolution.")]
        public Vector2 usableSize = new Vector2(.145f, .16f);
        [Tooltip("Local offset in fractions of usable width/depth. Moves only the group of pieces, not the house anchor.")]
        public Vector2 centerOffset;
        [Tooltip("Orientation of the surface in screen space. Characters remain upright.")]
        [Range(-45, 45)] public float angle;
        [Tooltip("Per-house size multiplier. The group is still capped to fit the usable width.")]
        [Range(.7f, 1.25f)] public float pieceScale = 1f;

        public Vector2 Project(Vector2 slot, Vector2 boardSize)
        {
            Vector2 local = Vector2.Scale(slot + centerOffset, Vector2.Scale(usableSize, boardSize));
            Vector2 rotated = Quaternion.Euler(0, 0, angle) * local;
            return new Vector2(rotated.x / boardSize.x, rotated.y / boardSize.y);
        }

        private void OnValidate()
        {
            BoardPathView view = GetComponentInParent<BoardPathView>();
            if (view != null) view.RefreshLayout();
        }

        private void OnDrawGizmosSelected()
        {
            if (!(transform.parent is RectTransform board)) return;
            Vector2 size = board.rect.size;
            var corners = new Vector3[4];
            Vector2[] local = { new Vector2(-.5f, -.5f), new Vector2(-.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, -.5f) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 offset = Vector2.Scale(Project(local[i], size), size);
                corners[i] = board.TransformPoint(board.InverseTransformPoint(transform.position) + (Vector3)offset);
            }
            Gizmos.color = new Color(1f, .85f, .1f, .9f);
            for (int i = 0; i < 4; i++) Gizmos.DrawLine(corners[i], corners[(i + 1) % 4]);
        }
    }
}
