# Menu principal do MEMORA

O tema atual segue as referências ilustradas fornecidas: fundo azul-marinho, logo multicolorido, botões com relevo e cartas coloridas. Assets, origem e manutenção em [VISUAL_IDENTITY.md](VISUAL_IDENTITY.md).

## Abrir e executar

Abra `Assets/Scenes/MainMenu.unity` no Unity **6000.6.8f1** e entre em Play Mode. O menu usa o Input System já instalado, uGUI e TextMeshPro, com Canvas Scaler de referência **1920 × 1080**. A cena inicial de build é MainMenu; SampleScene continua preservada.

O fluxo é **MainMenu → GameSetup → GameplayPrototype → MainMenu**. Os assets e componentes são criados pelas APIs do Editor, sem escrever YAML de cenas à mão. `Memora > Criar cenas do menu` permite gerar os recursos em um projeto que ainda não os tenha; o comando recusa sobrescrever as cenas e o prefab já existentes.

## Cenas e hierarquia

- `Assets/Scenes/MainMenu.unity`: apresentação, Novo Jogo, Continuar, Sair e confirmação modal.
- `Assets/Scenes/GameSetup.unity`: escolha de 2 a 6 participantes, nomes opcionais, Iniciar e Voltar.
- `Assets/Scenes/GameplayPrototype.unity`: mensagem de desenvolvimento, equipe formada, nível, pontuação e retorno ao menu. Não implementa o primeiro desafio.

Hierarquia principal:

```text
MainMenu [MenuSceneEntry, MainMenuView, MainMenuController]
  Main Camera
  EventSystem [InputSystemUIInputModule]
  Canvas [CanvasScaler, GraphicRaycaster, MenuLayoutFitter]
    Background / IllustratedBackdrop
    Content [CanvasGroup, MenuEntrance]
      marca e indicação de participantes
      TitlePanel
        MemoraLogo / Subtitle / Description
        MemoryTag / LogicTag / TogetherTag
      MemoryCardsArt / Constellation
      MenuPanel
        NewGameButton / ContinueButton / ExitButton
        FeedbackPanel
      Footer
    ConfirmationPanel [inativo até ser solicitado]
      ConfirmationCard
        Title / Message / CancelButton / ConfirmButton

GameSession [instanciado em execução a partir de Prefabs/UI/MenuSession.prefab]
  GameManager / MenuSession / SceneLoader
  TransitionCanvas
    TransitionOverlay [CanvasGroup]
```

O GameSession permanece entre as cenas por `DontDestroyOnLoad`. Cada MenuSceneEntry recebe a mesma sessão no evento de carregamento, antes de Start; não há Singleton, event bus estático nem busca global recorrente. Ao abrir uma cena secundária diretamente no Editor, o fluxo começa pelo menu para não iniciar uma equipe sem confirmação.

## Comportamento dos botões

**Novo Jogo:** verifica o arquivo existente. Se houver arquivo salvo, inclusive corrompido/incompatível, pede confirmação. Abre Preparing e a tela GameSetup. O arquivo anterior só é substituído depois de uma equipe válida clicar em Iniciar e a gravação terminar com sucesso; cancelar ou voltar mantém o progresso anterior.

**Continuar:** fica desabilitado sem salvamento válido e compatível com os níveis disponíveis. Revalida o arquivo no clique, restaura ids/nomes/cores, índice do nível e pontuação, passa por Preparing e Playing e abre a cena configurada no nível. Arquivo ausente, corrompido, de outra versão ou de nível desconhecido gera uma mensagem amigável, sem apagar o arquivo automaticamente.

**Sair:** apresenta confirmação com Cancelar e Sair. A confirmação chama `Application.Quit()` em um build. No Editor, apenas mostra uma mensagem; não fecha a Unity nem interrompe Play Mode.

**Quantidade e nomes:** os botões −/+ respeitam os limites de 2 a 6. O domínio valida novamente esses limites. Os nomes têm até 24 caracteres; nomes vazios recebem Jogador 1, Jogador 2 etc. Cada participante recebe id próprio e cor; nomes iguais são permitidos.

**Iniciar:** valida o cadastro, prepara os serviços existentes, salva o início do nível e navega ao protótipo. Se a gravação falhar, a preparação continua aberta e mostra o erro; o arquivo anterior permanece intacto.

**Voltar:** retorna ao menu sem substituir o progresso existente. Na tela provisória, o botão Voltar ao menu mantém o último ponto salvo disponível em Continuar.

As transições usam tempo não escalado e bloqueiam cliques durante o carregamento. Botões têm mudanças de cor, escala ao receber foco/mouse e resposta ao pressionar. As ilustrações usam geometria nativa de UI; o sprite arredondado foi gerado localmente pelo Editor. A fonte e os shaders vêm dos recursos essenciais do TMP já incluídos no pacote instalado, preservando suas licenças no diretório padrão `Assets/TextMesh Pro`. Essa pasta contém dependências necessárias da interface.

