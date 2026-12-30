using System;
using UnityEngine;

namespace NeonBreach.Inventory
{
    /// <summary>
    /// 局內主線任務追蹤器：訂閱 Inventory.OnItemChanged，追蹤門禁卡 (1) 與能源核心 (3)。
    /// </summary>
    public class QuestTracker : MonoBehaviour
    {
        [Header("依賴與目標")]
        [SerializeField] private Inventory targetInventory;
        [SerializeField, Min(1)] private int requiredCoreCount = 3;

        public event Action OnKeycardObtained;
        public event Action<int, int> OnCoreProgressChanged;
        public event Action OnAllCoresCollected;

        public bool HasKeycard { get; private set; }
        public int CoreCount { get; private set; }
        public int RequiredCoreCount => requiredCoreCount;
        public bool IsAllCoresCollected => CoreCount >= requiredCoreCount;

        private bool _allCoresNotified;

        private void OnEnable()
        {
            if (targetInventory == null)
            {
                targetInventory = GetComponent<Inventory>();
                if (targetInventory == null)
                {
                    targetInventory = FindFirstObjectByType<Inventory>();
                }
            }

            if (targetInventory != null)
            {
                targetInventory.OnItemChanged += HandleItemChanged;
            }
        }

        private void OnDisable()
        {
            if (targetInventory != null)
            {
                targetInventory.OnItemChanged -= HandleItemChanged;
            }
        }

        private void Start()
        {
            SyncFromInventory();
        }

        public void SyncFromInventory()
        {
            if (targetInventory == null) return;

            bool hadKeycard = HasKeycard;
            HasKeycard = targetInventory.GetCountById(ItemData.IdKeycard) >= 1;
            if (!hadKeycard && HasKeycard)
            {
                OnKeycardObtained?.Invoke();
            }

            int nextCores = targetInventory.GetCountById(ItemData.IdEnergyCore);
            CoreCount = nextCores;
            OnCoreProgressChanged?.Invoke(CoreCount, requiredCoreCount);

            if (IsAllCoresCollected && !_allCoresNotified)
            {
                _allCoresNotified = true;
                OnAllCoresCollected?.Invoke();
            }
            else if (!IsAllCoresCollected)
            {
                _allCoresNotified = false;
            }
        }

        private void HandleItemChanged(ItemData item, int newCount)
        {
            if (item == null) return;

            if (Inventory.IsIdMatch(item.itemId, ItemData.IdKeycard))
            {
                bool nowHasKeycard = targetInventory != null
                    ? targetInventory.GetCountById(ItemData.IdKeycard) >= 1
                    : newCount >= 1;

                if (!HasKeycard && nowHasKeycard)
                {
                    HasKeycard = true;
                    Debug.Log("[QuestTracker] 已取得門禁卡（Zone A）！");
                    OnKeycardObtained?.Invoke();
                }
                else
                {
                    HasKeycard = nowHasKeycard;
                }
            }
            else if (Inventory.IsIdMatch(item.itemId, ItemData.IdEnergyCore))
            {
                int totalCores = targetInventory != null
                    ? targetInventory.GetCountById(ItemData.IdEnergyCore)
                    : newCount;

                if (totalCores != CoreCount)
                {
                    CoreCount = totalCores;
                    Debug.Log($"[QuestTracker] 能源核心進度：{CoreCount}/{requiredCoreCount}");
                    OnCoreProgressChanged?.Invoke(CoreCount, requiredCoreCount);

                    if (IsAllCoresCollected && !_allCoresNotified)
                    {
                        _allCoresNotified = true;
                        Debug.Log("[QuestTracker] 已集齊全部能源核心！前往 Zone B 啟動逃生傳送門！");
                        OnAllCoresCollected?.Invoke();
                    }
                    else if (!IsAllCoresCollected)
                    {
                        _allCoresNotified = false;
                    }
                }
            }
        }
    }
}