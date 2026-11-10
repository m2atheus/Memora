# Relatório de implementação — MEMORA

Data: 7 de novembro de 2026.

## Entrega

Base arquitetural de Unity 6 com MVC, máquina de estados, eventos C# de instância, configurações por ScriptableObject e serviços de regras. Foram criados **35 diretórios em Assets**, **26 arquivos C# de runtime**, **9 arquivos C# de testes/apoio** e **2 definições de assembly**. Os três desafios completos, cenas de gameplay, prefabs e arte final não fazem parte desta etapa.

## Diretórios criados em Assets

```text
Assets/Art/
  Backgrounds/
  Board/
  Cards/
  Icons/
  Sprites/
Assets/Audio/
  Music/
  SFX/
Assets/Prefabs/
  Board/
  Cards/
  Players/
  UI/
Assets/ScriptableObjects/
  Board/
  Cards/
  Levels/
Assets/Scripts/
  Board/
  Controllers/
  Core/
  Events/
  Levels/
    Logic/
    Memory/
    Reconstruction/
  Models/
  Multiplayer/
  UI/
  Views/
Assets/Tests/
  EditMode/
  PlayMode/
Assets/UI/
```

`Assets/Scenes` e os recursos necessários de `Assets/Settings` já existiam e foram mantidos. `Assets/Welcome` foi removido na limpeza solicitada após a implementação. Diretórios reservados para arte, prefabs, Logic, Reconstruction e PlayMode não contêm implementações fictícias.

## Scripts implementados

Todos os caminhos abaixo são relativos a `Assets/Scripts`:

| Diretório | Arquivos |
| --- | --- |
| Core | `GameManager.cs`, `GameState.cs`, `GameStateMachine.cs`, `LevelManager.cs`, `ScoreManager.cs` |
| Models | `CardData.cs`, `CardModel.cs`, `PlayerData.cs`, `BoardData.cs`, `BoardPosition.cs`, `BoardTileData.cs` |
| Views | `CardView.cs`, `BoardView.cs` |
| Controllers | `CardController.cs` |
| Events | `MatchResolvedEvent.cs`, `PieceMovedEvent.cs` |
| Levels | `LevelDefinition.cs`, `LevelKind.cs` |
| Levels/Memory | `IMatchValidator.cs`, `MatchValidator.cs`, `MemorySession.cs` |
| Board | `BoardManager.cs`, `BoardTile.cs`, `PlayerPiece.cs` |
| Multiplayer | `PlayerManager.cs` |
| UI | `UIManager.cs` |

O runtime usa `Assets/Scripts/Memora.Runtime.asmdef`. Os testes usam `Assets/Tests/EditMode/Memora.EditModeTests.asmdef`, com inclusão exclusiva no Editor e referências de teste fornecidas por `TestAssemblies`.

Arquivos em `Assets/Tests/EditMode`: `GameStateMachineTests.cs`, `PlayerManagerTests.cs`, `ScoreManagerTests.cs`, `BoardManagerTests.cs`, `MemorySessionTests.cs`, `LevelManagerTests.cs`, `BoardViewTests.cs`, `GameFlowTests.cs` e o apoio `TestAssets.cs`.

## Relações entre os sistemas

O GameManager compõe GameStateMachine, LevelManager, PlayerManager, ScoreManager e BoardManager. Esses serviços não procuram GameObjects e não precisam de Singletons. Os componentes de cena recebem GameManager por referência explícita.

CardController liga CardViews aos CardModels de uma MemorySession. A sessão consulta IMatchValidator; os models notificam as Views, e o Controller concede pontos por eventos de pares resolvidos. UIManager escuta estado, nível, turno e pontuação. BoardManager guarda posições lógicas; BoardView faz a projeção; BoardTile solicita seleção e PlayerPiece acompanha posicionamento e cor. Configuração estática e estado da partida permanecem separados.

O diagrama, o grafo de estados e as responsabilidades detalhadas estão em [ARCHITECTURE.md](ARCHITECTURE.md).