Os includes dos shaders TMP importados usam caminhos explícitos para seus arquivos locais, preservando GUIDs e materiais. Isso evita as referências relativas antigas encontradas durante a renderização. O comando **Memora > Atualizar recursos visuais do menu** reimporta esses shaders e confere os CanvasRenderers dos símbolos. A limpeza do cache usa a API oficial [ShaderUtil.ClearCachedData](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/shaderutil/clearcacheddata).

## Persistência e limite da retomada

Arquivo: `Application.persistentDataPath/memora-save.json`. No Windows, com as configurações atuais do projeto, normalmente fica em `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Memora\`.

O formato JSON de versão 1 contém:

```json
{
  "version": 1,
  "currentLevelId": "memory",
  "completedLevels": 0,
  "levelProgress": 0,
  "checkpoint": "level-start",
  "cooperativeScore": 0,
  "players": [
    { "id": "id-estavel", "name": "Ana", "color": { "r": 0.09, "g": 0.39, "b": 0.78, "a": 1 } }
  ]
}
```

O trecho mostra somente um participante para abreviar; um arquivo válido exige de 2 a 6. Não são salvas referências a objetos da Unity. Os ids dos níveis e dos participantes são dados, não GUIDs de GameObjects.

SaveManager valida versão, checkpoint, dados básicos, limites, ids únicos, nomes e cores. A gravação cria um temporário único, descarrega os bytes em disco e faz a substituição atômica do arquivo anterior; uma tentativa inválida ou uma falha de gravação não trunca o salvamento existente. A autorização de substituição é explícita. Arquivos temporários próprios são removidos ao terminar a tentativa.

**A retomada é no início do nível salvo.** Não há persistência de cartas abertas, temporizadores, tentativas parciais ou posições de peças. `levelProgress` deve ser zero no formato atual. O índice de níveis concluídos e a pontuação do último ponto seguro são preservados. Os controladores dos futuros desafios podem chamar `MenuSession.TrySaveLevelStart` ao estabelecer um novo início de nível, antes das ações do desafio.

O menu não grava durante a execução dos testes de navegação na pasta real do usuário: o teste injeta outro SaveManager, com diretório temporário exclusivo.

## Integração com a arquitetura

| Script | Papel |
| --- | --- |
| `Models/SaveData.cs` | DTOs JSON e captura de um início de nível a partir de valores da sessão. |
| `Core/SaveManager.cs` | Ler, validar e salvar JSON; publicar SaveChanged após uma gravação bem-sucedida. |
| `Core/MenuSession.cs` | Compor persistência, serviços existentes e navegação entre telas. |
| `Core/SceneLoader.cs` | Carregamento assíncrono, prevenção de navegação dupla e fade. |
| `Multiplayer/PlayerSetup.cs` | Criar um cadastro local validado com nomes, ids e cores. |
| `UI/IMenuScreen.cs`, `UI/MenuSceneEntry.cs` | Contrato e passagem explícita da sessão para a cena carregada. |
| `Views/MainMenuView.cs` | Botões, feedback e confirmação; sem regras de arquivos. |
| `Controllers/MainMenuController.cs` | Solicitar novo jogo/retomada e decidir sobre as confirmações. |
| `Views/GameSetupView.cs` | Exibir quantidade e campos de nomes, emitir solicitações. |
| `Controllers/GameSetupController.cs` | Validar/iniciar a equipe por meio da sessão e voltar ao menu. |
| `Controllers/GameplayPrototypeController.cs` | Mostrar a equipe e conectar o UIManager existente ao protótipo. |
| `UI/MenuLayoutFitter.cs` | Manter a composição completa dentro de outras proporções de tela. |
| `UI/MenuButtonFeedback.cs`, `UI/MenuEntrance.cs` | Feedback de interação e entrada suave da interface. |
| `UI/MenuSymbol.cs` | Desenhar estrela, coração e círculos com geometria de UI. |
| `Editor/MenuSceneBuilder.cs` | Gerar cenas, assets, prefab e configurações de build por APIs oficiais. |
| `Editor/MenuScenePreview.cs` | Exportar renderizações locais das telas, sem iniciar partida nem ler/gravar saves. |

Alterações nos sistemas existentes:

- GameManager permite abrir Preparing antes do cadastro, preparar uma lista explícita e restaurar um nível/placar. Playing exige uma sessão validada; as APIs anteriores continuam disponíveis.
- LevelManager aceita um índice inicial validado ao configurar a sequência.
- LevelDefinition expõe SceneName; os três níveis de configuração apontam inicialmente para GameplayPrototype.
- UIManager ganhou Bind para receber explicitamente o GameManager persistente; a implementação de HUD existente foi reaproveitada.
- O assembly de testes referencia uGUI e TMP para testar os componentes reais. O assembly de Editor é separado e não entra no build do jogo.

Não foram criadas versões duplicadas dos managers existentes. Os dois CardData em `ScriptableObjects/Cards/Menu` satisfazem a configuração mínima do nível de memória da arquitetura; não possuem mecânica de jogo nesta tarefa. Substitua-os pelas cartas reais quando o primeiro desafio for implementado.

## Testes e validação

Os testes novos são `SaveManagerTests`, `MenuSetupTests`, `MenuNavigationTests` e `MenuAssetTests`, em `Assets/Tests/EditMode`. Eles cobrem JSON, versões e arquivos inválidos, gravação protegida, falha de acesso, limites/nomes, preparação/restauração do GameManager, encaixe da composição em resoluções diferentes, vínculos/renderizadores dos assets e navegação nas três cenas reais com callbacks de Play Mode.

**Resultado final: 65 testes executados, 65 aprovados, 0 falhas e 0 ignorados**, no Unity 6000.6.8f1 / Test Framework 1.8.0. O processo terminou com código 0, e os assemblies de runtime, Editor e testes compilaram sem erros C#.

| Validação | Resultado |
| --- | --- |
| Regressão da arquitetura anterior | 33 casos aprovados. |
| SaveManagerTests | 17 casos aprovados: JSON, versões, dados inválidos, limites, sobrescrita, arquivo bloqueado e falhas de acesso. |
| MenuSetupTests | 11 casos aprovados: cadastro, estado de preparação/restauração e encaixe em cinco resoluções. |
| MenuNavigationTests | 1 teste de integração aprovado com as três cenas reais e callbacks de Play Mode. |
| MenuAssetTests | 3 casos aprovados: referências, fontes, renderizadores e ausência de scripts perdidos nas cenas. |
| Renderização nativa | As três telas em 1920×1080 e o menu em 1024×768 foram renderizados e inspecionados. O log final não contém erros de shader. |

A integração testou Continuar desabilitado sem save, equipe com três nomes, limites 2/6, gravação inicial, confirmação/cancelamento, retorno da preparação sem alterar o arquivo, retomada do nível de lógica com 80 pontos e os mesmos participantes, uma única sessão persistente e Sair sem interromper Play Mode. Os cliques foram disparados pelo evento dos botões nas cenas reais; não houve uma sessão manual com mouse físico nem execução de um build Windows. O encerramento real de um executável deve ser verificado no primeiro build.

As evidências locais ficam em `TestResults/Menu` (ignorado pelo Git): [resultado NUnit](TestResults/Menu/menu-tests-verified.xml), [log dos testes](TestResults/Menu/menu-tests-verified.log), [prévia 1920×1080](TestResults/Menu/MainMenu-1920x1080.png), [prévia 1024×768](TestResults/Menu/MainMenu-1024x768.png) e [log das prévias](TestResults/Menu/menu-preview-verified.log). A cópia temporária utilizada para criar e validar os assets foi removida após a transferência.

A conferência final preservou 147 dos 153 arquivos originais de Assets, Packages e ProjectSettings; os seis alterados são os quatro scripts de integração citados, o assembly de testes e a lista de cenas de build. Não há GUIDs duplicados nem referências de assets do menu sem resolução. O [resumo de validação](TestResults/Menu/validation-summary.json) registra esses resultados. A referência opcional do TMP a um sprite de emojis não importado foi limpa; as ilustrações do menu usam geometria própria.

## Configuração e próximos passos

As cenas já estão em `Assets/Scenes` e incluem as referências dos Views/Controllers, o EventSystem com InputSystemUIInputModule e o prefab de sessão. O prefab referencia os níveis de configuração, e a lista de build inclui menu, preparação e protótipo antes da SampleScene. **Não há ligações obrigatórias pendentes no Inspector para essas três telas.** Aguarde a importação/compilação do Editor após receber os arquivos e abra MainMenu.

Foram criados 16 arquivos C# de runtime, dois de ferramentas de Editor e quatro de testes. Os scripts existentes modificados foram GameManager, LevelManager, LevelDefinition e UIManager; também foram atualizados o assembly de testes e EditorBuildSettings para suportar a nova navegação. README e ARCHITECTURE apontam para este guia. A SampleScene, as configurações URP/Renderer 2D e os pacotes instalados foram preservados. Os 103 arquivos de assets transferidos da cópia validada incluem cenas/metadados, prefab, configurações, sprite de UI e os recursos essenciais do TMP.

Para um primeiro teste manual:

1. Abra MainMenu e entre em Play Mode; em uma instalação sem arquivo salvo, Continuar deve estar desabilitado.
2. Escolha Novo Jogo, ajuste de 2 a 6 nomes e clique em Iniciar.
3. Confira a equipe no protótipo e retorne ao menu; Continuar deve recuperar essa equipe.
4. Escolha Novo Jogo novamente, cancele a confirmação e confira que o progresso permanece disponível.
5. Confirme um novo jogo, mas use Voltar na preparação; o arquivo anterior deve continuar disponível.
6. Teste Sair/Cancelar e Sair/Confirmar no Editor; Play Mode deve continuar ativo.
7. Confira a Game View em 1920×1080, 1280×720, 1024×768 e uma proporção ultrawide.

O próximo trabalho é implementar a cena real do primeiro desafio e atribuir seu nome em SceneName no LevelDefinition correspondente. A conservação de cartas, posições do tabuleiro ou progresso parcial exigirá uma nova versão de SaveData e migração explícita. O menu atual permanece utilizável com o protótipo até lá.
