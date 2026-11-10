# Arquitetura do MEMORA

## 1. Inspeção e decisões

Projeto inspecionado: Unity **6000.6.8f1**, Windows, Universal 2D, **URP 17.6.0**, Renderer 2D e câmera ortográfica. Pacotes existentes relevantes: Input System **1.20.1**, uGUI/TextMeshPro **2.6.0**, Tilemap **1.0.0**, Tilemap Extras **9.0.1** e Test Framework **1.8.0**. O projeto usa exclusivamente o novo Input System (`activeInputHandler: 1`). Nenhum pacote foi adicionado.

Na inspeção inicial havia um ScriptableObject vazio (`teste.cs`), os recursos de boas-vindas e um modelo de cena do template. Após a criação da arquitetura, esses exemplos foram removidos a pedido do usuário, junto com o pacote de tutoriais do Editor e suas dependências exclusivas. A SampleScene foi mantida como cena inicial; os assets de URP, Renderer 2D, volume e Input System mantêm suas referências e GUIDs. Não havia repositório Git inicializado nesta pasta.

A base separa serviços C# de componentes Unity. Um único `Memora.Runtime.asmdef` delimita os scripts novos e referencia os assemblies já instalados `UnityEngine.UI` e `Unity.TextMeshPro`. Os namespaces internos deixam os limites claros sem multiplicar assemblies prematuramente. Testes têm seu próprio assembly exclusivo de Editor.

Não há Singleton, contêiner de injeção, event bus global, rede ou alteração do pipeline de renderização. O `GameManager` é a raiz de composição da cena: ele cria e expõe serviços locais, enquanto componentes recebem sua referência pelo Inspector. Uma futura divisão de assemblies pode separar domínio e apresentação se o tamanho da equipe justificar.

## 2. MVC, State e Observer

**Model:** `CardData`, `LevelDefinition` e `BoardData` são configurações reutilizáveis. `PlayerData` identifica participantes. `CardModel`, `MemorySession`, os serviços de jogadores, tabuleiro, níveis e pontuação guardam o estado da sessão. `BoardPosition` é um endereço inteiro, sem coordenadas de mundo, pixels, câmera ou dependência de objetos de cena.

**View:** `CardView`, `BoardView` e `PlayerPiece` apresentam os dados. `UIManager` observa o estado e atualiza rótulos opcionais. O `CardView` emite o clique bruto, mas não decide se uma seleção é válida. A troca de sprite pode receber animação posteriormente sem mudar as regras.

**Controller:** `CardController` traduz os cliques em pedidos à `MemorySession`, verifica o estado Playing e aplica a pontuação de pares válidos. Seu temporizador determina quando esconder um erro; o serviço só decide quais cartas podem ser selecionadas. `BoardTile` encaminha seleção de casas para `BoardManager`; a regra futura do desafio decide o efeito.

**State:** `GameStateMachine` contém o grafo de transições abaixo e emite `StateChanged(previous, current)` somente quando a transição é aceita. Transições repetidas, destinos desconhecidos e transições síncronas dentro do próprio evento são rejeitados.

| Estado atual | Destinos permitidos |
| --- | --- |
| MainMenu | Preparing |
| Preparing | Playing, MainMenu |
| Playing | Paused, Preparing, Finished, MainMenu |
| Paused | Playing, MainMenu |
| Finished | Preparing, MainMenu |

Use os métodos de `GameManager` para coordenar o jogo. `TryBeginPreparation` abre Preparing para a seleção da equipe; `TryPrepareGame` valida participantes, níveis e tabuleiro antes de alterar serviços. `TryStartPlaying` exige uma sessão configurada. `TryRestoreGame` valida o id de nível salvo e restaura roster/placar no início desse nível. `TryCompleteLevel` só aceita Playing, avança para Preparing no próximo nível e chega a Finished no último. Uma nova partida reinicia níveis, turnos, cartas, peças e pontuação. O acesso direto à máquina é útil para observar/testar; mudar estados diretamente em código de gameplay pode contornar as pré-condições do coordenador.

**Observer:** eventos C# pertencem às instâncias que produzem os dados. O diretório `Events` contém payloads tipados, não um serviço global. Inscrições de componentes são feitas em `OnEnable` e removidas em `OnDisable`. Ao retornar, Views/HUD consultam o estado atual; desabilitar e reabilitar um componente não deve duplicar notificações.

## 3. Diretórios

Árvore final de organização, incluindo as configurações necessárias do template:

