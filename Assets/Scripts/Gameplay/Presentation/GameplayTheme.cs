using TMPro;
using UnityEngine;

namespace Memora.Gameplay
{
    /// <summary>
    /// Central visual settings shared by the main menu and the board gameplay: existing sprites, fonts and the palette.
    /// Every field is optional; missing sprites fall back to the scene's own rounded panel.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplayTheme", menuName = "Memora/Gameplay Theme")]
    public sealed class GameplayTheme : ScriptableObject
    {
        [Header("Fontes")]
        public TMP_FontAsset titleFont;
        public TMP_FontAsset bodyFont;

        [Header("Sprites existentes")]
        public Sprite roundedPanel;
        public Sprite buttonGreen;
        public Sprite buttonBlue;
        public Sprite buttonSilver;
        public Sprite cloudLarge;
        public Sprite cloudSmall;
        public Sprite cloudBlue;
        public Sprite starYellow;
        public Sprite starSmall;
        public Sprite starWhite;
        public Sprite rays;

        [Header("Cartas de memória")]
        [Tooltip("Emblema \"Memória em Equipe\" (cartas e título) desenhado no verso de todas as cartas do desafio.")]
        public Sprite cardBackEmblem;
        [Tooltip("Face completa da carta vazia (\"Carta Vazia\"). Vazio: a face desenhada em código com \"Nada aqui\".")]
        public Sprite emptyCardArt;

        [Header("HUD da partida")]
        [Tooltip("Botão \"Pausa\" completo (fundo, contorno, brilho, ícone e texto no próprio PNG). Mantém a proporção.")]
        public Sprite hudPauseButton;
        [Tooltip("Silhueta branca do botão \"Pausa\" (mesmo alfa), sobreposta com opacidade baixa no hover para clarear.")]
        public Sprite hudPauseButtonGlow;

        [Header("Menu de pausa")]
        [Tooltip("Arbusto do canto inferior esquerdo do cartão de pausa (o mesmo do painel \"Vamos jogar?\").")]
        public Sprite pauseBushLeft;
        [Tooltip("Arbusto do canto inferior direito do cartão de pausa (o mesmo do painel \"Vamos jogar?\").")]
        public Sprite pauseBushRight;

        [Header("Menu principal")]
        [Tooltip("Arte do painel \"Vamos jogar?\" (painel, botões e ícones recortados da referência aprovada).")]
        public Memora.UI.MenuPanelArt menuPanelArt;

        [Header("Botões do menu principal (compartilhados com a pausa)")]
        public Sprite menuGreen;
        public Sprite menuBlue;
        public Sprite menuSilver;

        [Header("Cartões (menu principal, confirmação, preparar partida e pausa)")]
        [Tooltip("Faixa do título: verde-azulado, distinta do céu azul e dos botões azuis.")]
        public Color cardHeader = new Color32(22, 155, 170, 255);
        public Color cardHeaderDeep = new Color32(11, 98, 112, 255);
        [Tooltip("Corpo creme quente: separa o cartão do céu sem escurecê-lo.")]
        public Color cardBody = new Color32(255, 250, 240, 255);
        public Color cardChip = new Color32(206, 241, 238, 255);
        public Color greenOutline = new Color32(25, 110, 30, 255);
        [Tooltip("Contorno de textos brancos sobre azul (botão Continuar, slogan).")]
        public Color navyOutline = new Color32(20, 48, 120, 255);
        public Color secondaryInk = new Color32(62, 96, 128, 255);
        public Color pauseDim = new Color32(16, 43, 73, 150);

        [Header("Moldura céu (menu principal e preparar partida)")]
        [Tooltip("Azul mais profundo que o céu, para o cartão se destacar com suavidade.")]
        public Color skyFrame = new Color32(36, 99, 196, 255);
        public Color skyFrameStroke = new Color32(20, 58, 135, 255);
        [Tooltip("Borda clara levemente azulada (branco puro contrastava demais com o azul).")]
        public Color skyRim = new Color32(236, 244, 255, 255);
        [Range(0f, 1f)] public float skyFrameShine = .2f;
        public Color skyTitleOutline = new Color32(16, 46, 112, 255);
        public Color skyBody = new Color32(251, 249, 244, 255);
        public Color skyChip = new Color32(222, 234, 251, 255);
        [Tooltip("Botões de contador e detalhes da tela de preparação.")]
        public Color skyAccent = new Color32(43, 112, 206, 255);

        [Header("Preparar partida")]
        public Color quantityCard = new Color32(213, 232, 250, 255);
        public Color quantityBorder = new Color32(142, 184, 230, 255);
        public Color membersCard = new Color32(232, 239, 252, 255);
        public Color membersBorder = new Color32(168, 192, 232, 255);
        public Color fieldBorder = new Color32(139, 176, 226, 255);
        public Color numberBadge = new Color32(59, 130, 220, 255);
        public Color placeholderInk = new Color32(128, 150, 178, 255);

        [Header("Paleta")]
        public Color ink = new Color32(36, 70, 108, 255);
        public Color mutedInk = new Color32(91, 123, 160, 255);
        public Color panelBody = new Color32(255, 253, 247, 255);
        public Color chipBody = new Color32(255, 255, 255, 242);
        public Color frame = new Color32(47, 123, 224, 255);
        public Color frameDeep = new Color32(29, 78, 158, 255);
        public Color gold = new Color32(255, 201, 60, 255);
        public Color success = new Color32(61, 190, 106, 255);
        public Color softSuccess = new Color32(221, 246, 227, 255);
        public Color softWarm = new Color32(255, 241, 217, 255);
        public Color softBlue = new Color32(230, 242, 255, 255);
        public Color cardBack = new Color32(43, 95, 217, 255);
        public Color cardFace = new Color32(255, 247, 230, 255);
        public Color shadow = new Color32(16, 43, 73, 90);
        public Color dim = new Color32(16, 43, 73, 165);

        [Header("Animação")]
        [Range(.12f, .4f)] public float modalSeconds = .24f;
        [Range(.15f, .5f)] public float cardFlipSeconds = .3f;
    }
}
