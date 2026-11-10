# Identidade visual ilustrada do MEMORA

As referências fornecidas pelo usuário orientam a identidade: fundo azul-marinho, logo multicolorido com cérebro-lâmpada, contornos espessos, botões com brilho e relevo, cartas creme e detalhes em estrelas. A identidade está aplicada nas cenas `MainMenu`, `GameSetup` e `GameplayPrototype`.

Os sprites PNG com transparência estão em `Assets/UI/Menu/Illustrated/`:

| Arquivo | Uso |
| --- | --- |
| `MemoraLogo.png` | Logo principal, derivado da segunda referência |
| `ButtonGreen-Gel.png` | Novo Jogo, Iniciar, confirmar e retornar ao menu |
| `ButtonBlue-Gel.png` | Continuar |
| `ButtonSilver-Gel.png` | Sair, Voltar e Cancelar |
| `MemoryCards.png` | Composição ilustrativa das cartas no menu e no protótipo |

Os botões usam texto TextMesh Pro sobre os sprites, com estados normal, foco, pressionado e desabilitado. As imagens decorativas não interceptam cliques. Os campos de nomes permanecem claros para facilitar leitura e edição. As cartas da composição são uma ilustração de interface; não representam implementação de novos níveis.

O conjunto gelatinoso verde, azul e prateado foi gerado como três PNGs independentes, sem palavras nem letras, a partir da especificação do usuário: “Um conjunto de três botões vazios de interface de jogo 2D cartoon, isolados em um fundo escuro sólido. Um botão verde brilhante, um botão azul brilhante e um botão cinza claro brilhante. Completamente em branco, sem texto, sem letras, sem palavras. Bordas grossas e arredondadas, relevo 3D dinâmico, textura gelatinosa brilhante, estilo fofo e divertido para um jogo infantil, altamente polido, estilo arte vetorial, asset de UI para jogo mobile.” As PNGs ficam em `Assets/UI/Menu/Illustrated/Button*-Gel.png`; os rótulos continuam sendo texto editável da interface.

O fundo é geometria nativa da UI (`MenuBackdrop`), com gradiente radial azul e símbolos discretos. Nenhuma imagem original do usuário foi sobrescrita. Os sprites finais estão dentro do projeto e não dependem da pasta Downloads ou do cache do Codex.

## Manutenção

`Memora > Aplicar identidade visual ilustrada` reaplica o tema e o conjunto atual de botões gelatinosos aos objetos existentes, preservando referências dos controllers, GUIDs das cenas, saves e configuração das fases. A ferramenta cria um backup das cenas em `TestResults/VisualTheme/Before-*` antes de salvá-las. Esse comando também integra a criação inicial das cenas pelo `MenuSceneBuilder`.

`Memora > Exportar prévias do menu` exporta renders reais da Unity para `TestResults/Menu/`. A ferramenta não altera os arquivos de save.

## Validação da substituição visual

- Unity 6000.6.8f1: **65 testes aprovados, zero falhas e zero ignorados**, incluindo navegação entre cenas, confirmação, preparação de participantes e persistência. Resultado: `TestResults/VisualTheme/tests.xml`.
- Renders reais com Direct3D 11: três telas em 1920 × 1080; menu, confirmação e configuração com seis jogadores em 1024 × 768. Conferidos visualmente, sem recortes de controles ou sobreposição dos textos.
- Cinco PNGs com canal alfa; importados como Sprite/UI e sem mipmaps. Referências das cenas e seus GUIDs preservados.
- Nenhum erro de compilação C# ou shader nos logs da aplicação e das prévias. Esta validação não inclui um novo build standalone.

Prévia principal: [MainMenu em 1920 × 1080](TestResults/Menu/MainMenu-1920x1080.png). Logs atuais: `TestResults/VisualTheme/`.

## Origem e prompts

Assets produzidos com a ferramenta integrada **imagegen**, seguindo a skill [imagegen](C:/Users/Matheus/.codex/skills/.system/imagegen/SKILL.md). As referências são `Gemini_Generated_Image_6f7t126f7t126f7t.jpg` (guia visual) e `Gemini_Generated_Image_c925y3c925y3c925.jpg` (logo). Não foi usada a alternativa CLI/API.

Prompt do logo:

> Use case: background-extraction. Production Unity UI logo asset. Reference image is the edit target. Extract the MEMORA illustrated wordmark on an ACTUAL transparent background. Preserve its identity precisely: red M, orange E, yellow M, yellow brain lightbulb replacing O, dark blue R and cyan A, thick white sticker outline, charming glossy highlights, two blue and lime memory cards behind the upper left. Keep the tiny cyan/yellow sparks surrounding bulb. Remove the navy background and all distant decorative stars and puzzle piece outside the logo. No new elements, no extra text. Wide tightly framed centered logo with small transparent padding, complete uncropped edges. High resolution crisp cartoon illustration.

Prefixo comum dos prompts verde, azul e cartas:

> Use case: style-transfer. Production sprite for Unity MEMORA UI. Input image is visual STYLE reference. Create only the requested isolated asset, ACTUAL transparent alpha background, crisp polished children's board game illustration with thick outlines and hand painted glossy dimensional shading.

Botão verde:

> One single wide horizontal blank emerald green menu button. EXACTLY like the green Novo Jogo button in the reference but REMOVE all lettering, icons, stars and floating sparkles. Glossy emerald teal face, lime inner rim, dark green outer edge, warm brown lower bevel and subtle dark navy drop shadow. Slightly bowed handmade rounded rectangular silhouette. Aspect ratio about 4:1. Almost fills the image with small transparent margins. Empty central face for real Unity text.

Botão azul:

> One single wide horizontal blank sky blue menu button. EXACTLY like the blue Continuar button in the reference but REMOVE all lettering, arrow icon and floating sparkles. Glossy blue face, pale cyan inner rim, dark blue double lower bevel and subtle dark navy shadow. Slightly bowed handmade rounded rectangular silhouette. Aspect ratio about 4:1. Almost fills the image with small transparent margins. Empty central face for real Unity text.

Cartas:

> One compact decorative cluster of three illustrated memory cards, exactly in the reference style: back-left tilted card has deep navy face with rainbow edge and tiny MEMORA logo; middle upright cream card has rainbow brain/lightbulb illustration; front-right cream card with four colorful interlocking puzzle pieces. Thick colorful beveled borders, soft glossy cartoon shading. Include one small orange jigsaw piece and a small golden reward star near the foot. No captions, no other text except tiny MEMORA on back card. All elements fully visible and separated from transparent edges. Landscape composition around 1.6:1.

Sufixo comum desses três prompts:

> No presentation sheet, no headings, no background, no watermark.

Botão prata:

> Use case: style-transfer. Production Unity sprite. Reference is STYLE ONLY. Create ONE blank silver pale ice-blue button like the reference Sair button, without text and without any icons. Wide horizontal gently bowed pill, glossy pale blue-gray face, white highlight on upper left, pale rim, muted dark blue outer beveled edge and subtle navy lower shadow. Match its cheerful polished cartoon painted style. Shape aspect 3:1, small transparent margin. ACTUAL transparent background. Empty face for Unity label. No text, no stars, no other elements.
