<div align="center">

  <img src="Assets/Art/UI/MenuPrincipal/01_logo/logo_memoria.png" alt="Logo Memória em Equipe (MEMORA)" width="420">

  <h1>Memória em Equipe</h1>

  <p><strong>Uma equipe. Muitas descobertas.</strong></p>
  <p>Jogo educativo de tabuleiro e memória para crianças de 7 a 12 anos, jogado em um mesmo tablet ou celular Android: sozinho ou com até seis participantes.</p>

  <!-- Os badges de licença e testes são informativos; não representam CI ou licença já publicados. -->
  <p>
    <a href="https://unity.com/releases/editor/archive" title="Versão do Editor usada no projeto">
      <img src="https://img.shields.io/badge/Unity-6000.6.8f1-000000?logo=unity&amp;logoColor=white" alt="Unity 6000.6.8f1">
    </a>
    <a href="https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/index.html" title="Universal Render Pipeline">
      <img src="https://img.shields.io/badge/URP-2D%2017.6-3A3A3A" alt="URP 2D 17.6">
    </a>
    <a href="https://learn.microsoft.com/dotnet/csharp/" title="Documentação do C#">
      <img src="https://img.shields.io/badge/C%23-scripts-512BD4?logo=csharp&amp;logoColor=white" alt="C#">
    </a>
    <a href="#jogar" title="Plataforma inicial">
      <img src="https://img.shields.io/badge/plataforma-Android-3DDC84?logo=android&amp;logoColor=white" alt="Plataforma Android">
    </a>
    <a href="#validacao" title="Como executar os testes; CI ainda não configurada">
      <img src="https://img.shields.io/badge/testes-EditMode%20(local)-lightgrey" alt="Testes EditMode executados localmente">
    </a>
    <a href="#licenca" title="Situação da licença do projeto">
      <img src="https://img.shields.io/badge/licen%C3%A7a-a%20definir-lightgrey" alt="Licença a definir">
    </a>
  </p>

  <p>
    <a href="#instalacao">Começar agora</a> ·
    <a href="#como-jogar">Como jogar</a> ·
    <a href="#regras">Regras do jogo</a> ·
    <a href="#validacao">Testes</a>
  </p>

</div>

<p align="center">
  <img src="Docs/imagens/menu-principal.png" alt="Menu principal com o logo, o botão Recordes e o painel Vamos jogar?" width="49%">
  <img src="Docs/imagens/tabuleiro.png" alt="Tabuleiro com as quinze casas em três cores, do Início à Chegada" width="49%">
</p>

## O problema

Jogos de memória são ótimos para a sala de aula: treinam atenção, vocabulário e associação de ideias. Mas costumam ser pensados para **uma criança por vez**, e o erro costuma ser tratado como derrota.

Em uma turma, o desafio é outro. É preciso que várias crianças joguem **no mesmo aparelho**, passando o tablet de mão em mão, sem confusão sobre de quem é a vez. Também é preciso que quem erra possa continuar e que o conteúdo cresça junto com elas: dos pares iguais às relações lógicas e às perguntas de ciências. Uma aula também acaba antes do jogo, então a partida precisa ser **salva e retomada exatamente de onde parou**.

O Memória em Equipe responde a isso com:

- um **tabuleiro de quinze casas** em que cada participante avança com a própria peça;
- **três fases** de dificuldade crescente;
- **turnos claros** e mensagens que encorajam ("Quase! Lembrem juntos onde estão essas cartas.");
- **salvamento automático** a cada passo importante.

<a id="solucao"></a>

## A solução

O jogo é um projeto **Unity 6** em 2D (Universal Render Pipeline com Renderer 2D), escrito em C#. Ele se organiza em quatro frentes:

