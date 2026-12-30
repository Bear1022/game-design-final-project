using System;
using System.Collections.Generic;
using NeonBreach.Core;
using NeonBreach.Inventory;
using NeonBreach.LevelGen;
using NeonBreach.Meta;
using NeonBreach.Player;
using NeonBreach.Upgrade;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeonBreach.UI
{
    /// <summary>
    /// Gameplay 場景正式 uGUI 控制器：嚴格遵守「只訂閱顯示、不改寫核心邏輯」。
    /// 負責常駐 HUD（血條、4 物品計數、任務目標、地下城互動提示與浮動 Toast）與 Modal（選卡／暫停／結算）。
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Serializable]
        public class UpgradeCardSlot
        {
            public GameObject root;
            public Button button;
            public TMP_Text titleText;
            public TMP_Text descriptionText;
            public TMP_Text statBadgeText;
            public Image iconImage;
            public Image borderImage;
        }

        [Header("常駐 HUD — 生命值")]
        [SerializeField] private Slider hpSlider;
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private Color normalHpColor = new Color(0.000f, 0.941f, 1.000f, 1f); // #00F0FF
        [SerializeField] private Color lowHpColor = new Color(1.000f, 0.165f, 0.329f, 1f);    // #FF2A54
        [SerializeField, Range(0.05f, 0.6f)] private float lowHpThreshold = 0.30f;

        [Header("常駐 HUD — 背包 4 項數量")]
        [SerializeField] private TMP_Text keycardCountText;
        [SerializeField] private TMP_Text energyCoreCountText;
        [SerializeField] private TMP_Text medkitCountText;
        [SerializeField] private TMP_Text metaShardCountText;

        [Header("常駐 HUD — 任務與地下城互動彈窗")]
        [SerializeField] private TMP_Text questObjectiveText;
        [SerializeField] private GameObject promptPanel;
        [SerializeField] private TMP_Text promptText;

        [Header("可選：地下城風格事件浮動提示 Toast")]
        [SerializeField] private GameObject toastPanel;
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private CanvasGroup toastCanvasGroup;
        [SerializeField, Min(0.5f)] private float toastDuration = 2.4f;

        [Header("Modal — 三選一強化面板")]
        [SerializeField] private GameObject upgradePanel;
        [SerializeField] private UpgradeCardSlot[] upgradeCards = new UpgradeCardSlot[3];

        [Header("Modal — 暫停面板")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseMainMenuButton;

        [Header("Modal — 勝負結算面板")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultSummaryText;
        [SerializeField] private Button retrySameSeedButton;
        [SerializeField] private Button retryNewSeedButton;
        [SerializeField] private Button resultMainMenuButton;
        [SerializeField] private Color winTitleColor = new Color(0.000f, 1.000f, 0.667f, 1f);  // #00FFAA
        [SerializeField] private Color loseTitleColor = new Color(1.000f, 0.165f, 0.329f, 1f); // #FF2A54

        private PlayerHealth _playerHealth;
        private Inventory.Inventory _inventory;
        private QuestTracker _questTracker;
        private PlayerInteractor2D _interactor;
        private PlayerConsumable2D _consumable;
        private GameFlowManager _gameFlow;
        private RogueliteUpgradeManager _upgradeManager;
        private DungeonGenerator2D _dungeonGenerator;
        private LockedGate2D _boundGate;

        private float _toastTimer;

        private void Awake()
        {
            WireStaticButtons();
            HideAllModals();
            SetPromptVisible(string.Empty);
            if (toastPanel != null) toastPanel.SetActive(false);
        }

        private void OnEnable()
        {
            ResolveReferences();

            if (_playerHealth != null) _playerHealth.OnHealthChanged += HandleHealthChanged;
            if (_inventory != null) _inventory.OnItemChanged += HandleItemChanged;
            if (_interactor != null) _interactor.OnPromptChanged += HandlePromptChanged;
            if (_consumable != null) _consumable.OnMedkitUsed += HandleMedkitUsed;

            if (_questTracker != null)
            {
                _questTracker.OnKeycardObtained += HandleKeycardObtained;
                _questTracker.OnCoreProgressChanged += HandleCoreProgressChanged;
                _questTracker.OnAllCoresCollected += HandleAllCoresCollected;
            }

            if (_gameFlow != null)
            {
                _gameFlow.OnStateChanged += HandleGameStateChanged;
                _gameFlow.OnRunSettled += HandleRunSettled;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeOptionsOffered += HandleUpgradeOptionsOffered;
                _upgradeManager.OnUpgradeApplied += HandleUpgradeApplied;
            }

            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated += HandleLevelGenerated;
            }
        }

        private void OnDisable()
        {
            if (_playerHealth != null) _playerHealth.OnHealthChanged -= HandleHealthChanged;
            if (_inventory != null) _inventory.OnItemChanged -= HandleItemChanged;
            if (_interactor != null) _interactor.OnPromptChanged -= HandlePromptChanged;
            if (_consumable != null) _consumable.OnMedkitUsed -= HandleMedkitUsed;

            if (_questTracker != null)
            {
                _questTracker.OnKeycardObtained -= HandleKeycardObtained;
                _questTracker.OnCoreProgressChanged -= HandleCoreProgressChanged;
                _questTracker.OnAllCoresCollected -= HandleAllCoresCollected;
            }

            if (_gameFlow != null)
            {
                _gameFlow.OnStateChanged -= HandleGameStateChanged;
                _gameFlow.OnRunSettled -= HandleRunSettled;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeOptionsOffered -= HandleUpgradeOptionsOffered;
                _upgradeManager.OnUpgradeApplied -= HandleUpgradeApplied;
            }

            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated -= HandleLevelGenerated;
            }

            UnbindGate();
        }

        private void OnDestroy()
        {
            UnwireStaticButtons();
        }

        private void Start()
        {
            ResolveReferences();

            if (_dungeonGenerator != null && _dungeonGenerator.LockedGateObject != null)
            {
                BindGate(_dungeonGenerator.LockedGateObject);
            }

            RefreshAllHUD();
            if (_gameFlow != null)
            {
                HandleGameStateChanged(_gameFlow.CurrentState);
            }
        }

        private void Update()
        {
            if (_interactor != null)
            {
                bool allowPrompt = _gameFlow == null || _gameFlow.IsPlaying;
                SetPromptVisible(allowPrompt ? _interactor.CurrentPrompt : string.Empty);
            }

            if (_gameFlow != null && _gameFlow.CurrentState == GameState.UpgradeSelect &&
                _upgradeManager != null && Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) _upgradeManager.SelectUpgrade(0);
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) _upgradeManager.SelectUpgrade(1);
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) _upgradeManager.SelectUpgrade(2);
            }

            UpdateToastTimer();
        }

        private void RefreshAllHUD()
        {
            if (_playerHealth != null)
            {
                HandleHealthChanged(_playerHealth.CurrentHP, _playerHealth.MaxHP);
            }

            RefreshInventoryDisplay();
            RefreshQuestDisplay();
            SetPromptVisible(_interactor != null ? _interactor.CurrentPrompt : string.Empty);
        }

        private void HandleHealthChanged(int current, int max)
        {
            float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (hpSlider != null)
            {
                hpSlider.minValue = 0f;
                hpSlider.maxValue = Mathf.Max(1, max);
                hpSlider.value = current;
            }

            if (hpFillImage != null)
            {
                if (hpSlider == null)
                {
                    hpFillImage.fillAmount = ratio;
                }
                hpFillImage.color = ratio <= lowHpThreshold ? lowHpColor : normalHpColor;
            }

            if (hpText != null)
            {
                hpText.text = $"HP  {current} / {max}";
            }
        }

        private void HandleItemChanged(ItemData item, int newCount)
        {
            RefreshInventoryDisplay();
        }

        private void RefreshInventoryDisplay()
        {
            if (_inventory == null) return;

            if (keycardCountText != null)
                keycardCountText.text = $"{_inventory.GetCountById(ItemData.IdKeycard)} / 1";
            if (energyCoreCountText != null)
                energyCoreCountText.text = $"{_inventory.GetCountById(ItemData.IdEnergyCore)} / {(_questTracker != null ? _questTracker.RequiredCoreCount : 3)}";
            if (medkitCountText != null)
                medkitCountText.text = $"x{_inventory.GetCountById(ItemData.IdMedkit)}";
            if (metaShardCountText != null)
                metaShardCountText.text = _inventory.GetCountById(ItemData.IdMetaShard).ToString();
        }

        private void HandleKeycardObtained()
        {
            RefreshQuestDisplay();
            ShowToast("已取得【門禁卡】 - 前往中牆開啟隔離門！");
        }

        private void HandleCoreProgressChanged(int current, int required)
        {
            RefreshInventoryDisplay();
            RefreshQuestDisplay();
            if (current > 0 && current < required)
            {
                ShowToast($"吸收能源核心 ({current}/{required})");
            }
        }

        private void HandleAllCoresCollected()
        {
            RefreshQuestDisplay();
            ShowToast("能源核心已集齊！前往 Zone B 啟動逃生傳送門！");
        }

        private void HandleMedkitUsed(int healedAmount)
        {
            ShowToast($"使用急救包  +{healedAmount} HP");
        }

        private void HandleGateOpened()
        {
            RefreshQuestDisplay();
            ShowToast("隔離門已解鎖 - 進入 Zone B 區域！");
        }

        private void HandlePromptChanged(string prompt)
        {
            bool allowPrompt = _gameFlow == null || _gameFlow.IsPlaying;
            SetPromptVisible(allowPrompt ? prompt : string.Empty);
        }

        private void SetPromptVisible(string prompt)
        {
            bool show = !string.IsNullOrEmpty(prompt);
            if (promptPanel != null && promptPanel.activeSelf != show)
            {
                promptPanel.SetActive(show);
            }

            if (promptText != null && show)
            {
                promptText.text = prompt;
            }
        }

        private void RefreshQuestDisplay()
        {
            if (questObjectiveText == null) return;

            bool hasKey = _questTracker != null && _questTracker.HasKeycard;
            bool gateOpen = _dungeonGenerator != null && _dungeonGenerator.CurrentMap != null && _dungeonGenerator.CurrentMap.isGateOpen;
            int cores = _questTracker != null ? _questTracker.CoreCount : 0;
            int reqCores = _questTracker != null ? _questTracker.RequiredCoreCount : 3;
            bool allCores = _questTracker != null && _questTracker.IsAllCoresCollected;

            string step1 = hasKey
                ? "<color=#00FFAA>[OK] 1. 尋找門禁卡 (1/1)</color>"
                : "<color=#FFE600>> 1. 尋找門禁卡 (0/1) [Zone A]</color>";

            string step2 = allCores
                ? $"<color=#00FFAA>[OK] 2. 收集能源核心 ({cores}/{reqCores})</color>"
                : (hasKey
                    ? (gateOpen
                        ? $"<color=#FFE600>> 2. 收集能源核心 ({cores}/{reqCores})</color>"
                        : $"<color=#FFE600>> 2. 開啟中牆隔離門並收集核心 ({cores}/{reqCores})</color>")
                    : $"<color=#94A3B8>  2. 收集能源核心 ({cores}/{reqCores})</color>");

            string step3 = allCores
                ? "<color=#00E5FF>> 3. 前往 Zone B 啟動逃生傳送門！</color>"
                : "<color=#94A3B8>  3. 前往逃生傳送門</color>";

            questObjectiveText.text = $"{step1}\n{step2}\n{step3}";
        }

        private void HandleUpgradeOptionsOffered(IReadOnlyList<UpgradeData> options)
        {
            if (upgradeCards == null) return;

            for (int i = 0; i < upgradeCards.Length; i++)
            {
                UpgradeCardSlot slot = upgradeCards[i];
                if (slot == null) continue;

                bool hasOption = options != null && i < options.Count && options[i] != null;
                if (slot.root != null) slot.root.SetActive(hasOption);
                if (!hasOption) continue;

                UpgradeData upg = options[i];
                if (slot.titleText != null) slot.titleText.text = $"[{i + 1}] {upg.title}";
                if (slot.descriptionText != null) slot.descriptionText.text = upg.description;
                if (slot.statBadgeText != null) slot.statBadgeText.text = FormatUpgradeBadge(upg);

                if (slot.iconImage != null)
                {
                    slot.iconImage.enabled = upg.icon != null;
                    slot.iconImage.sprite = upg.icon;
                }

                if (slot.borderImage != null)
                {
                    slot.borderImage.color = upg.accentColor;
                }

                if (slot.button != null)
                {
                    int capturedIndex = i;
                    slot.button.onClick.RemoveAllListeners();
                    slot.button.onClick.AddListener(() => _upgradeManager?.SelectUpgrade(capturedIndex));
                }
            }
        }

        private void HandleUpgradeApplied(UpgradeData chosen)
        {
            if (chosen != null)
            {
                ShowToast($"強化套用：{chosen.title} ({FormatUpgradeBadge(chosen)})");
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (upgradePanel != null) upgradePanel.SetActive(state == GameState.UpgradeSelect);
            if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
            if (resultPanel != null) resultPanel.SetActive(state == GameState.Win || state == GameState.GameOver);

            if (state != GameState.Playing)
            {
                SetPromptVisible(string.Empty);
            }
            else if (_interactor != null)
            {
                SetPromptVisible(_interactor.CurrentPrompt);
            }
        }

        private void HandleRunSettled(RunSettlementResult result)
        {
            if (resultTitleText != null)
            {
                resultTitleText.text = result.isWin ? "勝利撤離 - ESCAPED" : "任務失敗 - SIGNAL LOST";
                resultTitleText.color = result.isWin ? winTitleColor : loseTitleColor;
            }

            if (resultSummaryText != null)
            {
                string seedInfo = string.Empty;
                if (_dungeonGenerator != null && _dungeonGenerator.CurrentMap != null)
                {
                    LevelValidationResult v = _dungeonGenerator.LastValidation;
                    seedInfo = $"\n\n<color=#94A3B8>地圖 Seed：{_dungeonGenerator.CurrentMap.seed}  |  最短路：{v.shortestPathLength}  |  DetourRatio：{v.detourRatio:F2}</color>";
                }

                string bonusLine = result.isWin
                    ? $"通關獎勵：<b><color=#00FFAA>+{result.winBonusShards}</color></b>"
                    : "失敗保底：<b><color=#FFE600>保留 50% 異質碎片</color></b>";

                resultSummaryText.text =
                    $"本局收集碎片：<b>{result.collectedShards}</b>\n" +
                    $"實際帶出碎片：<b>{result.keptShards}</b>\n" +
                    $"{bonusLine}\n" +
                    $"本局實得總計：<b><color=#00E5FF>+{result.totalEarnedShards}</color></b>\n" +
                    $"基地總異質碎片：<b><color=#B388FF>{result.newTotalShards}</color></b>" +
                    seedInfo;
            }
        }

        private void HandleLevelGenerated(GridMapData map)
        {
            if (_dungeonGenerator != null && _dungeonGenerator.LockedGateObject != null)
            {
                BindGate(_dungeonGenerator.LockedGateObject);
            }

            RefreshQuestDisplay();
        }

        private void BindGate(GameObject gateObj)
        {
            UnbindGate();
            if (gateObj == null) return;

            _boundGate = gateObj.GetComponent<LockedGate2D>();
            if (_boundGate != null)
            {
                _boundGate.OnGateOpened += HandleGateOpened;
            }
        }

        private void UnbindGate()
        {
            if (_boundGate != null)
            {
                _boundGate.OnGateOpened -= HandleGateOpened;
                _boundGate = null;
            }
        }

        private void ShowToast(string message)
        {
            if (toastPanel == null || toastText == null || string.IsNullOrEmpty(message)) return;

            toastText.text = message;
            toastPanel.SetActive(true);
            _toastTimer = toastDuration;
            if (toastCanvasGroup != null) toastCanvasGroup.alpha = 1f;
        }

        private void UpdateToastTimer()
        {
            if (_toastTimer <= 0f) return;

            _toastTimer -= Time.unscaledDeltaTime;
            if (toastCanvasGroup != null && _toastTimer < 0.45f)
            {
                toastCanvasGroup.alpha = Mathf.Clamp01(_toastTimer / 0.45f);
            }

            if (_toastTimer <= 0f && toastPanel != null)
            {
                toastPanel.SetActive(false);
            }
        }

        private void HideAllModals()
        {
            if (upgradePanel != null) upgradePanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(false);
        }

        private void WireStaticButtons()
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(OnClickResume);
            if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(OnClickRestartDefault);
            if (pauseMainMenuButton != null) pauseMainMenuButton.onClick.AddListener(OnClickMainMenu);

            if (retrySameSeedButton != null) retrySameSeedButton.onClick.AddListener(OnClickRetrySameSeed);
            if (retryNewSeedButton != null) retryNewSeedButton.onClick.AddListener(OnClickRetryNewSeed);
            if (resultMainMenuButton != null) resultMainMenuButton.onClick.AddListener(OnClickMainMenu);
        }

        private void UnwireStaticButtons()
        {
            if (resumeButton != null) resumeButton.onClick.RemoveListener(OnClickResume);
            if (pauseRestartButton != null) pauseRestartButton.onClick.RemoveListener(OnClickRestartDefault);
            if (pauseMainMenuButton != null) pauseMainMenuButton.onClick.RemoveListener(OnClickMainMenu);

            if (retrySameSeedButton != null) retrySameSeedButton.onClick.RemoveListener(OnClickRetrySameSeed);
            if (retryNewSeedButton != null) retryNewSeedButton.onClick.RemoveListener(OnClickRetryNewSeed);
            if (resultMainMenuButton != null) resultMainMenuButton.onClick.RemoveListener(OnClickMainMenu);
        }

        private void OnClickResume() => _gameFlow?.ResumeGame();
        private void OnClickRestartDefault() => _gameFlow?.RestartRun();
        private void OnClickRetrySameSeed() => _gameFlow?.RestartRunSameSeed();
        private void OnClickRetryNewSeed() => _gameFlow?.RestartRunNewSeed();
        private void OnClickMainMenu() => _gameFlow?.ReturnToMainMenu();

        private static string FormatUpgradeBadge(UpgradeData upg)
        {
            return upg.upgradeType switch
            {
                UpgradeType.ProjectileCount => $"彈道 +{Mathf.RoundToInt(upg.value)}",
                UpgradeType.FireRate => $"射速 +{upg.value:F1}/s",
                UpgradeType.Damage => $"傷害 +{Mathf.RoundToInt(upg.value)}",
                UpgradeType.MoveSpeed => $"移速 +{upg.value:F1}",
                UpgradeType.PierceCount => $"穿透 +{Mathf.RoundToInt(upg.value)}",
                UpgradeType.BounceCount => $"跳彈 +{Mathf.RoundToInt(upg.value)}",
                _ => $"+{upg.value}"
            };
        }

        private void ResolveReferences()
        {
            if (_playerHealth == null) _playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (_inventory == null) _inventory = FindFirstObjectByType<Inventory.Inventory>();
            if (_questTracker == null) _questTracker = FindFirstObjectByType<QuestTracker>();
            if (_interactor == null) _interactor = FindFirstObjectByType<PlayerInteractor2D>();
            if (_consumable == null) _consumable = FindFirstObjectByType<PlayerConsumable2D>();
            if (_gameFlow == null) _gameFlow = FindFirstObjectByType<GameFlowManager>();
            if (_upgradeManager == null) _upgradeManager = FindFirstObjectByType<RogueliteUpgradeManager>();
            if (_dungeonGenerator == null) _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
        }
    }
}