```text
Assets/
  Art/
    Sprites/
    Backgrounds/
    Cards/
    Board/
    Icons/
  Audio/
    Music/
    SFX/
  Prefabs/
    Cards/
    Board/
    Players/
    UI/
  Scenes/                       # existente: SampleScene
  ScriptableObjects/
    Cards/
    Levels/
    Board/
  Scripts/
    Core/
    Models/
    Views/
    Controllers/
    Events/
    Levels/
      Memory/
      Logic/
      Reconstruction/
    Board/
    Multiplayer/
    UI/
  UI/
  Tests/
    EditMode/
    PlayMode/
  Settings/                     # URP, Renderer 2D, volume e Input System
  Editor/                       # geração, manutenção e prévias das cenas do menu
  TextMesh Pro/                 # fontes, shaders e recursos essenciais da interface
```

Art e Audio recebem recursos visuais/sonoros; Prefabs recebe componentes montados no Editor; ScriptableObjects recebe assets de configuração; UI recebe layouts e recursos próprios das telas. Scripts contém implementação. Tests/EditMode contém a suíte atual; Tests/PlayMode fica reservado para integração em cenas quando essas existirem. Logic e Reconstruction estão reservados e documentados como extensões futuras, sem classes artificiais ou métodos vazios. Os `.meta` acompanham os assets; exemplos removidos levaram também seus respectivos `.meta`. A pasta Settings permanece porque é referenciada pelas configurações gráficas e de entrada.

Na raiz, Packages e ProjectSettings fazem parte do projeto Unity e precisam ser mantidos. Library, Temp, Logs, UserSettings e os arquivos de IDE são usados ou regenerados pelo Editor; o `.gitignore` os exclui do controle de versão. As preferências existentes em `.vscode` foram mantidas para o ambiente de desenvolvimento.

## 4. Responsabilidades dos scripts

| Pasta | Scripts | Responsabilidade |
| --- | --- | --- |
| Core | `GameManager` | Compor serviços da cena, validar preparação, iniciar/pausar/retomar/concluir e validar a identidade de quem posiciona peças. |
| Core | `GameState`, `GameStateMachine` | Vocabulário do fluxo e transições válidas, com evento de mudança. |
| Core | `LevelManager` | Validar/copiar a sequência, manter índice atual e avançar sem repetir o último nível. |
| Core | `ScoreManager` | Pontuação coletiva, incremento não negativo, proteção contra overflow e evento de atualização. |
| Models | `CardData` | Id único, nome, sprite e id de associação de uma carta; não guarda revelação ou acerto. |
| Models | `CardModel` | Instância de carta em execução: revelada/oculta, resolvida e evento Changed. |
| Models | `PlayerData` | Id, nome e cor do participante; sem placar individual. |
| Models | `BoardPosition` | Endereço lógico com igualdade e hash para consultas em dicionário. |
| Models | `BoardTileData`, `BoardData` | Posição, transitabilidade, id de desafio e coleção estática de casas. |
| Levels | `LevelKind`, `LevelDefinition` | Tipo, id, nome, cartas e pontos por associação; validação da configuração. |
| Levels/Memory | `IMatchValidator`, `MatchValidator` | Contrato de regra e associação padrão por ids distintos e mesma associação. |
| Levels/Memory | `MemorySession` | Selecionar até duas cartas; resolver acerto, bloquear terceiro clique e ocultar erro explicitamente. |
| Views | `CardView` | Observar CardModel, trocar frente/verso e publicar clique bruto. |
| Views | `BoardView` | Converter coordenadas lógicas/mundo e ordenar sprites; projeção própria ou Grid opcional. |
| Controllers | `CardController` | Ligar slots de cartas à sessão, validar entrada, temporizar erro e conceder pontos uma vez por par. |
| Board | `BoardManager` | Consultar/selecionar casas e manter posições das peças por id. |
| Board | `BoardTile` | Posicionar o sprite de uma casa e encaminhar o clique, durante Playing. |
| Board | `PlayerPiece` | Observar posição/cor do jogador e apresentar sua peça sem gravar no asset. |
| Multiplayer | `PlayerManager` | Cadastro local até seis participantes, validação do mínimo de dois e turnos opcionais circulares. |
| Events | `MatchResolvedEvent`, `PieceMovedEvent` | Dados imutáveis de associação resolvida e de posicionamento de peça. |
| UI | `UIManager` | Atualizar labels de equipe, estado, nível e participante atual por eventos. |

