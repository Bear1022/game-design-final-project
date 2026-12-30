using System;
using NeonBreach.Core;
using NeonBreach.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonBreach.UI
{
    /// <summary>
    /// MainMenu 場景正式 uGUI 控制器：管理出擊設定（Seed / 隨機鈕 / 難度寫入 RunConfig）與局外永久商店（save.json）。
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Serializable]
        public class MetaUpgradeRowUI
        {
            public MetaStatType statType;
            public TMP_Text levelText;
            public TMP_Text bonusText;
            public TMP_Text costText;
            public Button upgradeButton;
        }

        [Header("場景設定")]
        [SerializeField] private string gameplaySceneName = "Gameplay";

        [Header("出擊設定 — Seed 與難度")]
        [SerializeField] private TMP_InputField seedInputField;
        [SerializeField] private Button randomSeedButton;
        [SerializeField] private TMP_Dropdown difficultyDropdown;
        [SerializeField] private Button easyButton;
        [SerializeField] private Button normalButton;
        [SerializeField] private Button hardButton;
        [SerializeField] private TMP_Text difficultyInfoText;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button quitGameButton;

        [Header("按鈕狀態色（賽博青橙）")]
        [SerializeField] private Color selectedOutlineColor = new Color(0.000f, 0.941f, 1.000f, 1f);   // #00F0FF
        [SerializeField] private Color unselectedOutlineColor = new Color(0.122f, 0.431f, 0.549f, 1f); // #1F6E8C

        [Header("局外永久強化商店")]
        [SerializeField] private TMP_Text totalShardsText;
        [SerializeField] private MetaUpgradeRowUI[] metaRows = new MetaUpgradeRowUI[4];
        [SerializeField] private Button resetSaveButton;

        private int _selectedDifficultyIndex = 1; // 0=Easy, 1=Normal, 2=Hard

        private static readonly float[] DifficultyObstacleRates = { 0.16f, 0.22f, 0.30f };
        private static readonly string[] DifficultyLabels = { "Easy", "Normal", "Hard" };

        private void Awake()
        {
            Time.timeScale = 1f;

            if (seedInputField != null)
            {
                seedInputField.contentType = TMP_InputField.ContentType.IntegerNumber;
            }

            if (randomSeedButton != null)
            {
                randomSeedButton.onClick.AddListener(OnClickRandomSeed);
            }

            if (difficultyDropdown != null)
            {
                difficultyDropdown.onValueChanged.AddListener(SetDifficultyIndex);
                difficultyDropdown.value = _selectedDifficultyIndex;
            }

            if (easyButton != null) easyButton.onClick.AddListener(() => SetDifficultyIndex(0));
            if (normalButton != null) normalButton.onClick.AddListener(() => SetDifficultyIndex(1));
            if (hardButton != null) hardButton.onClick.AddListener(() => SetDifficultyIndex(2));

            if (startGameButton != null) startGameButton.onClick.AddListener(OnClickStartGame);
            if (quitGameButton != null) quitGameButton.onClick.AddListener(OnClickQuitGame);
            if (resetSaveButton != null) resetSaveButton.onClick.AddListener(OnClickResetSave);

            if (metaRows != null)
            {
                for (int i = 0; i < metaRows.Length; i++)
                {
                    MetaUpgradeRowUI row = metaRows[i];
                    if (row?.upgradeButton == null) continue;

                    MetaStatType capturedStat = row.statType;
                    row.upgradeButton.onClick.AddListener(() => MetaProgressionService.TryUpgrade(capturedStat));
                }
            }
        }

        private void OnEnable()
        {
            MetaProgressionService.OnMetaDataChanged += HandleMetaDataChanged;
        }

        private void OnDisable()
        {
            MetaProgressionService.OnMetaDataChanged -= HandleMetaDataChanged;
        }

        private void OnDestroy()
        {
            if (randomSeedButton != null) randomSeedButton.onClick.RemoveListener(OnClickRandomSeed);
            if (difficultyDropdown != null) difficultyDropdown.onValueChanged.RemoveListener(SetDifficultyIndex);
            if (startGameButton != null) startGameButton.onClick.RemoveListener(OnClickStartGame);
            if (quitGameButton != null) quitGameButton.onClick.RemoveListener(OnClickQuitGame);
            if (resetSaveButton != null) resetSaveButton.onClick.RemoveListener(OnClickResetSave);
        }

        private void Start()
        {
            MetaSaveData data = MetaProgressionService.Load();
            RefreshMetaUI(data);
            RefreshDifficultyUI();
        }

        public void SetDifficultyIndex(int index)
        {
            _selectedDifficultyIndex = Mathf.Clamp(index, 0, DifficultyObstacleRates.Length - 1);
            if (difficultyDropdown != null && difficultyDropdown.value != _selectedDifficultyIndex)
            {
                difficultyDropdown.SetValueWithoutNotify(_selectedDifficultyIndex);
            }

            RefreshDifficultyUI();
        }

        private void OnClickRandomSeed()
        {
            if (seedInputField == null) return;
            int randomSeed = UnityEngine.Random.Range(1000, 99999);
            seedInputField.text = randomSeed.ToString();
        }

        private void RefreshDifficultyUI()
        {
            if (difficultyInfoText != null)
            {
                float rate = DifficultyObstacleRates[_selectedDifficultyIndex];
                string label = DifficultyLabels[_selectedDifficultyIndex];
                difficultyInfoText.text = $"難度：{label}（障礙物密度 {Mathf.RoundToInt(rate * 100f)}%）";
            }

            UpdateDifficultyButtonVisual(easyButton, _selectedDifficultyIndex == 0);
            UpdateDifficultyButtonVisual(normalButton, _selectedDifficultyIndex == 1);
            UpdateDifficultyButtonVisual(hardButton, _selectedDifficultyIndex == 2);
        }

        private void UpdateDifficultyButtonVisual(Button btn, bool selected)
        {
            if (btn == null) return;

            Outline outline = btn.GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectColor = selected ? selectedOutlineColor : unselectedOutlineColor;
            }
            else if (btn.targetGraphic != null)
            {
                btn.targetGraphic.color = selected ? selectedOutlineColor : unselectedOutlineColor;
            }
        }

        private void HandleMetaDataChanged(MetaSaveData data)
        {
            RefreshMetaUI(data);
        }

        private void RefreshMetaUI(MetaSaveData data)
        {
            if (data == null) return;

            if (totalShardsText != null)
            {
                totalShardsText.text = data.totalShards.ToString();
            }

            if (metaRows == null) return;

            for (int i = 0; i < metaRows.Length; i++)
            {
                MetaUpgradeRowUI row = metaRows[i];
                if (row == null) continue;

                int lv = MetaProgressionService.GetLevel(row.statType);
                int nextCost = MetaProgressionService.GetNextCost(row.statType);
                bool canUpgrade = MetaProgressionService.CanUpgrade(row.statType);

                if (row.levelText != null)
                {
                    row.levelText.text = $"Lv.{lv} / {MetaProgressionService.MaxLevel}";
                }

                if (row.bonusText != null)
                {
                    row.bonusText.text = FormatMetaBonus(row.statType);
                }

                if (row.costText != null)
                {
                    row.costText.text = nextCost > 0 ? $"{nextCost}" : "MAX";
                }

                if (row.upgradeButton != null)
                {
                    row.upgradeButton.interactable = canUpgrade;
                }
            }
        }

        private static string FormatMetaBonus(MetaStatType stat)
        {
            return stat switch
            {
                MetaStatType.HP => $"生命上限：{MetaProgressionService.TotalMaxHP}（+{MetaProgressionService.BonusMaxHP}）",
                MetaStatType.Damage => $"基礎傷害：{MetaProgressionService.TotalDamage}（+{MetaProgressionService.BonusDamage}）",
                MetaStatType.Speed => $"移動速度：{MetaProgressionService.TotalMoveSpeed:F1}（+{MetaProgressionService.BonusMoveSpeed:F1}）",
                MetaStatType.Medkit => $"補血 {MetaProgressionService.TotalMedkitHeal} / 開場補包 x{MetaProgressionService.StartingMedkitCount}",
                _ => string.Empty
            };
        }

        private void OnClickStartGame()
        {
            bool useCustomSeed = false;
            int parsedSeed = 1403;

            if (seedInputField != null && !string.IsNullOrWhiteSpace(seedInputField.text))
            {
                if (int.TryParse(seedInputField.text.Trim(), out int userSeed))
                {
                    useCustomSeed = true;
                    parsedSeed = userSeed;
                }
            }

            float obstacleRate = DifficultyObstacleRates[_selectedDifficultyIndex];
            string difficultyLabel = DifficultyLabels[_selectedDifficultyIndex];

            RunConfig.SetRun(useCustomSeed, parsedSeed, obstacleRate, difficultyLabel);
            Time.timeScale = 1f;

            if (Application.CanStreamedLevelBeLoaded(gameplaySceneName))
            {
                SceneManager.LoadScene(gameplaySceneName);
            }
            else
            {
                Debug.LogError($"[MainMenuController] 無法載入場景 '{gameplaySceneName}'！請至 File > Build Profiles > Scene List 加入 MainMenu 與 Gameplay。");
            }
        }

        private void OnClickResetSave()
        {
            MetaProgressionService.ResetSave();
        }

        private void OnClickQuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}