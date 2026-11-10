# Tipografia do menu na Unity

A imagem `output/imagegen/Memora-Tipografia-Cartoon.png` é uma referência visual. A implementação no jogo utiliza fontes TextMesh Pro reais, mantendo rótulos e mensagens editáveis.

- **Titan One** nos botões, com face branca, gradiente marfim no topo, contorno escuro e relevo inferior. Materiais separados: marrom/laranja nas ações verdes, azul-escuro em Continuar e cinza-escuro nas ações prateadas.
- **Quicksand** na cápsula de participantes e nos textos de feedback/rodapé. Cápsula em azul-escuro centralizado; feedback em branco-azulado com sombra discreta.
- Rótulos principais menores que os anteriores: Novo Jogo **42 → 36**, Continuar **39 → 34**, Sair **32 → 28**. Redução aproximada de 15%, com redução automática adicional somente se necessária para caber no botão.
- Textos da cápsula **19 → 18**; feedback **21 → 20**. Logo, sprites, estrelas e disposição dos controles permanecem iguais.

Os assets ficam em `Assets/UI/Fonts/`: TTFs originais, licenças, atlas SDF e quatro materiais compartilhados. Os atlas estáticos incluem caracteres portugueses e a pontuação usada pela interface. Os nomes editáveis dos jogadores continuam usando sua fonte anterior.

O comando **Memora > Aplicar tipografia cartoon** atualiza apenas a tipografia nas três cenas existentes e guarda cópias anteriores em `TestResults/Typography/Before-*`. **Aplicar identidade visual ilustrada** também reaplica a tipografia, evitando perder o estilo ao atualizar o tema. Nenhum script de gameplay ou formato de save foi alterado.

Fontes obtidas do repositório oficial Google Fonts: [Titan One](https://github.com/google/fonts/tree/main/ofl/titanone), [Quicksand](https://github.com/google/fonts/tree/main/ofl/quicksand). As respectivas licenças SIL OFL estão junto aos arquivos originais.

Prévia da tela após aplicar as fontes na Unity: [MainMenu em 1920 × 1080](TestResults/Typography/MainMenu-1920x1080.png). Os demais renders e o inventário estão em `TestResults/Typography/`.

Os três rótulos agora aparecem sobre o novo conjunto de sprites gelatinosos gerado em `Assets/UI/Menu/Illustrated/Button*-Gel.png` e atribuído pelo Unity Editor às cenas existentes. Os antigos botões ficaram guardados como versões anteriores. O Editor criou cópias das cenas antes de atualizar os sprites: `TestResults/VisualTheme/GelButtons-20261107-234513-047/`.