Todos os campos privados serializados usam `camelCase`, e tipos/propriedades/métodos usam PascalCase. Listas de configuração são expostas por interfaces somente de leitura, sem setters de runtime nos ScriptableObjects. O Inspector pode editar configurações, mas a partida nunca escreve estado de execução nos assets.

## 5. Fluxo de comunicação

```mermaid
flowchart TD
    Config[CardData / LevelDefinition / BoardData] --> GM[GameManager]
    GM --> State[GameStateMachine]
    GM --> Levels[LevelManager]
    GM --> Players[PlayerManager]
    GM --> Score[ScoreManager]
    GM --> Board[BoardManager]
    View[CardView: clique] --> Controller[CardController]
    Controller --> Session[MemorySession + MatchValidator]
    Session --> Model[CardModel]
    Model -->|Changed| View
    Session -->|PairResolved| Controller
    Controller --> Score
    State --> HUD[UIManager]
    Levels --> HUD
    Players --> HUD
    Score --> HUD
    Tile[BoardTile: clique] --> Board
    Board -->|PieceMoved / BoardChanged| Piece[PlayerPiece + BoardView]
```

Uma solicitação aceita revela a carta no model; a View recebe Changed. Na segunda seleção, a sessão valida o par. Um acerto deixa as cartas resolvidas e emite PairResolved; o Controller soma os pontos configurados; ScoreChanged atualiza o HUD. Um erro mantém as duas cartas visíveis, bloqueia outras seleções e aguarda o temporizador do Controller para ocultá-las.

A pausa é lógica: o Controller deixa de aceitar seleções e não avança o temporizador de erro. `Time.timeScale` não é alterado globalmente. Novos controladores, timers e animações que devam pausar precisam observar o estado explicitamente. A sessão não depende de `Update`, corrotinas, UI ou tempo da Unity.

Não há passagem de turno ou conclusão automática do nível de memória nesta base. O serviço expõe `MemorySession.IsCompleted`; uma regra futura pode decidir quando chamar `GameManager.TryCompleteLevel`. De modo semelhante, `PlayerManager.TryAdvanceTurn` só é chamado quando a regra cooperativa exigir turnos.

## 6. Como adicionar cartas

1. Em `Assets/ScriptableObjects/Cards`, use **Create > Memora > Card**.
2. Preencha **Id**, **Display Name**, **Image** e **Association Id**.
3. Crie duas cartas com ids diferentes e a mesma associação. Exemplo: `maca-imagem` e `maca-palavra`, ambas com `Association Id = maca`. A imagem pode ser compartilhada por assets; o id da carta deve continuar único.
4. Coloque ambas na lista Cards do LevelDefinition de memória. Cada associação precisa ter quantidade par de cartas, com no mínimo duas cartas no nível. Repetir o mesmo CardData duas vezes é rejeitado por repetir o id; crie dois assets distintos quando quiser faces idênticas.

A ausência de sprite não impede os testes de regras, mas uma carta visível precisa de imagem atribuída. Arte final, áudio, fontes legíveis, contraste e pistas acessíveis devem ser produzidos na etapa de apresentação.

## 7. Como adicionar níveis

1. Em `Assets/ScriptableObjects/Levels`, use **Create > Memora > Level**.
2. Preencha id único, nome e Kind (`Memory`, `Logic` ou `Reconstruction`). Pontos por par devem ser positivos.
3. Para Memory, configure Cards conforme a validação acima e o número de CardViews da cena. A base usa a ordem da lista; embaralhamento e geração automática de slots são extensões futuras.
4. Adicione o asset a **Level Sequence** do GameManager na ordem desejada.
5. Implemente as regras de Logic e Reconstruction nas pastas correspondentes, com models/serviços próprios e componentes que recebam referências explícitas. O LevelManager representa o progresso e não precisa conhecer essas regras.

Os tipos Logic e Reconstruction já podem participar da sequência como configurações, mas seus desafios ainda não existem. O LevelManager não carrega cenas; no fluxo do menu, MenuSession navega usando SceneName do LevelDefinition, inicialmente GameplayPrototype. `TryCompleteLevel` recebe a decisão do controlador do desafio; não é uma validação genérica de vitória. O botão CompleteLevel pode servir à verificação manual do fluxo e deve ser acionado pela regra de conclusão na implementação final.

## 8. Integração futura do tabuleiro 2.5D