## Preservação e limpeza dos arquivos existentes

Na entrega inicial da arquitetura, a comparação SHA-256 confirmou que os 64 arquivos preexistentes em Assets, Packages e ProjectSettings continuavam idênticos. Posteriormente, o usuário autorizou a exclusão de exemplos e arquivos sem uso. A limpeza removeu:

- `Assets/Welcome/` e `Assets/Welcome.meta`, com a tela, imagem, script, assembly e assets de boas-vindas.
- `Assets/teste.cs` e seu `.meta`, um ScriptableObject vazio sem referências.
- `Assets/Settings/Lit2DSceneTemplate.scenetemplate` e seu `.meta`.
- `Assets/Settings/Scenes/` e seu `.meta`, contendo somente o modelo `URP2DSceneTemplate.unity`.
- O pacote `com.unity.learn.iet-framework`, suas dependências exclusivas `com.unity.editorcoroutines` e `com.unity.settings-manager` e a configuração de tutoriais em `ProjectSettings/Packages/com.unity.learn.iet-framework/`.
- Os projetos de IDE obsoletos `Unity.2D.Welcome.csproj` e `Assembly-CSharp.csproj` e suas entradas em `Memora.slnx`.
- `.validation/`, com logs, cópias de resultados, DLLs e arquivos temporários da validação anterior.

As referências por GUID foram verificadas antes da remoção dos exemplos. A SampleScene, os recursos ativos de Settings, scripts/testes do MEMORA, configurações de renderização e ações de entrada foram mantidos. `Packages/manifest.json` e `Packages/packages-lock.json` foram atualizados para retirar somente o framework de tutoriais e suas dependências exclusivas. Os demais pacotes permanecem disponíveis para o desenvolvimento.

A limpeza excluiu **38 arquivos (10,28 MiB)**. A comparação SHA-256 confirmou a preservação de **105 arquivos** de scripts, testes, cena inicial e configurações essenciais. As dependências declaradas, as referências da solução e os `.meta` dos assets restantes foram verificados sem inconsistências. Após a limpeza, os **26 scripts de runtime e os 9 arquivos de testes/apoio compilaram sem erros C#** com as referências instaladas do Unity; essa checagem não executou novamente os testes.

Os projetos de IDE dos assemblies MEMORA permanecem úteis para edição e são regenerados pelo Unity. O `.gitignore` novo exclui caches, saídas de build, preferências locais e arquivos gerados de IDE do controle de versão. As configurações existentes de `.vscode` foram preservadas.

Os assets novos possuem `.meta`. A inspeção não encontrou GUIDs duplicados nem assets sem `.meta`. Os documentos novos na raiz são `ARCHITECTURE.md`, `README.md` e este relatório.

## Validação

**Resultado da implementação, antes da limpeza: 33 testes executados, 33 aprovados, 0 falhas e 0 ignorados**, pelo Unity Test Framework 1.8.0 no Unity **6000.6.8f1**. O processo headless final terminou com código 0. O runtime e o assembly de testes também passaram pela compilação completa do pipeline da Unity, sem erros C#.

| Grupo | Casos aprovados | Cobertura |
| --- | --- | --- |
| GameStateMachineTests | 3 | Estado inicial, todas as 25 combinações do grafo, notificações e reentrada. |
| PlayerManagerTests | 9 | Limites 0/1/2/3/6/7, ids duplicados, cadastro máximo, turnos e configuração inválida. |
| ScoreManagerTests | 2 | Acúmulo, reset, eventos, valor negativo e overflow. |
| BoardManagerTests | 3 | Coordenadas esparsas, seleção, duplicatas, transitabilidade e reset das peças. |
| MemorySessionTests | 5 | Associações, cartas resolvidas, bloqueio de terceira seleção, erro e reentrada. |
| LevelManagerTests | 2 | Sequência, último nível, validação e preservação de configuração válida. |
| BoardViewTests | 5 | Conversão isométrica com transformações, integração com Grid e sorting. |
| GameFlowTests | 4 | Preparação, pausa, progresso, reinício, cadastro local e reativação do Controller. |

