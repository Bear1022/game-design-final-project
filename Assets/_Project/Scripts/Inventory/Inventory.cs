using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonBreach.Inventory
{
    /// <summary>
    /// 玩家局內背包（掛於 Player 根物件）：管理道具增減並以 OnItemChanged 通知外部系統。
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        private readonly Dictionary<ItemData, int> _items = new Dictionary<ItemData, int>();

        public event Action<ItemData, int> OnItemChanged;

        public IReadOnlyDictionary<ItemData, int> Items => _items;

        public void Add(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return;

            WarnIfCategoryIdMismatch(item);

            _items.TryGetValue(item, out int current);
            int next = current + amount;
            _items[item] = next;

            Debug.Log($"[Inventory] +{amount} {item.displayName} (id='{item.itemId}') -> 目前數量: {next}");
            OnItemChanged?.Invoke(item, next);
        }

        public bool TryConsume(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0) return false;
            if (!_items.TryGetValue(item, out int current) || current < amount) return false;

            int next = current - amount;
            if (next <= 0)
            {
                _items.Remove(item);
                next = 0;
            }
            else
            {
                _items[item] = next;
            }

            OnItemChanged?.Invoke(item, next);
            return true;
        }

        public bool TryConsumeById(string itemId, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(itemId) || amount <= 0) return false;

            ItemData target = FindItemById(itemId);
            return target != null && TryConsume(target, amount);
        }

        public int GetCount(ItemData item)
        {
            if (item == null) return 0;
            return _items.TryGetValue(item, out int count) ? count : 0;
        }

        public int GetCountById(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return 0;
            string normalizedTarget = itemId.Trim();

            int total = 0;
            foreach (var kv in _items)
            {
                if (kv.Key != null && IsIdMatch(kv.Key.itemId, normalizedTarget))
                {
                    total += kv.Value;
                }
            }

            return total;
        }

        public void Clear()
        {
            if (_items.Count == 0) return;

            var snapshot = new List<ItemData>(_items.Keys);
            _items.Clear();

            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i] != null)
                {
                    OnItemChanged?.Invoke(snapshot[i], 0);
                }
            }
        }

        public static bool IsIdMatch(string rawId, string expectedId)
        {
            if (string.IsNullOrWhiteSpace(rawId) || string.IsNullOrWhiteSpace(expectedId)) return false;
            return string.Equals(rawId.Trim(), expectedId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private ItemData FindItemById(string itemId)
        {
            string normalizedTarget = itemId.Trim();
            foreach (var kv in _items)
            {
                if (kv.Key != null && kv.Value > 0 && IsIdMatch(kv.Key.itemId, normalizedTarget))
                {
                    return kv.Key;
                }
            }

            return null;
        }

        private static void WarnIfCategoryIdMismatch(ItemData item)
        {
            string expected = item.category switch
            {
                ItemCategory.Key => ItemData.IdKeycard,
                ItemCategory.Core => ItemData.IdEnergyCore,
                ItemCategory.Consumable => ItemData.IdMedkit,
                ItemCategory.Currency => ItemData.IdMetaShard,
                _ => null
            };

            if (!string.IsNullOrEmpty(expected) && !IsIdMatch(item.itemId, expected))
            {
                Debug.LogWarning(
                    $"[Inventory] 道具 '{item.name}' 的 Category 是 {item.category}，但 Item Id 是 '{item.itemId}'（應為 '{expected}'），請到 ScriptableObject 修正以免任務追蹤抓不到！");
            }
        }
    }
}