`BoardManager` trabalha com um tabuleiro esparso: apenas as posições cadastradas existem, inclusive coordenadas negativas. Duplicatas são rejeitadas antes de substituir a configuração atual. A consulta e a movimentação não dependem do SpriteRenderer.

`BoardView` implementa a projeção isométrica local `x = (X - Y) * largura / 2`, `y = (X + Y) * altura / 2`, com a transformação de seu GameObject aplicada ao resultado. `WorldToLogical` faz o caminho inverso para o centro da célula mais próxima. Para uma célula clicável, prefira a posição já configurada em BoardTile a reconstruir a posição a partir do ponteiro.

Pode-se atribuir um `Grid` ao BoardView. Nesse caso, o Grid define a projeção via `GetCellCenterWorld`/`WorldToCell`, permitindo **Isometric** e Tilemap sem mudar as regras. Configure o layout/cell size e os pivôs dos sprites no Editor. Cada casa interativa pode ter um BoardTile e Collider2D sobre o Tilemap; uma integração futura pode mapear o collider do Tilemap diretamente para o endereço lógico.

O BoardView aplica Sorting Layer configurável (Default funciona imediatamente) e Sorting Order por Y visual: sprites mais baixos ficam à frente. PlayerPiece recebe offset de uma unidade acima da própria casa. Ajuste Sorting Steps Per Unit conforme a escala do tabuleiro, mantenha ordens no intervalo da Unity e use pivôs na base dos sprites. SortingGroup ou ordenação própria será útil para peças com múltiplos sprites. Nenhuma Sorting Layer foi adicionada em ProjectSettings.

`BoardManager.TileSelected` publica o `BoardTileData`, incluindo ChallengeId. Um futuro controlador escuta esse evento para oferecer movimento ou abrir desafios. `GameManager.TryPlacePlayer(id, position)` valida Playing e o cadastro do jogador, e encaminha para a operação lógica que exige uma casa existente e transitável. A peça visual segue o evento PieceMoved.

O posicionamento atual é básico: não calcula caminhos, distância, ocupação, consumo de turno ou animação. Jogadores podem compartilhar uma casa. O BoardManager aceita ids genéricos como serviço; o código do jogo deve usar TryPlacePlayer para validar participantes. Uma peça sem posição cadastrada permanece oculta, até o controlador de preparação definir sua posição inicial durante Playing.

## 9. Configuração no Inspector

As cenas MainMenu, GameSetup e GameplayPrototype e o prefab MenuSession foram acrescentados na etapa posterior de menu, por APIs do Editor, com referências conectadas. Consulte [MAIN_MENU.md](MAIN_MENU.md) para abrir esse fluxo. A SampleScene original permanece preservada. As instruções abaixo são para montar a futura cena de cartas/tabuleiro, ainda sem os desafios completos; não é necessário editar YAML manualmente.

1. **Configurações:** crie dois CardData associados e um LevelDefinition Memory. Para a primeira verificação, use somente esse nível com duas cartas.
2. **GameRoot:** adicione GameManager. Em **Initial Players**, crie de 2 a 6 elementos com Id único, Display Name e Color. Adicione os níveis em **Level Sequence**. **Board Data** é opcional e pode permanecer vazio na verificação das cartas.
3. **Entrada:** mantenha a câmera ortográfica da SampleScene e acrescente **Physics 2D Raycaster**. Crie um **EventSystem** com **InputSystemUIInputModule** e ações de UI configuradas. O projeto usa o novo Input System; configure o módulo correspondente ao criar o EventSystem. Os sprites clicáveis precisam de Collider2D e devem estar nas camadas alcançadas pelo Raycaster.
4. **Cartas:** crie um GameObject por carta com SpriteRenderer, Collider2D ajustado e CardView. Atribua **Sprite Renderer** (ou deixe a referência local ser resolvida em Awake) e um **Back Sprite**. O sprite da frente vem do CardData. Posicione cada carta no campo de visão.
5. **CardController:** adicione uma única instância para o desafio de memória. Atribua **Game Manager**, **Card Views** sem nulos/duplicatas, na mesma ordem e quantidade de Cards do nível, e **Mismatch Display Seconds**. Os slots são fixos nesta etapa; níveis com outro tamanho de deck precisam de um conjunto de Views correspondente.
6. **HUD:** crie um Canvas com seus rótulos TextMeshPro e UIManager. Atribua **Game Manager** e os labels de pontuação, estado, nível e participante. Labels são opcionais. Se solicitado pela Unity, importe os recursos essenciais do TMP pelo diálogo do Editor.
7. **Botões:** no Button.onClick, arraste GameRoot e selecione `GameManager.PrepareGame`, `StartPlaying`, `Pause`, `Resume` e `ReturnToMenu`, conforme cada tela. Preparar e iniciar são ações separadas. `CompleteLevel` permite verificar o avanço manualmente. Canvas e elementos de UI devem ter sua configuração normal de GraphicRaycaster.
8. **Tabuleiro opcional:** crie um BoardData em **Create > Memora > Board**, cadastre Tiles com Position, Is Walkable e Challenge Id e atribua-o ao GameManager. Adicione BoardView ao objeto do tabuleiro; configure Cell Size, projeção e Sorting Layer. O Grid é opcional.
9. **Casas:** adicione BoardTile, SpriteRenderer e Collider2D para cada casa visual; preencha **Game Manager**, **Board View** e **Position** com uma casa do asset. O sprite é escolhido no SpriteRenderer. A configuração lógica não instancia prefabs automaticamente.
10. **Peças:** adicione PlayerPiece e SpriteRenderer a cada peça; atribua **Game Manager**, **Board View** e **Player Id** exatamente como no cadastro. Um controlador de preparação/movimento deve chamar TryPlacePlayer quando Playing começar. O sprite usa a cor do participante.

