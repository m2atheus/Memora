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
        private GameplayTheme theme;
        private RectTransform underlay, effects;
        private UnityEngine.UI.Image activeGlow;
        private BoardPieceUI activePiece;
        public IReadOnlyList<BoardPieceUI> Pieces => pieces.AsReadOnly();
        public bool IsMoving { get; private set; }
        public bool IsRearranging { get; private set; }
        public int VisualHouse { get; private set; } = 1;
        private struct Pose { public Vector2 position; public float width; }

        public void Initialize(IReadOnlyList<PlayerData> players, int house)
        {
            var same = new int[players.Count];
            for (int i = 0; i < same.Length; i++) same[i] = house;
            Initialize(players, same);
        }

        /// <summary>Creates one piece per player, each on its own logical house (index-aligned with the roster).</summary>
        public void Initialize(IReadOnlyList<PlayerData> players, IReadOnlyList<int> playerHouses)
        {
            if (playerHouses == null || playerHouses.Count != players.Count) throw new ArgumentException("One house per player is required.", nameof(playerHouses));
            foreach (int house in playerHouses) HousePosition(house);
            StopRearrangement();
            foreach (BoardPieceUI piece in pieces)
                if (piece != null) { if (Application.isPlaying) Destroy(piece.gameObject); else DestroyImmediate(piece.gameObject); }
            pieces.Clear(); sortedPieces.Clear();
            surfaces = new BoardHouseVisual[housePoints.Length];
            for (int i = 0; i < surfaces.Length; i++) surfaces[i] = housePoints[i].GetComponent<BoardHouseVisual>();
            houses = new int[players.Count];
            activePiece = null;
            if (Application.isPlaying) EnsureLayers();
            for (int i = 0; i < players.Count; i++)
            {
                var piece = Instantiate(piecePrefab, board);
                int character = PlayerCharacters.IndexOf(players[i].CharacterId);
                piece.Bind(players[i], catalog.GetSprite(players[i].CharacterId), board, pieceLayout.baseWidthRatios[character]);
                pieces.Add(piece); sortedPieces.Add(piece);
            }
            for (int i = 0; i < houses.Length; i++) houses[i] = playerHouses[i];
            VisualHouse = houses.Length > 0 ? houses[0] : 1;
            Apply(Calculate(houses));
        }

        /// <summary>Discreet indicator on the active player's piece; null clears every indicator.</summary>
        public void SetActivePiece(string playerId)
        {
            activePiece = null;
            foreach (BoardPieceUI piece in pieces)
            {
                if (piece == null) continue;
                bool active = playerId != null && piece.Player.Id == playerId;
                piece.SetHighlighted(active);
                if (active) activePiece = piece;
            }
        }
        /// <summary>Marks the pieces of the players who withdrew (faded); everyone else looks as usual.</summary>
        public void SetWithdrawnPieces(ICollection<string> playerIds)
        {
            foreach (BoardPieceUI piece in pieces)
                if (piece != null) piece.SetWithdrawn(playerIds != null && playerIds.Contains(piece.Player.Id));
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
                // Base width (fraction of usable width) already capped so the whole group fits the house.
                float baseWidth = pieceLayout.BaseWidth(count, surface != null ? surface.pieceScale : 1f);
                Vector2 slot = pieceLayout.Slot(slotIndex, count, baseWidth);
                Vector2 offset = surface != null ? surface.Project(slot, board.rect.size) : Vector2.Scale(slot, new Vector2(.145f, .16f));
                float usableWidth = surface != null ? surface.usableSize.x : .145f;
                result[i] = new Pose
                {
                    position = HousePosition(occupancy[i]) + offset,
                    width = usableWidth * baseWidth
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

        /// <summary>
        /// Same per-house animation for an individual piece, including joining other occupants. Works in both
        /// directions (a special card can send the piece back one house), following the board's bends.
        /// </summary>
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
            // Group moves only go forward (legacy shared journey); an individual piece may also step back.
            int direction = onlyPiece >= 0 && houses[onlyPiece] > destination ? -1 : 1;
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
                        if ((onlyPiece >= 0 && i != onlyPiece) || (direction > 0 ? houses[i] >= destination : houses[i] <= destination)) continue;
                        hasStep = moving[i] = true;
                        next[i] += direction;
                        int lower = Math.Min(houses[i], next[i]);
                        if (lower == 5 || lower == 10)
                            curves[i] = Normalize(lower == 5 ? rightBend : leftBend) - (HousePosition(houses[i]) + HousePosition(next[i])) * .5f;
                    }
                    if (!hasStep) break;
                    Pose[] start = Snapshot(), target = Calculate(next);
                    float elapsed = 0f;
                    while (elapsed < secondsPerHouse)
                    {
                        if (canAnimate == null || canAnimate())
                        {
                            elapsed += Time.unscaledDeltaTime;
                            float hop = Mathf.Clamp01(elapsed / secondsPerHouse);
                            float reflow = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / pieceLayout.rearrangeSeconds));
                            Blend(start, target, reflow, moving, curves, hop);
                        }
                        yield return null;
                    }
                    while (canAnimate != null && !canAnimate()) yield return null;
                    houses = next;
                    Apply(target);
                    int landedHouse = 0;
                    for (int i = 0; i < pieces.Count; i++)
                        if (moving[i]) { Land(pieces[i], houses[i] == housePoints.Length); landedHouse = houses[i]; }
                    if (landedHouse > 0) PlayStep(landedHouse);
                    if (onlyPiece < 0) VisualHouse = houses[0];
                    arrived?.Invoke(onlyPiece < 0 ? VisualHouse : houses[onlyPiece]);
                }
            }
            finally
            {
                IsMoving = false;
                foreach (BoardPieceUI piece in pieces) if (piece != null) piece.SetMotion(Vector2.one, false);
            }
        }

        // Hop shape: a short anticipation squash, an arc with a light stretch, then a landing squash.
        private const float HopHeight = .045f, Anticipation = .14f;

        /// <summary>
        /// <paramref name="t"/> is the eased progress of pieces that only reorganize; hopping pieces use the raw
        /// <paramref name="hop"/> progress so they can anticipate, fly and land.
        /// </summary>
        private void Blend(Pose[] start, Pose[] target, float t, bool[] moving = null, Vector2[] curves = null, float hop = 0f)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                if (moving == null || !moving[i])
                {
                    pieces[i].Place(Vector2.Lerp(start[i].position, target[i].position, t), Mathf.Lerp(start[i].width, target[i].width, t));
                    continue;
                }
                float flight = UIMotion.EaseInOutSine((hop - Anticipation) / (1f - 2f * Anticipation));
                Vector2 ground = Vector2.Lerp(start[i].position, target[i].position, flight) + curves[i] * (2f * (1f - flight) * flight);
                Vector2 air = Vector2.up * HopHeight * UIMotion.Bump(flight);
                pieces[i].Place(ground + air, Mathf.Lerp(start[i].width, target[i].width, flight), ground.y);
                float squash = hop < Anticipation ? 1f - .13f * UIMotion.Bump(hop / Anticipation)
                    : hop > 1f - Anticipation ? 1f - .15f * UIMotion.Bump((hop - (1f - Anticipation)) / Anticipation)
                    : 1f + .07f * UIMotion.Bump(flight);
                pieces[i].SetMotion(new Vector2(1f + (1f - squash) * .7f, squash), true);
            }
            SortPieces();
        }

        /// <summary>
        /// Each hop lands with a wooden "tok" and a marimba note that climbs the scale with the house (house 8 is the
        /// middle C; going back plays the lower note), so the journey is heard going up.
        /// </summary>
        public static float StepSemitones(int house) => Memora.Audio.SoundSynth.MajorDegree(Mathf.Clamp(house, 1, 15) - 8);

        private static void PlayStep(int house)
        {
            Memora.Audio.MemoraAudio.Play(Memora.Audio.Sfx.PieceLand, UnityEngine.Random.Range(-.5f, .5f));
            Memora.Audio.MemoraAudio.Play(Memora.Audio.Sfx.PieceStep, StepSemitones(house), .8f);
        }

        /// <summary>Touchdown feedback: a soft ring on the board and, at the arrival, a few celebratory stars.</summary>
        private void Land(BoardPieceUI piece, bool arrival)
        {
            piece.SetMotion(Vector2.one, false);
            if (!Application.isPlaying) return;
            EnsureLayers();
            Vector2 foot = piece.Rect.anchoredPosition + Vector2.up * piece.Rect.rect.height * .07f;
            UIEffects.LandingRing(underlay, foot, piece.Rect.rect.width * 1.5f, new Color(1f, 1f, 1f, .85f));
            if (arrival)
                UIEffects.Sparkles(effects, piece.Rect.anchoredPosition + Vector2.up * piece.Rect.rect.height * .75f,
                    theme != null ? theme.starYellow : null, 9, 34f, 190f);
        }

        /// <summary>Presentation only: sprites used by landing and arrival effects.</summary>
        public void SetTheme(GameplayTheme value) => theme = value;

        /// <summary>
        /// Underlay: a board child placed right before the pieces (soft glow under the active piece, landing rings).
        /// Effects: a sibling above the board, aligned with it, for sparkles drawn over the pieces.
        /// </summary>
        private void EnsureLayers()
        {
            if (underlay == null)
            {
                underlay = new GameObject("PieceUnderlay", typeof(RectTransform)).GetComponent<RectTransform>();
                underlay.SetParent(board, false);
                underlay.anchorMin = underlay.anchorMax = underlay.pivot = new Vector2(.5f, .5f);
                underlay.sizeDelta = Vector2.zero;
                int firstPiece = board.childCount - 1;
                foreach (BoardPieceUI piece in pieces) if (piece != null) firstPiece = Mathf.Min(firstPiece, piece.transform.GetSiblingIndex());
                underlay.SetSiblingIndex(firstPiece);
                var glow = new GameObject("ActiveGlow", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                activeGlow = glow.GetComponent<UnityEngine.UI.Image>();
                activeGlow.rectTransform.SetParent(underlay, false);
                activeGlow.sprite = ProceduralSprites.Glow;
                activeGlow.raycastTarget = false;
                glow.SetActive(false);
            }
            if (effects == null && board.parent != null)
            {
                effects = new GameObject("BoardEffects", typeof(RectTransform)).GetComponent<RectTransform>();
                effects.SetParent(board.parent, false);
                effects.anchorMin = board.anchorMin; effects.anchorMax = board.anchorMax; effects.pivot = board.pivot;
                effects.anchoredPosition = board.anchoredPosition; effects.sizeDelta = board.sizeDelta;
                effects.SetSiblingIndex(board.GetSiblingIndex() + 1);
            }
        }

        private void LateUpdate()
        {
            if (activeGlow == null) return;
            bool show = activePiece != null && activePiece.gameObject.activeInHierarchy;
            if (activeGlow.gameObject.activeSelf != show) activeGlow.gameObject.SetActive(show);
            if (!show) return;
            RectTransform rect = activePiece.Rect;
            float width = rect.rect.width;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.1f);
            // Stays on the ground (DepthY) while the piece is in the air.
            float groundY = (activePiece.DepthY - .5f) * board.rect.height;
            activeGlow.rectTransform.anchoredPosition = new Vector2(rect.anchoredPosition.x, groundY + rect.rect.height * .07f);
            activeGlow.rectTransform.sizeDelta = new Vector2(width * (1.45f + .1f * pulse), width * (.55f + .04f * pulse));
            activeGlow.color = new Color(1f, .9f, .45f, .45f + .2f * pulse);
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
            int depth = b.DepthY.CompareTo(a.DepthY);
            return depth != 0 ? depth : string.CompareOrdinal(a.Player.Id, b.Player.Id);
        }
        /// <summary>Re-applies the current occupancy after a layout tweak (Inspector). Never interrupts a movement.</summary>
        public void RefreshLayout()
        {
            if (!Application.isPlaying || IsMoving || pieces.Count == 0 || surfaces == null) return;
            StopRearrangement();
            Apply(Calculate(houses));
        }
        private void OnValidate() => RefreshLayout();
        private void OnDisable() { StopAllCoroutines(); rearrangement = null; IsRearranging = false; IsMoving = false; }
    }
}
