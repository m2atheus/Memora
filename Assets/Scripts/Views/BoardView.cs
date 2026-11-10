using Memora.Models;
using UnityEngine;

namespace Memora.Views
{
    /// <summary>Only this presentation layer converts logical cells into Unity world positions.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private Grid grid;
        [SerializeField] private bool useIsometricProjection = true;
        [SerializeField] private Vector2 cellSize = new Vector2(1f, 0.5f);
        [SerializeField] private string sortingLayerName = "Default";
        [SerializeField] private int baseSortingOrder;
        [SerializeField, Min(1)] private int sortingStepsPerUnit = 100;

        public Vector3 LogicalToWorld(BoardPosition position)
        {
            if (grid != null)
                return grid.GetCellCenterWorld(new Vector3Int(position.X, position.Y, 0));
            Vector3 local = useIsometricProjection
                ? new Vector3((position.X - position.Y) * cellSize.x * 0.5f,
                    (position.X + position.Y) * cellSize.y * 0.5f, 0f)
                : new Vector3(position.X * cellSize.x, position.Y * cellSize.y, 0f);
            return transform.TransformPoint(local);
        }

        public BoardPosition WorldToLogical(Vector3 worldPosition)
        {
            if (grid != null)
            {
                Vector3Int cell = grid.WorldToCell(worldPosition);
                return new BoardPosition(cell.x, cell.y);
            }
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            if (useIsometricProjection)
            {
                float x = local.x / cellSize.x + local.y / cellSize.y;
                float y = local.y / cellSize.y - local.x / cellSize.x;
                return new BoardPosition(Mathf.RoundToInt(x), Mathf.RoundToInt(y));
            }
            return new BoardPosition(Mathf.RoundToInt(local.x / cellSize.x), Mathf.RoundToInt(local.y / cellSize.y));
        }

        public void ApplySorting(SpriteRenderer target, BoardPosition position, int offset = 0)
        {
            if (target == null)
                return;
            target.sortingLayerName = sortingLayerName;
            // Lower world Y is in front, including when an optional Grid supplies the projection.
            float order = baseSortingOrder - LogicalToWorld(position).y * sortingStepsPerUnit + offset;
            target.sortingOrder = Mathf.RoundToInt(Mathf.Clamp(order, -32768f, 32767f));
        }

        private void OnValidate()
        {
            cellSize.x = Mathf.Max(0.001f, cellSize.x);
            cellSize.y = Mathf.Max(0.001f, cellSize.y);
            sortingStepsPerUnit = Mathf.Max(1, sortingStepsPerUnit);
        }
    }
}
