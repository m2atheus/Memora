# MEMORA — Memória em Equipe

Base de um jogo educativo 2D cooperativo local para 2 a 6 participantes, de 7 a 12 anos, no mesmo computador. Plataforma inicial: Windows. Desafios previstos: memória e associação, relações lógicas e reconstrução de imagens.

## Abrir o projeto

1. No Unity Hub, selecione **Add project from disk** e a pasta deste repositório.
2. Abra com **Unity 6000.6.8f1**. Aguarde a importação dos pacotes já declarados em `Packages/manifest.json`.
3. Abra `Assets/Scenes/MainMenu.unity`. O projeto conserva o template **Universal 2D**, com URP 17.6.0 e Renderer 2D. A SampleScene original continua disponível.

Os exemplos de boas-vindas, o script vazio e o pacote de tutoriais foram removidos. `Assets/Settings`, `Packages` e `ProjectSettings` permanecem necessários. Os caches e arquivos de IDE gerados pelo Unity são ignorados pelo `.gitignore`.

## Executar

A interface usa a identidade ilustrada das referências do MEMORA. Consulte [VISUAL_IDENTITY.md](VISUAL_IDENTITY.md) para os sprites, prompts e comando de aplicação do tema.

A tipografia do menu usa Titan One e Quicksand, com contorno e relevo configurados como materiais TextMesh Pro. Consulte [TYPOGRAPHY.md](TYPOGRAPHY.md) para os tamanhos, fontes e renders.

Entre em Play Mode em MainMenu. Escolha **Novo Jogo**, configure de 2 a 6 participantes e clique em **Iniciar**. O fluxo abre GameplayPrototype, que confirma a equipe e oferece o retorno ao menu. **Continuar** retoma o início do nível salvo; sem progresso válido, o botão permanece desabilitado. **Sair** pede confirmação e mantém o Editor aberto durante os testes.

O menu usa componentes nativos, TextMeshPro e o Input System já instalado. As cenas têm suas referências conectadas e estão na lista de build. Veja [MAIN_MENU.md](MAIN_MENU.md) para a hierarquia, persistência JSON, funcionamento dos botões e validação. O menu do Editor **Memora > Criar cenas do menu** gera os recursos em uma cópia sem essas cenas e recusa sobrescrever recursos existentes.

As regras completas dos três desafios e a geração do tabuleiro são etapas futuras. A seção **Configuração no Inspector** de [ARCHITECTURE.md](ARCHITECTURE.md) continua disponível para integrar cartas, tabuleiro e peças em uma cena de gameplay real.

## Testar

O Unity Test Framework 1.8.0 já faz parte do projeto. Abra **Window > General > Test Runner**, selecione **EditMode** e execute **Run All**. Os testes ficam em `Assets/Tests/EditMode`. Um teste de integração entra e sai de Play Mode automaticamente para verificar o ciclo de vida do Controller.

Para executar em lote, feche esse projeto no Editor e, no PowerShell aberto na raiz, use:

```powershell
New-Item -ItemType Directory -Path TestResults -Force | Out-Null
& 'C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath "$PWD" `
  -runTests -testPlatform EditMode `
  -testResults "$PWD\TestResults\editmode.xml" `
  -logFile "$PWD\TestResults\editor.log"
```

Não abra duas instâncias do Editor para o mesmo diretório. Ajuste o caminho do executável caso sua instalação esteja em outra pasta. O comando de testes encerra o processo ao concluir; não adicione `-quit` à execução do Test Runner.

Veja [ARCHITECTURE.md](ARCHITECTURE.md) para a base de regras e [IMPLEMENTATION_REPORT.md](IMPLEMENTATION_REPORT.md) para sua entrega inicial e limpeza. [MAIN_MENU.md](MAIN_MENU.md) documenta a entrega posterior do menu e os resultados específicos dessa etapa.
