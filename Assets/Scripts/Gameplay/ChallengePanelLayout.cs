using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Geometry of the gameplay screen in the 1760x960 content space (the CanvasScaler + MenuLayoutFitter map every
    /// 16:9 resolution - 1280x720, 1600x900, 1920x1080 - onto this same space, and shrink it uniformly on other
    /// aspect ratios, so nothing here can be cut off). Pure math: the HUD row, and a challenge panel sized around
    /// its card grid, between 75% and 91% of the content width (the widest only for the 24-card grids of "Difícil",
    /// so their cards stay at 90% or more of the authored size), always below the HUD and inside the content.
    /// </summary>
    public readonly struct ChallengePanelLayout
    {
        public const float ContentWidth = 1760f, ContentHeight = 960f;
        /// <summary>HUD row: distance from the top edge of the content and height (every HUD element shares it).</summary>
        public const float HudTop = 10f, HudHeight = 84f;
        /// <summary>Air between the HUD row and the challenge panel.</summary>
        public const float HudGap = 10f;
        /// <summary>Panel chrome: side margins of the grid, compact header (title + instruction/pairs) and feedback strip.</summary>
        public const float SideMargin = 40f, HeaderHeight = 136f, FooterHeight = 74f;
        /// <summary>Cards may grow up to 120% of their authored 192x214 size when the grid has room.</summary>
        public const float MaxCardScale = 1.2f;
        /// <summary>
        /// "Perguntas e Respostas": cards carrying a question or an answer may grow up to 140% when the grid has room
        /// (the 5 x 2 grid of "Fácil" fills the grid area), so their text reads larger. Same proportions, same spacing;
        /// the 3-row grids are limited by the height anyway and keep their size.
        /// </summary>
        public const float QuizMaxCardScale = 1.4f;
        /// <summary>Preferred resting position of a short panel (slightly below centre, under the HUD).</summary>
        public const float RestingY = -32f;
        public static readonly Vector2 MinSize = new Vector2(1320f, 700f);
        /// <summary>
        /// Widest/tallest panel. 1600 wide (80 units of air on each side of the content) so an 8 x 3 grid of 24 cards
        /// keeps its cards at about 91% instead of 87%; smaller grids never reach it.
        /// </summary>
        public static readonly Vector2 MaxSize = new Vector2(1600f, 840f);

        /// <summary>Largest grid the panel can host: 1520x630.</summary>
        public static Vector2 MaxGridArea => new Vector2(MaxSize.x - 2f * SideMargin, MaxSize.y - HeaderHeight - FooterHeight);
        /// <summary>Lowest y of the HUD row (content space, centre origin).</summary>
        public static float HudBottom => ContentHeight * .5f - HudTop - HudHeight;
        public static float HudCenterY => ContentHeight * .5f - HudTop - HudHeight * .5f;

        /// <summary>
        /// "Memória das Conexões": the footer also hosts the educational explanation, so the panel grows downwards into
        /// the free space under it. Its top edge (title, pair counter) and the card grid stay exactly where any other
        /// challenge puts them; only the bottom edge moves, never below <see cref="ConnectionsBottomLimit"/> (6 units
        /// inside the content, which itself keeps a margin to the screen edge). The footer is at most
        /// <see cref="ConnectionsFooterMax"/> (2-row grids) and at least <see cref="ConnectionsFooterMin"/> (the tallest
        /// 3-row grid, already under the HUD). The card grid area is the same as in every other challenge.
        /// </summary>
        public const float ConnectionsFooterMin = 84f, ConnectionsFooterMax = 140f, ConnectionsBottomLimit = -474f;

        public Vector2 Size { get; }
        /// <summary>Panel centre in content space.</summary>
        public Vector2 Center { get; }
        /// <summary>Height of the bottom strip of this panel (feedback, and the explanation in "Memória das Conexões").</summary>
        public float Footer { get; }
        public float Top => Size.y * .5f;
        /// <summary>Grid centre relative to the panel centre: in the middle of the space between header and footer.</summary>
        public Vector2 GridCenter => new Vector2(0f, ((Top - HeaderHeight) + (-Top + Footer)) * .5f);
        public Vector2 GridArea => new Vector2(Size.x - 2f * SideMargin, Size.y - HeaderHeight - Footer);
        public Rect ContentRect => new Rect(Center - Size * .5f, Size);
        /// <summary>Centre of the footer strip relative to the panel centre (between the body's bottom edge and the grid).</summary>
        public float FooterCenterY => -Top + 4f + Footer * .5f;

        private ChallengePanelLayout(Vector2 size, Vector2 center, float footer) { Size = size; Center = center; Footer = footer; }

        public static ChallengePanelLayout For(Vector2 gridSize) => Build(gridSize, FooterHeight, MaxSize.y);

        /// <summary>
        /// Panel of a "Memória das Conexões" challenge: the regular panel of this grid, extended downwards by the extra
        /// footer height. Same width, same top edge, same grid position (the space between header and footer is
        /// unchanged), taller footer for the explanation.
        /// </summary>
        public static ChallengePanelLayout ForConnections(Vector2 gridSize)
        {
            ChallengePanelLayout regular = For(gridSize);
            float top = regular.Center.y + regular.Top;
            float room = top - ConnectionsBottomLimit - regular.Size.y;
            float footer = Mathf.Clamp(FooterHeight + room, ConnectionsFooterMin, ConnectionsFooterMax);
            float height = regular.Size.y + footer - FooterHeight;
            return new ChallengePanelLayout(new Vector2(regular.Size.x, height), new Vector2(0f, top - height * .5f), footer);
        }

        private static ChallengePanelLayout Build(Vector2 gridSize, float footer, float maxHeight)
        {
            var size = new Vector2(
                Mathf.Clamp(gridSize.x + 2f * SideMargin, MinSize.x, MaxSize.x),
                Mathf.Clamp(gridSize.y + HeaderHeight + footer, MinSize.y, maxHeight));
            float topLimit = HudBottom - HudGap;
            return new ChallengePanelLayout(size, new Vector2(0f, Mathf.Min(RestingY, topLimit - size.y * .5f)), footer);
        }
    }
}
