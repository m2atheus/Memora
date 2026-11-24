using System.Collections.Generic;
using Memora.Gameplay;
using Memora.Levels;
using Memora.Models;
using Memora.Multiplayer;
using Memora.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memora.Core
{
    /// <summary>Scene-local composition persisted by its prefab. No singleton or global lookup.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(GameManager), typeof(SceneLoader))]
    public sealed class MenuSession : MonoBehaviour
    {
        public const string MainMenuScene = "MainMenu";
        public const string SetupScene = "GameSetup";
        public const string BoardGameplayScene = "BoardGameplay";
        [SerializeField] private GameManager gameManager;
        [SerializeField] private SceneLoader loader;
        private IMenuScreen currentScreen;
        private bool newGamePending;
        private bool overwriteAuthorized;

        public GameManager Game => gameManager;
        public SceneLoader Loader => loader;
        public SaveManager Saves { get; private set; }

        public void ConfigurePersistence(SaveManager source)
        {
            if (currentScreen != null) throw new System.InvalidOperationException("Configure persistence before binding a screen.");
            Saves = source ?? throw new System.ArgumentNullException(nameof(source));
        }

        private void Awake()
        {
            if (gameManager == null) gameManager = GetComponent<GameManager>();
            if (loader == null) loader = GetComponent<SceneLoader>();
            Saves = new SaveManager(Application.persistentDataPath);
            DontDestroyOnLoad(gameObject);
            loader.SceneOpened += OnSceneOpened;
            loader.LoadFailed += OnLoadFailed;
        }

        private void OnDestroy()
        {
            if (loader == null) return;
            loader.SceneOpened -= OnSceneOpened;
            loader.LoadFailed -= OnLoadFailed;
        }

        private void OnLoadFailed(string message) => currentScreen?.ShowError(message);

        private void OnSceneOpened(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out MenuSceneEntry entry))
                {
                    BindScreen(entry);
                    return;
                }
            }
        }

        public void BindScreen(MenuSceneEntry entry)
        {
            currentScreen = entry.Screen;
            entry.Bind(this);
        }

        public bool TryBeginNewGame(bool confirmedOverwrite, out string error)
        {
            if (loader.IsLoading) { error = "Aguarde um instante."; return false; }
            SaveLoadResult existing = Saves.Load();
            if (existing.Status != SaveStatus.Missing && !confirmedOverwrite)
            {
                error = "Confirme antes de substituir o progresso salvo.";
                return false;
            }
            if (!loader.CanLoad(SetupScene) || !gameManager.TryBeginPreparation())
            {
                error = "Não foi possível abrir a preparação da partida.";
                return false;
            }
            newGamePending = true;
            overwriteAuthorized = confirmedOverwrite;
            if (loader.TryLoad(SetupScene, out error)) return true;
            gameManager.TryReturnToMenu();
            newGamePending = false;
            return false;
        }

        public bool TryStartNewGame(int count, IReadOnlyList<string> names, out string error)
            => TryStartNewGame(count, names, PlayerCharacters.Ids, out error);

        public bool TryStartNewGame(int count, IReadOnlyList<string> names, IReadOnlyList<string> characterIds, out string error)
            => TryStartNewGame(count, names, characterIds, ChallengePhases.DefaultDifficulty, out error);

        /// <summary>Starts the prepared match with the difficulty chosen in the setup, shared by every participant.</summary>
        public bool TryStartNewGame(int count, IReadOnlyList<string> names, IReadOnlyList<string> characterIds, GameDifficulty difficulty, out string error)
        {
            error = "Volte ao menu e escolha Novo Jogo para preparar sua equipe.";
            if (!newGamePending || loader.IsLoading) return false;
            if (!GameDifficulties.IsSelectable(difficulty)) { error = "Escolha a dificuldade: Fácil, Médio ou Difícil."; return false; }
            if (!PlayerSetup.TryCreate(count, names, characterIds, out List<PlayerData> roster, out error)) return false;
            IReadOnlyList<LevelDefinition> sequence = gameManager.ConfiguredLevels;
            if (sequence.Count == 0 || sequence[0] == null || !loader.CanLoad(sequence[0].SceneName))
            {
                error = "O primeiro nível ainda não está disponível.";
                return false;
            }
            if (!gameManager.TryPrepareGame(roster, difficulty, out error)) return false;
            SaveData checkpoint = CaptureLevelStart();
            if (!Saves.TrySave(checkpoint, overwriteAuthorized, out error)) return false;
            if (!gameManager.TryStartPlaying()) { error = "Não foi possível iniciar a partida."; return false; }
            newGamePending = false;
            return loader.TryLoad(gameManager.Levels.CurrentLevel.SceneName, out error);
        }

        public SaveLoadResult ReadAvailableSave()
        {
            SaveLoadResult result = Saves.Load();
            if (!result.IsValid) return result;
            int index = FindLevel(result.Data.currentLevelId);
            if (index < 0 || index != result.Data.completedLevels)
                return new SaveLoadResult(SaveStatus.Incompatible, null, "O nível salvo não está disponível nesta versão do jogo.");
            LevelDefinition level = gameManager.ConfiguredLevels[index];
            if (!level.TryValidate(out _) || !loader.CanLoad(level.SceneName))
                return new SaveLoadResult(SaveStatus.Incompatible, null, "O nível salvo ainda não está disponível.");
            return result;
        }

        public bool TryContinue(out string error)
        {
            error = "Aguarde um instante.";
            if (loader.IsLoading) return false;
            SaveLoadResult result = ReadAvailableSave();
            if (!result.IsValid) { error = result.Message; return false; }
            var roster = new List<PlayerData>();
            foreach (SavedPlayerData player in result.Data.players)
            {
                // Version-one saves predate character selection. Assign distinct defaults, keeping stable IDs and names.
                string character = string.IsNullOrEmpty(player.characterId) ? PlayerCharacters.Ids[roster.Count] : player.characterId;
                roster.Add(new PlayerData(player.id, player.name, PlayerCharacters.Color(character), character));
            }
            // The saved difficulty (Classic for saves made before difficulties existed) is kept as it was.
            if (!result.Data.TryGetDifficulty(out GameDifficulty difficulty))
            {
                error = "O progresso salvo contém dados inválidos. Você pode começar um novo jogo.";
                return false;
            }
            if (!gameManager.TryRestoreGame(roster, result.Data.currentLevelId, result.Data.cooperativeScore, difficulty, out error))
                return false;
            if (result.Data.IsBoard)
            {
                // Load() already migrated version-1 saves, so every player carries an individual house.
                var houses = new List<int>();
                foreach (SavedPlayerData player in result.Data.players) houses.Add(player.house);
                // Saved special cards are restored as they were (consumed ones stay consumed), never redrawn.
                // Saves from before special cards keep the distribution drawn while configuring this session.
                List<SpecialCardEvent> specials = null;
                if (result.Data.specialCardsPlanned && !SpecialCardPlan.TryFromSaved(result.Data.specialCards, out specials))
                {
                    gameManager.TryReturnToMenu();
                    error = "O progresso salvo contém dados inválidos. Você pode começar um novo jogo.";
                    return false;
                }
                if (!gameManager.TryRestoreBoard(houses, result.Data.activePlayerIndex, specials, out error))
                {
                    gameManager.TryReturnToMenu();
                    return false;
                }
                // The saved withdrawals and arrival order (validated with the save); older saves have no withdrawals
                // and rank arrived players in roster order.
                if (!gameManager.TryRestoreStandings(result.Data.arrivalOrder, result.Data.withdrawnPlayers, result.Data.lastStanding))
                {
                    gameManager.TryReturnToMenu();
                    error = "O progresso salvo contém dados inválidos. Você pode começar um novo jogo.";
                    return false;
                }
                // Each player's unfinished challenge comes back exactly as it was left (never redealt).
                gameManager.RestoreChallengeStates(result.Data.challenges);
                // Each player's own history of connection pairs (none in older saves).
                gameManager.RestoreConnectionHistories(result.Data.connectionHistory);
            }
            if (!gameManager.TryStartPlaying()) { error = "Não foi possível retomar a partida."; return false; }
            newGamePending = false;
            return loader.TryLoad(gameManager.Levels.CurrentLevel.SceneName, out error);
        }

        public bool TryReturnToMenu(out string error)
        {
            error = "Não foi possível voltar ao menu.";
            if (loader.IsLoading || !loader.CanLoad(MainMenuScene)) return false;
            if (gameManager.StateMachine.CurrentState != GameState.MainMenu && !gameManager.TryReturnToMenu()) return false;
            newGamePending = false;
            return loader.TryLoad(MainMenuScene, out error);
        }

        public bool TrySaveLevelStart(out string error)
        {
            if (gameManager.Levels.CurrentLevel == null || !gameManager.Players.CanStart)
            {
                error = "Prepare uma equipe antes de salvar a partida.";
                return false;
            }
            return Saves.TrySave(CaptureLevelStart(), true, out error);
        }

        public bool TrySaveProgress(out string error) => TrySaveLevelStart(out error);

        private SaveData CaptureLevelStart()
        {
            SaveData data;
            if (gameManager.Levels.CurrentLevel.SceneName != BoardGameplayScene)
                data = SaveData.CreateLevelStart(gameManager.Levels.CurrentLevel.Id,
                    gameManager.Levels.CurrentIndex, gameManager.Scores.Score, gameManager.Players.Players);
            else
            {
                data = SaveData.CreateBoardCheckpoint(gameManager.Levels.CurrentLevel.Id, gameManager.Levels.CurrentIndex,
                    gameManager.Scores.Score, gameManager.Players.Players, gameManager.Journey.Houses,
                    gameManager.Players.CurrentPlayerIndex, gameManager.SpecialCards.ToSaved());
                data.challenges = new List<SavedChallenge>(gameManager.ChallengeStates);
                data.connectionHistory = gameManager.ConnectionHistories;
                // Placements so far (first to arrive first) and withdrawals: a continued match keeps the same ranking,
                // and a player who withdrew never plays again. The summary (finished or not) depends on them.
                data.arrivalOrder = gameManager.ArrivalOrderIds;
                data.withdrawnPlayers = gameManager.WithdrawnIds;
                data.lastStanding = gameManager.LastStandingPlayer != null ? gameManager.LastStandingPlayer.Id : string.Empty;
                data.RefreshBoardSummary();
            }
            data.SetDifficulty(gameManager.Difficulty);
            return data;
        }

        private int FindLevel(string id)
        {
            for (int i = 0; i < gameManager.ConfiguredLevels.Count; i++)
                if (gameManager.ConfiguredLevels[i] != null && gameManager.ConfiguredLevels[i].Id == id) return i;
            return -1;
        }
    }
}
