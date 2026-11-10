using System;
using System.Collections;
using System.Collections.Generic;
using Memora.Models;
using Memora.Multiplayer;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>Presentation only: compact occupancy layouts over the existing house anchors.</summary>
    public sealed class BoardPathView : MonoBehaviour
    {
        [SerializeField] private RectTransform board;
        [SerializeField] private RectTransform[] housePoints = new RectTransform[15];
        [SerializeField] private RectTransform rightBend;
        [SerializeField] private RectTransform leftBend;
        [SerializeField] private BoardPieceUI piecePrefab;
        [SerializeField] private CharacterCatalog catalog;
        [SerializeField, Min(.2f)] private float secondsPerHouse = .75f;
        [SerializeField] private BoardPieceLayout pieceLayout = new BoardPieceLayout();
        private readonly List<BoardPieceUI> pieces = new List<BoardPieceUI>();
        private readonly List<BoardPieceUI> sortedPieces = new List<BoardPieceUI>();
        private int[] houses = Array.Empty<int>();
        private BoardHouseVisual[] surfaces;
        private Coroutine rearrangement;
        public IReadOnlyList<BoardPieceUI> Pieces => pieces.AsReadOnly();
        public bool IsMoving { get; private set; }
        public bool IsRearranging { get; private set; }
        public int VisualHouse { get; private set; } = 1;
        private struct Pose { public Vector2 position; public float width; }

        public void Initialize(IReadOnlyList<PlayerData> players, int house)
        {
            StopRearrangement();
            foreach (BoardPieceUI piece in pieces)
                if (piece != null) { if (Application.isPlaying) Destroy(piece.gameObject); else DestroyImmediate(piece.gameObject); }
            pieces.Clear(); sortedPieces.Clear();
            surfaces = new BoardHouseVisual[housePoints.Length];
            for (int i = 0; i < surfaces.Length; i++) surfaces[i] = housePoints[i].GetComponent<BoardHouseVisual>();
            houses = new int[players.Count];
            for (int i = 0; i < players.Count; i++)
            {
                var piece = Instantiate(piecePrefab, board);
                int character = PlayerCharacters.IndexOf(players[i].CharacterId);
                piece.Bind(players[i], catalog.GetSprite(players[i].CharacterId), board, pieceLayout.baseWidthRatios[character]);
                pieces.Add(piece); sortedPieces.Add(piece);
            }
            PlaceAll(house);
        }
        public Vector2 HousePosition(int house)
        {
            if (house < 1 || house > housePoints.Length) throw new ArgumentOutOfRangeException(nameof(house));
            return Normalize(housePoints[house - 1]);
        }
        private Vector2 Normalize(RectTransform point)
        {
            Vector3 local = board.InverseTransformPoint(point.position);
            return new Vector2(local.x / board.rect.width + .5f, local.y / board.rect.height + .5f);
        }
        public int PieceHouse(string playerId)
        {
            int index = pieces.FindIndex(piece => piece.Player.Id == playerId);
            return index < 0 ? 0 : houses[index];
        }
        public void PlaceAll(int house)
        {
            HousePosition(house);
            StopRearrangement();
            VisualHouse = house;
            for (int i = 0; i < houses.Length; i++) houses[i] = house;
            Apply(Calculate(houses));
        }
        /// <summary>Visual entry/exit only. Does not modify BoardManager. Busy movement rejects reassignment.</summary>
        public bool SetPieceHouse(string playerId, int house, bool animate = true, Func<bool> canAnimate = null)
        {
            int index = pieces.FindIndex(piece => piece.Player.Id == playerId);
            if (IsMoving || index < 0 || house < 1 || house > housePoints.Length) return false;
            if (houses[index] == house) return true;
            StopRearrangement();
            Pose[] start = Snapshot();
            houses[index] = house;
            Pose[] target = Calculate(houses);
            if (animate && Application.isPlaying) rearrangement = StartCoroutine(Rearrange(start, target, canAnimate));
            else Apply(target);
            return true;
        }
        private Pose[] Calculate(int[] occupancy)
        {
            var result = new Pose[pieces.Count];
            for (int i = 0; i < pieces.Count; i++)
            {
                int count = 0, slotIndex = 0;
                for (int j = 0; j < occupancy.Length; j++)
                    if (occupancy[j] == occupancy[i]) { count++; if (j < i) slotIndex++; }
                BoardHouseVisual surface = surfaces[occupancy[i] - 1];
                Vector2 slot = pieceLayout.Slot(slotIndex, count);
                Vector2 offset = surface != null ? surface.Project(slot, board.rect.size) : Vector2.Scale(slot, new Vector2(.145f, .16f));
                float usableWidth = surface != null ? surface.usableSize.x : .145f;
                float scale = surface != null ? surface.pieceScale : 1f;
                result[i] = new Pose
                {
                    position = HousePosition(occupancy[i]) + offset,
                    width = usableWidth * pieceLayout.soloBaseWidth * pieceLayout.Scale(count) * scale
                };
            }
            return result;
        }
        private Pose[] Snapshot()
        {
            var result = new Pose[pieces.Count];
            for (int i = 0; i < result.Length; i++) result[i] = new Pose { position = pieces[i].NormalizedPosition, width = pieces[i].NormalizedBaseWidth };
            return result;
        }
        private void Apply(Pose[] poses)
        {
            for (int i = 0; i < pieces.Count; i++) pieces[i].Place(poses[i].position, poses[i].width);
            SortPieces();
        }
        private IEnumerator Rearrange(Pose[] start, Pose[] target, Func<bool> canAnimate)
        {
            IsRearranging = true;
            float elapsed = 0f;
            while (elapsed < pieceLayout.rearrangeSeconds)
            {
                if (canAnimate == null || canAnimate())
                {
                    elapsed += Time.unscaledDeltaTime;
                    Blend(start, target, Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / pieceLayout.rearrangeSeconds)), null, null);
                }
                yield return null;
            }
            Apply(target);
            IsRearranging = false; rearrangement = null;
        }
        private void StopRearrangement()
        {
            if (rearrangement != null) StopCoroutine(rearrangement);
            rearrangement = null; IsRearranging = false;
        }
        public IEnumerator MoveTo(int destination, Func<bool> canAnimate, Action<int> arrived)
            => Move(destination, -1, canAnimate, arrived);

        /// <summary>Same per-house animation for an individual piece, including joining other occupants.</summary>
        public IEnumerator MovePieceTo(string playerId, int destination, Func<bool> canAnimate, Action<int> arrived = null)
        {
            int index = pieces.FindIndex(piece => piece.Player.Id == playerId);
            if (index >= 0) yield return Move(destination, index, canAnimate, arrived);
        }
        private IEnumerator Move(int destination, int onlyPiece, Func<bool> canAnimate, Action<int> arrived)
        {
            if (IsMoving || destination < 1 || destination > housePoints.Length) yield break;
            StopRearrangement();
            IsMoving = true;
            try
            {
                while (true)
                {
                    int[] next = (int[])houses.Clone();
                    bool hasStep = false;
                    var curves = new Vector2[pieces.Count];
                    var moving = new bool[pieces.Count];
                    for (int i = 0; i < next.Length; i++)
                    {
                        if ((onlyPiece >= 0 && i != onlyPiece) || houses[i] >= destination) continue;
                        hasStep = moving[i] = true;
                        next[i]++;
                        if (houses[i] == 5 || houses[i] == 10)
                            curves[i] = Normalize(houses[i] == 5 ? rightBend : leftBend) - (HousePosition(houses[i]) + HousePosition(next[i])) * .5f;
                    }
                    if (!hasStep) break;
                    Pose[] start = Snapshot(), target = Calculate(next);
                    float elapsed = 0f;
                    while (elapsed < secondsPerHouse)
                    {
                        if (canAnimate == null || canAnimate())
                        {
                            elapsed += Time.unscaledDeltaTime;
                            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / secondsPerHouse));
                            float reflow = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / pieceLayout.rearrangeSeconds));
                            Blend(start, target, t, moving, curves, reflow);
                        }
                        yield return null;
                    }
                    while (canAnimate != null && !canAnimate()) yield return null;
                    houses = next;
                    Apply(target);
                    if (onlyPiece < 0) VisualHouse = houses[0];
                    arrived?.Invoke(onlyPiece < 0 ? VisualHouse : houses[onlyPiece]);
                }
            }
            finally { IsMoving = false; }
        }
        private void Blend(Pose[] start, Pose[] target, float t, bool[] moving, Vector2[] curves, float stationaryT = -1f)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                Vector2 extra = moving != null && moving[i]
                    ? curves[i] * (2 * (1 - t) * t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * .014f) : Vector2.zero;
                float blend = moving != null && !moving[i] && stationaryT >= 0 ? stationaryT : t;
                pieces[i].Place(Vector2.Lerp(start[i].position, target[i].position, blend) + extra, Mathf.Lerp(start[i].width, target[i].width, blend));
            }
            SortPieces();
        }
        private void SortPieces()
        {
            sortedPieces.Sort(CompareDepth);
            int firstSibling = board.childCount - sortedPieces.Count;
            for (int i = 0; i < sortedPieces.Count; i++)
                if (sortedPieces[i].transform.GetSiblingIndex() != firstSibling + i) sortedPieces[i].transform.SetSiblingIndex(firstSibling + i);
        }
        private static int CompareDepth(BoardPieceUI a, BoardPieceUI b)
        {
            int depth = b.NormalizedPosition.y.CompareTo(a.NormalizedPosition.y);
            return depth != 0 ? depth : string.CompareOrdinal(a.Player.Id, b.Player.Id);
        }
        private void OnDisable() { StopAllCoroutines(); rearrangement = null; IsRearranging = false; IsMoving = false; }
    }
}
