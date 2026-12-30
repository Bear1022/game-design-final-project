using System;
using NeonBreach.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.Player
{
    /// <summary>
    /// 玩家消耗品使用控制（掛於 Player 根物件）：接收 Send Messages 的 OnUseMedkit (Q) 補血。
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    [RequireComponent(typeof(Inventory.Inventory))]
    public class PlayerConsumable2D : MonoBehaviour
    {
        [Header("急救包設定")]
        [SerializeField] private ItemData medkitItemData;
        [SerializeField, Min(1)] private int baseHealAmount = 35;

        private PlayerHealth _health;
        private Inventory.Inventory _inventory;
        private int _metaHealBonus;

        public event Action<int> OnMedkitUsed;

        public int HealAmount => Mathf.Max(1, baseHealAmount + _metaHealBonus);

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _inventory = GetComponent<Inventory.Inventory>();
        }

        /// <summary>
        /// 預留給局外強化（medkitLevel）調整單次補血量。
        /// </summary>
        public void ApplyMetaHealBonus(int bonusHeal)
        {
            _metaHealBonus = Mathf.Max(0, bonusHeal);
        }

        /// <summary>
        /// 由 PlayerInput (Behavior = Send Messages) 自動呼叫（綁定 Q 鍵）。
        /// </summary>
        public void OnUseMedkit(InputValue value)
        {
            if (!value.isPressed || Time.timeScale <= 0f) return;
            TryUseMedkit();
        }

        public bool TryUseMedkit()
        {
            if (_health == null || _inventory == null || _health.IsDead) return false;
            if (_health.CurrentHP >= _health.MaxHP)
            {
                Debug.Log("[PlayerConsumable2D] 生命值已滿，無需使用急救包。");
                return false;
            }

            bool consumed = medkitItemData != null
                ? _inventory.TryConsume(medkitItemData, 1)
                : _inventory.TryConsumeById(ItemData.IdMedkit, 1);

            if (!consumed)
            {
                Debug.Log("[PlayerConsumable2D] 背包內沒有急救包。");
                return false;
            }

            int heal = HealAmount;
            _health.Heal(heal);
            Debug.Log($"[PlayerConsumable2D] 使用急救包，回復 {heal} HP（目前 {_health.CurrentHP}/{_health.MaxHP}）。");
            OnMedkitUsed?.Invoke(heal);
            return true;
        }
    }
}