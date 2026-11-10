# Gameplay de tabuleiro — Memória em Equipe

## Jogar

Abra `Assets/Scenes/MainMenu.unity` e entre em Play Mode. Em **Novo Jogo**, configure de 2 a 6 participantes, informe os nomes e clique na miniatura ao lado de cada nome para escolher a peça. Cada personagem pertence a um único participante. Diminuir a quantidade libera as peças excedentes e preserva as escolhas restantes.

**Iniciar** abre `BoardGameplay`. A equipe começa na casa 1. Cada rodada apresenta um desafio cooperativo; todos avançam juntos e o jogador que conduz a rodada alterna. As casas 1–5 usam dois pares, 6–10 três pares e 11–15 quatro pares. São quinze desafios, incluindo o desafio final na casa 15, e quatorze deslocamentos entre casas. Erros não descontam pontos nem eliminam participantes.

**Pausar** congela as cartas, a espera entre rodadas e o movimento. **Salvar e voltar ao menu** guarda a casa atual e os desafios concluídos; **Continuar** retoma a casa e o participante ativo. Um desafio interrompido recomeça nessa casa, sem perder os avanços anteriores. Se a saída ocorrer durante um deslocamento, a partida retoma o último ponto confirmado antes desse movimento. A conclusão também fica salva.

## Organização

| Responsabilidade | Arquivos |
| --- | --- |
| Seleções exclusivas e quantidade dinâmica | `Multiplayer/PlayerCharacters.cs`, `Multiplayer/PieceSelection.cs`, `UI/PlayerSelectionUI.cs` |
| Identidade, nomes e personagem | `Models/PlayerData.cs`, `Multiplayer/PlayerSetup.cs` |
| Sessão e persistência existentes | `Core/MenuSession.cs`, `Core/GameManager.cs`, `Core/SaveManager.cs`, `Models/SaveData.cs` |
| Progresso das quinze casas | `Gameplay/BoardJourney.cs` |
| Posições e movimento visual | `Gameplay/BoardPathView.cs`, `Gameplay/BoardPieceUI.cs` |
| Integração de rodada, movimento, pausa e gravação | `Controllers/BoardGameplayController.cs` |
| Cartas e interface | `Gameplay/MemoryChallenge.cs`, `Gameplay/MemoryCardUI.cs`, `Gameplay/GameplayUI.cs` |

Os caminhos da tabela são relativos a `Assets/Scripts/`. A implementação reutiliza `BoardManager`, `PlayerManager`, `GameStateMachine`, `MemorySession`, `MatchValidator`, `SceneLoader` e o mecanismo de gravação atômica existente. Não usa PlayerPrefs, novos pacotes ou gerenciadores globais adicionais. Saves anteriores do tipo `level-start` continuam aceitos; recebem personagens distintos sem mudar os IDs ou nomes.

## Ajustes pelo Inspector

- Cena `Assets/Scenes/BoardGameplay.unity`: em `BoardPathView`, os quinze `HousePoints` são RectTransforms filhos da imagem do tabuleiro. Suas âncoras normalizadas acompanham o redimensionamento. `RightBend` e `LeftBend` definem as curvas 5→6 e 10→11. `SecondsPerHouse` controla a duração do movimento.
- `Assets/Prefabs/Gameplay/BoardPiece.prefab`: apresentação de cada peça, com pivô inferior e proporção preservada. A distribuição dos ocupantes mantém o centro da casa livre para o número original.
- `Assets/ScriptableObjects/Gameplay/Characters.asset`: catálogo dos seis sprites, indexados pelos IDs estáveis `blue`, `red`, `green`, `yellow`, `purple`, `orange`.
- Os `CardData` em `Assets/ScriptableObjects/Gameplay` permitem substituir as imagens provisórias das cartas. Cada par precisa de dois IDs de carta distintos com o mesmo `AssociationId`.
- A cena `GameSetup` foi ampliada com miniaturas e o painel `CharacterPicker`; o controle existente de nomes e quantidade foi preservado.

Os sete PNGs em `Assets/Art/Gameplay` são cópias dos arquivos fornecidos, sem alterações de pixels. Os personagens usam recorte e pivô configurados no importador, sem modificar as imagens. O tabuleiro mantém sua imagem inteira e seus números originais.

## Autoria e validação

`Assets/Editor/BoardGameplayBuilder.cs` criou os recursos, acrescentou a seleção ao GameSetup e registrou a nova cena. Não é um script de execução. O comando **Memora > Construir gameplay de tabuleiro** é destinado à autoria: recria a cena BoardGameplay e sua configuração, portanto não deve ser usado para abrir o jogo ou depois de ajustes manuais sem revisar essas alterações.

Os testes ficam em `Assets/Tests/EditMode/BoardGameplayRulesTests.cs` e `BoardGameplayIntegrationTests.cs`. O teste de integração percorre as cenas reais, usa armazenamento temporário isolado e captura a interface em `TestResults/Gameplay/Previews`. Ele cobre partidas com 2, 4 e 6 jogadores, exclusividade, alteração da quantidade, navegação, pausa, pares incorretos/corretos, avanço, percurso completo, Continuação e conclusão. Os resultados executados ficam em `TestResults/Gameplay/results.xml`.

`TestResults/Gameplay/AssetImports.json` registra os hashes dos assets fornecidos; `ProtectedScenes.json` registra as cenas preservadas. `BoardGameplayAutomation.cs` e `BoardGameplayPreview.cs` são utilitários exclusivos do Editor para aplicar a autoria e conferir a interface real, sem componentes adicionais em builds.

### Execução verificada em 9 de novembro de 2026

Unity 6000.6.8f1: **75 testes aprovados, zero falhas e zero testes ignorados** na execução final. O teste de integração usou o EventSystem para verificar que os cliques atingem as cartas, completou os quinze desafios, verificou a pausa durante o movimento e retomou partidas salvas com as mesmas identidades e personagens. As capturas reais foram inspecionadas em 1920×1080 e 1024×768, incluindo a equipe de seis participantes e o desafio com quatro pares. A compilação não apresentou erros de C#.

Os hashes confirmaram que MainMenu e GameplayPrototype permaneceram intactas e que os sete PNGs preservam os bytes dos originais. O relatório resumido está em `TestResults/Gameplay/Validation.json`. A validação foi realizada no Editor; não foi produzida uma build executável nesta tarefa.
