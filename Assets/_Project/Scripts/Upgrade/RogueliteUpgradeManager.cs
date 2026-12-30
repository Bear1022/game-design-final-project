using System;
using System.Collections.Generic;
using NeonBreach.Core;
using NeonBreach.Inventory;
using NeonBreach.Player;
using UnityEngine;

namespace NeonBreach.Upgrade
{
    /// <summary>
    /// 局內肉鴿三選一管理器：訂閱 QuestTracker.OnCoreProgressChanged，
    /// 每拾取 1 顆能源核心從 6 張卡池隨機抽出 3 張不重複強化卡並通知 GameFlowManager 切換至 UpgradeSelect。
    /// </summary>
    public class RogueliteUpgradeManager : MonoBehaviour
    {
        [Header("6 張強化卡池")]
        [SerializeField] private List<UpgradeData> upgradePool = new List<UpgradeData>();
        [SerializeField, Min(1)] private int offerCount = 3;

        [Header("場景參考（留空自動尋找）")]
        [SerializeField] private QuestTracker questTracker;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private GameFlowManager gameFlowManager;

        private readonly List<UpgradeData> _currentOptions = new List<UpgradeData>();
        private readonly List<UpgradeData> _appliedUpgrades = new List<UpgradeData>();

        private int _lastProcessedCoreCount;
        private bool _isSelecting;

        public event Action<IReadOnlyList<UpgradeData>> OnUpgradeOptionsOffered;
        public event Action<UpgradeData> OnUpgradeApplied;

        public IReadOnlyList<UpgradeData> CurrentOptions => _currentOptions;
        public IReadOnlyList<UpgradeData> AppliedUpgrades => _appliedUpgrades;
        public bool IsSelecting => _isSelecting;

        private void OnEnable()
        {
            ResolveReferences();
            if (questTracker != null)
            {
                questTracker.OnCoreProgressChanged += HandleCoreProgressChanged;
            }
        }

        private void OnDisable()
        {
            if (questTracker != null)
            {
                questTracker.OnCoreProgressChanged -= HandleCoreProgressChanged;
            }
        }

        private void Start()
        {
            ResolveReferences();
            _lastProcessedCoreCount = questTracker != null ? questTracker.CoreCount : 0;
        }

        private void HandleCoreProgressChanged(int currentCores, int requiredCores)
        {
            if (currentCores <= _lastProcessedCoreCount) return;
            _lastProcessedCoreCount = currentCores;

            OfferUpgrades();
        }

        /// <summary>
        /// 從卡池中隨機抽取最多 3 張不重複的強化卡並進入 UpgradeSelect 狀態。
        /// </summary>
        public void OfferUpgrades()
        {
            ResolveReferences();

            if (gameFlowManager != null && gameFlowManager.CurrentState != GameState.Playing)
            {
                return;
            }

            var validPool = new List<UpgradeData>();
            for (int i = 0; i < upgradePool.Count; i++)
            {
                if (upgradePool[i] != null && !validPool.Contains(upgradePool[i]))
                {
                    validPool.Add(upgradePool[i]);
                }
            }

            if (validPool.Count == 0)
            {
                Debug.LogWarning("[RogueliteUpgradeManager] Upgrade Pool 為空，請至 Inspector 拖入 6 份 UpgradeData 資產！");
                return;
            }

            // Fisher-Yates 洗牌後取前 offerCount 張（不重複）
            for (int i = validPool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (validPool[i], validPool[j]) = (validPool[j], validPool[i]);
            }

            _currentOptions.Clear();
            int count = Mathf.Min(offerCount, validPool.Count);
            for (int i = 0; i < count; i++)
            {
                _currentOptions.Add(validPool[i]);
            }

            _isSelecting = true;
            gameFlowManager?.EnterUpgradeSelect();

            Debug.Log($"[RogueliteUpgradeManager] 觸發三選一強化（共 {_currentOptions.Count} 張選項）。");
            OnUpgradeOptionsOffered?.Invoke(_currentOptions);
        }

        /// <summary>
        /// 套用指定索引的強化卡並恢復 Playing 狀態。
        /// </summary>
        public bool SelectUpgrade(int index)
        {
            if (!_isSelecting || index < 0 || index >= _currentOptions.Count)
            {
                return false;
            }

            ResolveReferences();
            UpgradeData chosen = _currentOptions[index];
            ApplyUpgradeToPlayer(chosen);

            _appliedUpgrades.Add(chosen);
            _currentOptions.Clear();
            _isSelecting = false;

            Debug.Log($"[RogueliteUpgradeManager] 已套用強化：{chosen.title} ({chosen.upgradeType} +{chosen.value})");
            OnUpgradeApplied?.Invoke(chosen);

            gameFlowManager?.ResumeFromUpgradeSelect();
            return true;
        }

        private void ApplyUpgradeToPlayer(UpgradeData upgrade)
        {
            if (upgrade == null || playerStats == null) return;

            switch (upgrade.upgradeType)
            {
                case UpgradeType.ProjectileCount:
                    playerStats.AddUpgrade(projectileCountDelta: Mathf.RoundToInt(upgrade.value));
                    break;
                case UpgradeType.FireRate:
                    playerStats.AddUpgrade(fireRateDelta: upgrade.value);
                    break;
                case UpgradeType.Damage:
                    playerStats.AddUpgrade(damageDelta: Mathf.RoundToInt(upgrade.value));
                    break;
                case UpgradeType.MoveSpeed:
                    playerStats.AddUpgrade(moveSpeedDelta: upgrade.value);
                    break;
                case UpgradeType.PierceCount:
                    playerStats.AddUpgrade(pierceDelta: Mathf.RoundToInt(upgrade.value));
                    break;
                case UpgradeType.BounceCount:
                    playerStats.AddUpgrade(bounceDelta: Mathf.RoundToInt(upgrade.value));
                    break;
            }
        }

        private void ResolveReferences()
        {
            if (questTracker == null) questTracker = FindFirstObjectByType<QuestTracker>();
            if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
            if (gameFlowManager == null) gameFlowManager = FindFirstObjectByType<GameFlowManager>();
        }
    }
}