| Frente | Responsabilidade | Onde fica |
| --- | --- | --- |
| **Telas e fluxo** | Abertura institucional, menu principal, "Preparar partida" (participantes, personagens e dificuldade), recordes e navegação entre cenas. | `Scripts/Views`, `Scripts/Controllers`, `Scripts/UI` |
| **Tabuleiro e desafios** | Trilha de quinze casas, turnos, desafios de memória das três fases, cartas vazias e especiais, chegada e classificação. | `Scripts/Gameplay`, `Scripts/Levels`, `Scripts/Multiplayer` |
| **Persistência** | Partida salva em JSON com substituição atômica, validação ao carregar e "Melhores tempos" locais por modo e dificuldade. | `Scripts/Core`, `Scripts/Models` |
| **Apresentação** | Interface ilustrada construída em tempo de execução sobre as cenas, tipografia TextMesh Pro, animações e **som sintetizado por código** (efeitos e três músicas). | `Scripts/Gameplay/Presentation`, `Scripts/Audio`, `Art/` |

A arquitetura separa **regras** de **apresentação**:

- Serviços em C# puro, como `MemorySession`, `TurnController`, `BoardJourney`, `SaveManager` e `RankingService`, decidem o que é válido.
- Os componentes Unity (Views, `GameplayUI`, `MemoryCardUI`) apenas mostram o estado e repassam os cliques.
- O `GameManager` é a raiz de composição da partida.
- A `MenuSession` persiste entre as cenas e cuida da passagem de uma tela para a outra.

Os detalhes de MVC, estados e eventos estão em [ARCHITECTURE.md](ARCHITECTURE.md).

```text
Assets/
  Scenes/            InstitutionalSplash, MainMenu, GameSetup, BoardGameplay (+ cenas legadas)
  Scripts/
    Audio/           Sintetizador, gerenciador de som e botão "Som"
    Controllers/     Fluxo de cada tela e da partida
    Core/            Sessão, estados, save, recordes e carregamento de cenas
    Gameplay/        Tabuleiro, desafios, cartas, HUD, pausa e fim de partida
    Levels/          Sessão de memória e regras de pares
    Models/          Dados de jogadores, cartas, save e recordes
    Multiplayer/     Participantes, personagens e escolha exclusiva de peças
    UI/ e Views/     Menu, Preparar partida, recordes e componentes visuais
  ScriptableObjects/ Bancos de cartas das três fases e catálogo de personagens
  Art/, UI/, Audio/  Ilustrações, fontes e sons exportados
  Editor/            Ferramentas do menu "Memora" (autoria, prévias e exportações)
  Tests/EditMode/    Testes de regras e testes que percorrem as cenas reais
Docs/                Documentação complementar e imagens deste README
```

## Sumário

