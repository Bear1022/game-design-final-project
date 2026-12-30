using System;
using NeonBreach.Inventory;
using NeonBreach.LevelGen;
using NeonBreach.Meta;
using NeonBreach.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NeonBreach.Core
{
    public enum GameState
    {
        MainMenu,
        Playing,
        UpgradeSelect,
        Paused,
        Win,
        GameOver
    }

    /// <summary>
    /// 局內流程輕量協調者：管理 GameState、Time.timeScale、局外加成套用、Esc 暫停、勝負結算與切場景。
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        [Header("開局物資與場景名稱")]
        [SerializeField] private ItemData medkitItemData;
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [SerializeField] private string gameplaySceneName = "Gameplay";

        private DungeonGenerator2D _dungeonGenerator;
        private PlayerStats _playerStats;
        private PlayerHealth _playerHealth;
        private PlayerConsumable2D _playerConsumable;
        private Inventory.Inventory _inventory;
        private ExitPortal2D _boundExitPortal;

        public event Action<GameState> OnStateChanged;
        public event Action<RunSettlementResult> OnRunSettled;

        public GameState CurrentState { get; private set; } = GameState.Playing;
        public bool IsPlaying => CurrentState == GameState.Playing;
        public RunSettlementResult LastSettlement { get; private set; }
        public bool HasSettled { get; private set; }

        private void OnEnable()
        {
            ResolveReferences();

            if (_playerHealth != null)
            {
                _playerHealth.OnPlayerDied += HandlePlayerDied;
            }

            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated += HandleLevelGenerated;
            }
        }

        private void OnDisable()
        {
            if (_playerHealth != null)
            {
                _playerHealth.OnPlayerDied -= HandlePlayerDied;
            }

            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated -= HandleLevelGenerated;
            }

            UnbindExitPortal();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            HasSettled = false;

            ResolveReferences();
            ApplyMetaProgressionToRun();

            if (_dungeonGenerator != null && _dungeonGenerator.ExitPortalObject != null)
            {
                BindExitPortal(_dungeonGenerator.ExitPortalObject);
            }

            SetState(GameState.Playing, 1f);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                TogglePause();
            }
        }

        public void EnterUpgradeSelect()
        {
            if (CurrentState != GameState.Playing) return;
            SetState(GameState.UpgradeSelect, 0f);
        }

        public void ResumeFromUpgradeSelect()
        {
            if (CurrentState != GameState.UpgradeSelect) return;
            SetState(GameState.Playing, 1f);
        }

        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                SetState(GameState.Paused, 0f);
            }
            else if (CurrentState == GameState.Paused)
            {
                SetState(GameState.Playing, 1f);
            }
        }

        public void ResumeGame()
        {
            if (CurrentState == GameState.Paused)
            {
                SetState(GameState.Playing, 1f);
            }
        }

        public void RestartRun()
        {
            Time.timeScale = 1f;
            string sceneToLoad = !string.IsNullOrWhiteSpace(gameplaySceneName) &&
                                 Application.CanStreamedLevelBeLoaded(gameplaySceneName)
                ? gameplaySceneName
                : SceneManager.GetActiveScene().name;
            SceneManager.LoadScene(sceneToLoad);
        }

        public void RestartRunSameSeed()
        {
            int currentSeed = _dungeonGenerator != null && _dungeonGenerator.CurrentMap != null
                ? _dungeonGenerator.CurrentMap.seed
                : RunConfig.CustomSeed;
            RunConfig.SetRun(true, currentSeed, RunConfig.ObstacleRate, RunConfig.DifficultyLabel);
            RestartRun();
        }

        public void RestartRunNewSeed()
        {
            RunConfig.SetRun(false, 0, RunConfig.ObstacleRate, RunConfig.DifficultyLabel);
            RestartRun();
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            if (!string.IsNullOrWhiteSpace(mainMenuSceneName) &&
                Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                SceneManager.LoadScene(mainMenuSceneName);
            }
            else
            {
                Debug.LogWarning($"[GameFlowManager] 找不到場景 '{mainMenuSceneName}'，請將 MainMenu 加入 File > Build Profiles > Scene List。");
            }
        }

        private void ApplyMetaProgressionToRun()
        {
            MetaProgressionService.Load();

            if (_playerStats != null)
            {
                _playerStats.ResetRunUpgrades();
                _playerStats.ApplyMetaBonus(
                    maxHPBonus: MetaProgressionService.BonusMaxHP,
                    damageBonus: MetaProgressionService.BonusDamage,
                    moveSpeedBonus: MetaProgressionService.BonusMoveSpeed);
            }

            if (_playerHealth != null)
            {
                _playerHealth.ResetHealth();
            }

            if (_playerConsumable != null)
            {
                _playerConsumable.ApplyMetaHealBonus(MetaProgressionService.BonusMedkitHeal);
            }

            if (_inventory != null)
            {
                int startMedkits = MetaProgressionService.StartingMedkitCount;
                if (medkitItemData != null && startMedkits > 0)
                {
                    _inventory.Add(medkitItemData, startMedkits);
                }
                else if (medkitItemData == null)
                {
                    Debug.LogWarning("[GameFlowManager] 尚未指定 Medkit ItemData，開場急救包將無法自動發放！");
                }
            }
        }

        private void HandleLevelGenerated(GridMapData map)
        {
            if (_dungeonGenerator != null && _dungeonGenerator.ExitPortalObject != null)
            {
                BindExitPortal(_dungeonGenerator.ExitPortalObject);
            }
        }

        private void BindExitPortal(GameObject portalObj)
        {
            UnbindExitPortal();
            if (portalObj == null) return;

            _boundExitPortal = portalObj.GetComponent<ExitPortal2D>();
            if (_boundExitPortal != null)
            {
                _boundExitPortal.OnExitActivated += HandleExitActivated;
            }
        }

        private void UnbindExitPortal()
        {
            if (_boundExitPortal != null)
            {
                _boundExitPortal.OnExitActivated -= HandleExitActivated;
                _boundExitPortal = null;
            }
        }

        private void HandleExitActivated()
        {
            if (HasSettled || CurrentState != GameState.Playing) return;
            SettleAndEndRun(true);
        }

        private void HandlePlayerDied()
        {
            if (HasSettled || CurrentState == GameState.Win || CurrentState == GameState.GameOver) return;
            SettleAndEndRun(false);
        }

        private void SettleAndEndRun(bool isWin)
        {
            HasSettled = true;
            int collectedShards = _inventory != null
                ? _inventory.GetCountById(ItemData.IdMetaShard)
                : 0;

            LastSettlement = MetaProgressionService.SettleRun(collectedShards, isWin);
            SetState(isWin ? GameState.Win : GameState.GameOver, 0f);
            OnRunSettled?.Invoke(LastSettlement);
        }

        private void SetState(GameState nextState, float timeScale)
        {
            CurrentState = nextState;
            Time.timeScale = timeScale;
            OnStateChanged?.Invoke(CurrentState);
        }

        private void ResolveReferences()
        {
            if (_dungeonGenerator == null) _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
            if (_playerStats == null) _playerStats = FindFirstObjectByType<PlayerStats>();
            if (_playerHealth == null) _playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (_playerConsumable == null) _playerConsumable = FindFirstObjectByType<PlayerConsumable2D>();
            if (_inventory == null) _inventory = FindFirstObjectByType<Inventory.Inventory>();
        }
    }
}