Para um cadastro de participantes por uma tela futura, use `gameManager.Players.TryRegister(new PlayerData(id, nome, cor))` antes de PrepareGame. Se já houver um cadastro no serviço, ele será usado e validado; caso contrário, Initial Players serve como configuração inicial do Inspector. Um cadastro parcial não é substituído silenciosamente pelo cadastro do Inspector. A configuração do serviço copia a lista, inclusive quando ela vem de Players.Players.

Os serviços C# não são componentes e não devem ser arrastados para GameObjects. Atribua a instância de GameManager aos componentes, em vez de buscar objetos globalmente. Dois GameManagers em objetos distintos representam sessões distintas; use a mesma referência em todos os componentes de uma partida.

## 10. Testes e continuidade

O assembly EditMode exercita o grafo de estados, limites/cadastro/turnos de jogadores, associações, bloqueios de seleção, pontuação, consultas/posicionamento lógico, sequência de níveis, fluxo de partida e projeção/sorting. Inclui proteção contra reentrada em eventos. Um UnityTest entra em Play Mode com `EnterPlayMode` e retorna com `ExitPlayMode` para verificar os callbacks reais do Controller, a pausa e a ausência de pontuação duplicada após reativação. Os testes com ScriptableObjects usam instâncias temporárias e SerializedObject para simular a configuração do Inspector, sem criar assets permanentes.

Consulte [IMPLEMENTATION_REPORT.md](IMPLEMENTATION_REPORT.md) para distinguir compilação, execução efetiva e limitações. Veja [README.md](README.md) para rodar o Test Runner.

Próximas etapas recomendadas:

1. Montar a cena de verificação no Editor, com duas cartas, dois participantes e HUD; verificar entrada, pausa e ciclos de ativação em Play Mode.
2. Criar prefabs reutilizáveis de carta, casa e peça usando o Editor, mantendo seus GUIDs sob controle de versão.
3. Definir critérios pedagógicos e cooperativos: conclusão de cada desafio, dicas, turnos opcionais e duração da partida. Implementar as regras específicas em serviços testáveis.
4. Implementar geração de cartas/tabuleiro e embaralhamento com seed para testes reproduzíveis. Separar apresentações por tipo de nível.
5. Produzir arte, sons e UI acessível, com alvos grandes, texto legível e sinais que não dependam somente de cor.
6. Expandir os testes de PlayMode para os desafios e realizar um build Windows. O menu posterior já acrescenta persistência por checkpoint e carregamento de cenas; áudio e multiplayer online ficam fora desta fase.

## 11. Menu, preparação e persistência

O fluxo de telas posterior à arquitetura está descrito em [MAIN_MENU.md](MAIN_MENU.md). MenuSession conserva explicitamente a composição entre as cenas e utiliza os managers existentes. SaveManager lê/grava JSON em Application.persistentDataPath, com versão de formato, validação e substituição atômica. SceneLoader aplica fade e impede navegação simultânea. Os Views emitem eventos C# e não contêm regras de salvamento. A restauração atual é o início do nível salvo, com a mesma equipe, progresso entre níveis e pontuação coletiva.