A suíte foi executada na cópia temporária `ValidationProject`, com scripts e `.asmdef` conferidos por SHA-256 contra os arquivos do projeto principal. Dos 33 casos, 32 rodam em EditMode; o UnityTest do Controller entra e sai de Play Mode para exercer callbacks reais, bloqueio de entrada na pausa e pontuação sem duplicação. O teste usa objetos temporários, sem substituir as cenas do usuário. A cópia de validação foi removida após concluir a verificação.

Os resultados agregados estão registrados na tabela acima. Os artefatos locais de `.validation/` foram removidos na limpeza posterior solicitada pelo usuário. A suíte não foi executada novamente como parte dessa limpeza; os scripts de runtime e de testes permanecem os mesmos. Foram verificadas a integridade dos arquivos mantidos, as referências aos arquivos excluídos e a consistência das dependências declaradas.

A compilação direta inicial com Roslyn também passou; mostrou apenas CS0649 nos campos privados preenchidos pelo Inspector. Na preparação da execução, foi necessário sair do sandbox para conectar ao cliente local de licenças. A validação detectou referências duplicadas no assembly de testes e elas foram corrigidas: `TestAssemblies` já fornece os runners. Na primeira suíte, 32 casos passaram; o teste restante foi corrigido para exercitar o ciclo de vida em Play Mode. A suíte completa foi repetida após essas correções e todos os casos passaram.

Logs antigos do projeto já continham diagnósticos de shaders do pacote URP (VoxelizeScene e palavra-chave duplicada em FallbackLoading). Esses arquivos não foram alterados por esta tarefa. Eles não são evidência de erro C# nos scripts do MEMORA.

## Componentes a conectar no Inspector

| Componente | Referências/configuração |
| --- | --- |
| GameManager | Initial Players com 2–6 ids/nomes/cores; Level Sequence; Board Data opcional. |
| CardController | Game Manager; Card Views únicos, na quantidade/ordem das cartas do nível; tempo de exibição do erro. |
| CardView | SpriteRenderer local, sprite de verso; Collider2D no objeto para cliques. |
| UIManager | Game Manager e labels TMP opcionais de score, estado, nível e participante. |
| BoardView | Cell Size, Sorting Layer e escala de ordenação; Grid opcional. |
| BoardTile | Game Manager, Board View, posição lógica, SpriteRenderer e Collider2D. |
| PlayerPiece | Game Manager, Board View, Player Id cadastrado e SpriteRenderer. |
| Entrada | EventSystem com InputSystemUIInputModule e ações configuradas; Physics 2D Raycaster na câmera ortográfica. |
| Botões | PrepareGame, StartPlaying, Pause, Resume, ReturnToMenu; CompleteLevel para verificar o fluxo manualmente. |

Serviços C# como ScoreManager e PlayerManager não são MonoBehaviours e não precisam ser adicionados ao Inspector. A montagem passo a passo está na seção 9 de [ARCHITECTURE.md](ARCHITECTURE.md).

## Limitações e próximos passos

As cenas originais continuam com os objetos do template. Não havia ferramenta MCP de Unity disponível, então a montagem visual foi deixada para o Editor. A validação headless verifica regras, compilação e o ciclo de vida do Controller em Play Mode, mas não substitui uma sessão visual com mouse, HUD e sprites. Não foram executados testes de entrada por Raycaster nem um build Windows.

Monte primeiro uma cena com duas cartas associadas e dois participantes, conecte os componentes e execute Preparar/Iniciar. Depois adicione prefabs, tabuleiro, posições iniciais das peças e as condições de conclusão. Em seguida implemente as regras completas de memória, lógica e reconstrução, com critérios cooperativos definidos. Testes PlayMode de input/cenas e um build Windows devem acompanhar essa etapa.
