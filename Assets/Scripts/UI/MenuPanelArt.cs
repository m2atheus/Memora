using UnityEngine;

namespace Memora.UI
{
    /// <summary>
    /// Artwork of the main menu's "Vamos jogar?" panel, cut from the approved reference (1672x941, the menu canvas
    /// size, so one source pixel is one canvas unit). Text is not baked in: the title and button labels are
    /// TextMeshPro, so they stay sharp, translatable and readable by the existing flow.
    /// </summary>
    [CreateAssetMenu(fileName = "MenuPanelArt", menuName = "Memora/Menu Panel Art")]
    public sealed class MenuPanelArt : ScriptableObject
    {
        [Tooltip("Painel sem textos nem botões: cabeçalho azul (topo limpo, sem as cartas), corpo creme e arbustos.")]
        public Sprite panel;
        [Tooltip("Ornamento do topo: as três cartas inteiras (amarela, azul com \"?\", rosa), apoiadas sobre o cabeçalho, " +
                 "à frente dele. Separado do painel para que a faixa azul nunca corte as cartas.")]
        public Sprite topOrnament;
        [Tooltip("Silhueta branca do painel, tingida de azul atrás dele para a borda 3D (direita e base).")]
        public Sprite panelDepth;
        public Sprite newGameButton;
        public Sprite continueButton;
        public Sprite exitButton;
        public Sprite playIcon;
        public Sprite folderIcon;
        public Sprite exitIcon;
        [Tooltip("Brilho amarelo sobre o canto do botão Novo Jogo.")]
        public Sprite newGameSparkle;

        [Header("Moldura reutilizável (modal de confirmação e Preparar partida)")]
        [Tooltip("Mesmo cabeçalho azul, anel branco e corpo creme do painel, em 9-slice (sem cartas, faíscas e arbustos).")]
        public Sprite frame;
        [Tooltip("Silhueta 9-slice da moldura, tingida de azul atrás dela para a borda 3D.")]
        public Sprite frameDepth;
        [Tooltip("Faísca amarela que acompanha os títulos no cabeçalho (espelhada do lado direito).")]
        public Sprite headerSparkle;

        public bool IsComplete => panel != null && panelDepth != null && newGameButton != null && continueButton != null
            && exitButton != null && playIcon != null && folderIcon != null && exitIcon != null;
        /// <summary>Everything the shared frame style needs (other screens than the main menu panel).</summary>
        public bool HasFrame => frame != null && frameDepth != null && headerSparkle != null
            && newGameButton != null && continueButton != null && playIcon != null;
    }
}