- [O problema](#o-problema)
- [A solução](#solucao)
- [Instalação](#instalacao)
  - [Pré-requisitos](#pre-requisitos)
  - [Abrir o projeto](#abrir-o-projeto)
  - [Jogar no Editor](#jogar)
  - [Gerar o aplicativo Android](#gerar-o-aplicativo)
  - [Validação e documentação](#validacao)
- [Como jogar](#como-jogar)
- [Regras do jogo](#regras)
- [Contribuidores e licença](#contribuidores-licenca)

<a id="instalacao"></a>

## Instalação

<a id="pre-requisitos"></a>

### Pré-requisitos

- **Unity Hub** com o Editor **Unity 6000.6.8f1** e o módulo **Android Build Support**, incluindo **OpenJDK** e **Android SDK & NDK Tools** (marque os três ao instalar o módulo pelo Hub).
- Um aparelho **Android 8.0 ou superior**, a versão mínima configurada no projeto, com a depuração USB ativada, para testar no dispositivo. Tablets são o formato recomendado para jogar em grupo.
- Computador de desenvolvimento com Windows: os comandos desta página usam PowerShell.
- Alguns gigabytes livres para a pasta `Library/`, que o Unity gera na primeira abertura (cerca de 2 GB hoje).
- Opcional: Visual Studio ou Rider para editar os scripts.

Não há dependências fora do Unity. Os pacotes usados, como Input System, TextMesh Pro, URP 2D e Test Framework, já estão declarados em `Packages/manifest.json`.

<a id="abrir-o-projeto"></a>

### Abrir o projeto

**1. Adicione o projeto ao Unity Hub.**

Em **Projects → Add → Add project from disk**, selecione a pasta deste repositório e abra com a versão **6000.6.8f1**. A primeira importação demora alguns minutos: o Unity recompila os scripts e gera a pasta `Library/`.

**2. Abra a primeira cena.**

Abra `Assets/Scenes/InstitutionalSplash.unity` para ver o jogo como ele começa de verdade, ou `Assets/Scenes/MainMenu.unity` para ir direto ao menu.

> [!NOTE]
> Abrir `GameSetup` ou `BoardGameplay` diretamente também funciona: ao entrar em Play Mode, a sessão leva o jogo de volta ao menu principal, porque cada partida precisa nascer do menu.

<a id="jogar"></a>

### Jogar no Editor

Com a cena aberta, clique em **Play**. O caminho completo de uma partida é:

```mermaid
flowchart LR
    A["Abertura (UFRPE, UAST e LEIA)"] --> B["Menu principal"]
    B -->|"Novo Jogo"| C["Preparar partida"]
    B -->|"Continuar"| D["Tabuleiro"]
    C -->|"Iniciar partida"| D
    D -->|"Salvar e voltar"| B
    D -->|"Todos chegaram"| E["Fim de partida"]
    E -->|"Jogar novamente"| C
    E -->|"Voltar ao menu"| B
```

O botão redondo com o alto-falante, no canto do menu e no cabeçalho da pausa, liga e desliga o som. A escolha fica guardada para a próxima vez.

<a id="gerar-o-aplicativo"></a>

### Gerar o aplicativo Android

**1. Mude a plataforma.** Abra **File → Build Profiles**, selecione **Android** e clique em **Switch Platform**. Na primeira vez, o Unity reimporta os recursos para Android, o que leva alguns minutos.

**2. Ajuste o Player Settings** (botão **Player Settings** na mesma janela):

- **Package Name:** defina o identificador do aplicativo, por exemplo `br.edu.suainstituicao.memora`. Ele ainda não foi configurado para Android neste projeto.
- **Default Orientation:** escolha **Landscape Left** ou **Auto Rotation** com apenas as duas opções *Landscape* marcadas. A interface é desenhada na horizontal, e hoje o projeto ainda permite girar para retrato.
- **Minimum API Level:** o projeto já usa **API 26 (Android 8.0)**, com **IL2CPP** e **ARM64**.

**3. Confira a lista de cenas.** `InstitutionalSplash` deve ser a primeira, seguida de `MainMenu`, `GameSetup` e `BoardGameplay`. `GameplayPrototype` e `SampleScene` são cenas legadas e não fazem parte do caminho atual do jogo.

**4. Gere o aplicativo.**

- **Build And Run**, com o aparelho conectado por USB, instala e abre o jogo direto no Android.
- **Build** gera um arquivo `.apk` para instalar manualmente. Salve-o fora do repositório.
- Para publicar na Google Play, marque **Build App Bundle (Google Play)** e configure uma chave de assinatura em **Publishing Settings**.

O save e os recordes ficam na pasta de dados do aplicativo (`Application.persistentDataPath`), nos arquivos `memora-save.json` e `memora-records.json`:

| Onde | Pasta |
| --- | --- |
| Aparelho Android | `Android/data/<Package Name>/files/`. Desinstalar o aplicativo apaga os dados. |
| Editor no Windows | `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Memora\` |

Apagar esses arquivos recomeça o jogo do zero.

**Decisões técnicas para Android, já configuradas no projeto:**

- **Texturas:** cartas, personagens, tabuleiro e fundos usam **ASTC 4×4** só no perfil Android. No PC continuam sem compressão. As cartas dos três bancos são carregadas junto com a cena do tabuleiro, e sem compressão elas ocupariam cerca de 75 MB de memória (cálculo); em ASTC 4×4, cerca de 19 MB. A perda foi medida imagem por imagem: PSNR mediano de 42,8 dB, mínimo de 37,3 dB, e comparações lado a lado sem diferença visível, inclusive nos nomes escritos nas cartas. Botões, etiquetas e logos não foram alterados. Para reaplicar em imagens novas, use **Memora → Otimizar texturas para Android (ASTC 4x4)**.
- **Taxa de quadros:** em celulares e tablets o jogo pede 60 FPS (o padrão do Unity nesses aparelhos é 30), para que viradas de carta e pulos das peças fiquem suaves.
- **Renderização:** o HDR do URP está desligado. Nenhuma cena usa pós-processamento nem luzes 2D, então ele só dobrava o tamanho do buffer de cor.
- **Gravação de arquivos:** save e recordes são gravados num arquivo temporário que depois substitui o original (`SafeFile`). Se a plataforma não oferecer `File.Replace`, a gravação usa uma cópia sobre o arquivo, em vez de falhar.

<a id="validacao"></a>

### Validação e documentação

Os testes usam o **Unity Test Framework** e ficam em `Assets/Tests/EditMode/`. Há dois tipos:

- **testes de regras**, que não abrem cenas: pares, turnos, fases, cartas especiais, save, recordes e síntese de som;
- **testes de integração**, que entram em Play Mode, percorrem as cenas reais com um save temporário isolado e salvam capturas da interface em `TestResults/Gameplay/Previews/`.

**No Editor:** abra **Window → General → Test Runner**, escolha **EditMode** e clique em **Run All**. A execução completa leva alguns minutos, troca de cena e toca os sons do jogo.

**Em lote:** feche o projeto no Editor (duas instâncias não podem abrir a mesma pasta) e, no PowerShell, na raiz do repositório, execute:

```powershell
New-Item -ItemType Directory -Path TestResults -Force | Out-Null
& 'C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath "$PWD" `
  -runTests -testPlatform EditMode `
  -testResults "$PWD\TestResults\editmode.xml" `
  -logFile "$PWD\TestResults\editor.log"
```

Ajuste o caminho do executável se o Unity estiver instalado em outra pasta. O Test Runner encerra o processo sozinho; não acrescente `-quit`.

> [!NOTE]
> Última execução completa, em 25/11/2026: **314 testes aprovados e nenhuma falha.** O teste de integração percorre a partida inteira em tempo real e tem limite de 10 minutos.

**Sonda de desempenho (opcional):** `PerformanceProbeTests` mede, no Editor, o tempo dos marcadores do Unity (reconstrução de Canvas, scripts), as alocações de memória por frame e as texturas carregadas, numa cena vazia, no menu e num desafio aberto. O resultado é gravado em `TestResults/Gameplay/performance-*.json`. Ela é marcada como `[Explicit]`: rode-a selecionando o teste pelo nome no Test Runner. Os números do Editor incluem o trabalho do próprio Editor e servem para comparar duas execuções na mesma máquina, não para estimar o desempenho em aparelho.

Com o projeto aberto, o menu **Memora** do Editor reúne as ferramentas de autoria:

| Comando | O que faz |
| --- | --- |
| **Exportar prévias do menu** | Gera capturas reais das telas do menu. |
| **Exportar sons (WAV)** | Grava os 27 efeitos e as 3 músicas em `Assets/Audio/SFX` e `Assets/Audio/Music`, para ouvir ou entregar a um sonoplasta. |
| **Exportar sprites de Preparar partida / da tela de fim de partida (PNG)** | Grava os ícones desenhados por código como imagens transparentes. |
| **Otimizar texturas para Android (ASTC 4x4)** | Aplica a compressão Android às pastas de cartas, personagens, tabuleiro e fundos, sem mudar as configurações do PC. |
| **Construir gameplay de tabuleiro** | Ferramenta de autoria: **recria** a cena `BoardGameplay`. Não use para abrir o jogo nem depois de ajustes manuais na cena. |

Documentação complementar:

| Assunto | Referência |
| --- | --- |
| Arquitetura, estados e eventos | [ARCHITECTURE.md](ARCHITECTURE.md) |
| Menu principal, hierarquia e persistência | [MAIN_MENU.md](MAIN_MENU.md) |
| Identidade visual e sprites | [VISUAL_IDENTITY.md](VISUAL_IDENTITY.md) |
| Tipografia (Titan One e Quicksand) | [TYPOGRAPHY.md](TYPOGRAPHY.md) |
| Primeira versão do tabuleiro | [Docs/BoardGameplay.md](Docs/BoardGameplay.md) |
| Relatório da base inicial | [IMPLEMENTATION_REPORT.md](IMPLEMENTATION_REPORT.md) |

> [!NOTE]
> Esses documentos registram as entregas no momento em que foram feitas. Alguns descrevem etapas anteriores, como partidas de 2 a 6 participantes e a equipe avançando junta. Quando houver divergência, valem as regras desta página e o código.

<a id="como-jogar"></a>

## Como jogar

**1. Monte a equipe.** Em **Novo Jogo**, escolha quantas pessoas vão jogar, de 1 a 6, e escreva o nome de cada uma. O botão azul do cartão troca o personagem: são seis peças, e cada uma pertence a um único participante. Por fim, escolha a dificuldade.

<p align="center">
  <img src="Docs/imagens/preparar-partida.png" alt="Tela Preparar partida com quatro jogadores, seus personagens e a escolha da dificuldade" width="80%">
</p>

**2. Encontre os pares.** Na sua vez, abre-se o **seu** desafio. Vire duas cartas: se formarem par, ele fica marcado e você continua jogando. Se não formarem, as cartas voltam para baixo e a vez passa para a próxima pessoa. Seus pares encontrados ficam guardados até a sua vez voltar.

<p align="center">
  <img src="Docs/imagens/desafio-memoria.png" alt="Desafio da casa 1 com cartas viradas, pares marcados em verde e o progresso de pares" width="80%">
</p>

**3. Avance pela trilha.** Completar o desafio leva a sua peça uma casa adiante, e você já começa o desafio da nova casa. A trilha muda de cor a cada fase: azul (casas 1 a 5), vermelha (6 a 10) e amarela (11 a 15).

**4. Chegue junto com a equipe.** Quem alcança a casa 15 recebe a sua colocação e torce pelos outros. A partida termina quando todos chegam. A tela final mostra a classificação e o tempo de cada um, e um tempo melhor que todos os anteriores ganha o selo **Novo recorde!**.

<a id="regras"></a>

## Regras do jogo

| Regra | Comportamento |
| --- | --- |
| **Participantes** | De 1 a 6 no mesmo aparelho, cada um jogando na sua vez. Nomes são opcionais, e cada personagem pertence a um único participante. Ao reduzir e voltar a aumentar a quantidade, quem é adicionado de novo recupera o nome e a peça, se ela ainda estiver livre. |
| **Trilha e fases** | Quinze casas, cada uma com um desafio. **Casas 1 a 5:** pares de cartas iguais, com 110 ilustrações em sete temas (natureza, alimentos, corpo, escola…). **Casas 6 a 10:** *Memória das Conexões*, que forma pares de cartas diferentes que combinam (chave e fechadura, copo e suco), com 53 pares e uma explicação ao final. **Casas 11 a 15:** *Perguntas e Respostas*, que junta cada pergunta à carta com a sua resposta, com 80 perguntas sobre temas como fotossíntese, rotação da Terra e reciclagem. Em nenhuma das três fases um participante recebe de novo uma carta que já lhe foi sorteada (a mesma imagem, o mesmo par de conexão ou a mesma pergunta) enquanto o banco tiver cartas inéditas para ele. O histórico é de cada participante, então outra peça pode receber as mesmas cartas, e ele é guardado no save. Só se o banco se esgotar para alguém, por exemplo depois de muitos "Volte uma casa", voltam as cartas vistas há mais tempo, e o jogo registra o aviso. |
| **Dificuldade** | Escolhida uma vez por partida e igual para todos. Ela muda apenas a quantidade de cartas por fase: **Fácil** tem 10, 10 e 10; **Médio** tem 10, 14 e 18; **Difícil** tem 18, 20 e 24. Todo desafio tem 2 cartas que não formam par: duas vazias, ou uma vazia e uma especial. |
| **Turnos** | Par encontrado: a vez continua. Par errado: as cartas voltam para baixo e a vez passa para o próximo participante que ainda não chegou. Errar não tira pontos nem elimina ninguém. Sozinho, o jogador apenas tenta de novo. |
| **Carta vazia** | "Nada por aqui!" A carta fica revelada e, havendo outro participante, a vez passa. Sozinho, o jogador continua procurando. |
| **Cartas especiais** | Sorteadas para cada participante: até 3 por fase, entre as casas 2 e 14, nunca na saída nem na chegada. **Avance uma casa** e **Volte uma casa** movem a peça. **Passar a vez** guarda o desafio para a próxima rodada e não aparece em partidas solo. **Embaralhamento** troca de lugar as cartas ainda em jogo. Cada carta age uma única vez, mesmo depois de salvar e continuar. |
| **Chegada e classificação** | A colocação segue a ordem de chegada à casa 15, e quem chegou não joga mais. A partida termina quando ninguém resta na corrida. |
| **Desistir** | Disponível no menu de pausa, sempre com confirmação. A peça fica esmaecida e os demais continuam. Se restarem só dois na corrida, quem fica vence ou recebe a próxima colocação, e a partida termina. Em partida solo, o jogo é encerrado. |
| **Pausa, salvar e continuar** | A pausa congela cartas, peças e tempo. A partida é salva a cada par encontrado, a cada troca de turno e ao sair. **Continuar** reabre cada desafio inacabado exatamente como estava: as mesmas cartas nos mesmos lugares. |
| **Tempo e recordes** | O relógio de cada participante só corre enquanto ele está, de fato, jogando o próprio desafio. Pausas, faixas de turno, movimento das peças e a janela fora de foco não contam. Os **Melhores tempos** (top 10) são separados em *Solo* e *Multiplayer* e, dentro de cada um, por dificuldade. |
| **Som** | Efeitos e três músicas (menu, tabuleiro e comemoração) gerados por código. A música abaixa durante a pausa. O botão **Som** silencia tudo, e essa preferência não faz parte do save da partida. |

As regras ficam nos serviços em C#: botões desabilitados e animações orientam a criança, mas a decisão final é sempre do código de regras. Por isso pausar, salvar ou fechar o jogo no meio de uma animação nunca repete nem desfaz uma jogada.

<a id="contribuidores-licenca"></a>

## Contribuidores e licença

### Contribuidores

Sugestões de conteúdo educativo, melhorias de acessibilidade, testes e relatos de problemas são bem-vindos.

Antes de enviar uma alteração:

- descreva o problema e o comportamento esperado;
- mantenha as regras nos serviços em C#, fora das Views;
- execute os testes da área modificada.

Para incluir cartas, use os bancos em `Assets/ScriptableObjects/Gameplay/`: `CartasEducativasFase1`, `CartasConexoesFase2` e `CartasPerguntasFase3`. Os testes desses bancos conferem se cada fase continua com cartas suficientes para todas as dificuldades.

<!-- Adicione aqui os nomes e perfis das pessoas que contribuíram com o projeto. -->

O jogo abre com as marcas da **UFRPE/UAST** e do **LEIA**.

<a id="licenca"></a>

### Licença

A licença do jogo ainda não foi definida neste repositório. Ela deve ser formalizada com a inclusão de um arquivo `LICENSE` e a identificação dos titulares dos direitos autorais, inclusive das ilustrações.

As fontes **Titan One** e **Quicksand** são distribuídas sob a licença SIL Open Font License. A **Memora Rounded**, usada em "Preparar partida", é derivada da Quicksand e mantém a mesma licença. Os textos das licenças estão junto aos arquivos em `Assets/UI/Fonts/`.

Organização da documentação inspirada no README do projeto Ponto Aqui, por sua vez inspirado no [README do Downshift](https://github.com/downshift-js/downshift#readme).
