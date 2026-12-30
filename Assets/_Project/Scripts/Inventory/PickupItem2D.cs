using NeonBreach.Core;
using NeonBreach.Player;
using UnityEngine;

namespace NeonBreach.Inventory
{
    /// <summary>
    /// 場景拾取物：支援「按 E 互動拾取」（keycard/energy_core/medkit）與「距離磁吸自動拾取」（meta_shard）。
    /// </summary>
    public class PickupItem2D : MonoBehaviour, IInteractable
    {
        [Header("物品設定")]
        [SerializeField] private ItemData itemData;
        [SerializeField, Min(1)] private int amount = 1;
        [SerializeField] private bool autoMagnetPickup = false;

        [Header("磁吸設定（僅 autoMagnetPickup 啟用時生效）")]
        [SerializeField, Min(0.5f)] private float magnetRadius = 4.2f;
        [SerializeField, Min(1f)] private float magnetSpeed = 11.0f;
        [SerializeField, Min(0.1f)] private float collectDistance = 0.45f;
        [SerializeField, Min(0f)] private float scatterDuration = 0.22f;

        [Header("視覺")]
        [SerializeField] private SpriteRenderer visualRenderer;
        [SerializeField] private bool applyItemIconSprite = false;

        private Transform _playerTransform;
        private Inventory _playerInventory;
        private Vector2 _scatterVelocity;
        private float _scatterTimer;
        private bool _collected;

        public ItemData ItemData => itemData;
        public int Amount => amount;
        public bool AutoMagnetPickup => autoMagnetPickup;

        public string Prompt
        {
            get
            {
                if (_collected || autoMagnetPickup || itemData == null) return string.Empty;
                string label = string.IsNullOrEmpty(itemData.displayName) ? itemData.itemId : itemData.displayName;
                return amount > 1 ? $"按 E 拾取 {label} x{amount}" : $"按 E 拾取 {label}";
            }
        }

        private void Awake()
        {
            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            ApplyVisual();
        }

        /// <summary>
        /// 動態初始化拾取物資料與數量。
        /// </summary>
        public void Initialize(ItemData data, int qty)
        {
            itemData = data;
            amount = Mathf.Max(1, qty);
            _collected = false;

            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            ApplyVisual();
        }

        /// <summary>
        /// 完整初始化（含磁吸模式與掉落散開初速，供 ShardDropper2D 使用）。
        /// </summary>
        public void Initialize(ItemData data, int qty, bool magnetPickup, Vector2 scatterVelocity = default)
        {
            autoMagnetPickup = magnetPickup;
            _scatterVelocity = scatterVelocity;
            _scatterTimer = scatterVelocity.sqrMagnitude > 0.0001f ? scatterDuration : 0f;
            Initialize(data, qty);
        }

        public bool CanInteract(GameObject actor)
        {
            if (_collected || autoMagnetPickup || itemData == null || actor == null)
            {
                return false;
            }

            return actor.GetComponent<Inventory>() != null;
        }

        public void Interact(GameObject actor)
        {
            if (!CanInteract(actor)) return;

            Inventory inv = actor.GetComponent<Inventory>();
            CollectInto(inv);
        }

        private void Update()
        {
            if (_collected || Time.timeScale <= 0f) return;

            // 掉落初期短暫彈散
            if (_scatterTimer > 0f)
            {
                _scatterTimer -= Time.deltaTime;
                transform.position += (Vector3)(_scatterVelocity * Time.deltaTime);
                _scatterVelocity = Vector2.Lerp(_scatterVelocity, Vector2.zero, Time.deltaTime * 10f);
                return;
            }

            if (!autoMagnetPickup || itemData == null) return;

            if (!EnsurePlayerRefs()) return;

            Vector3 toPlayer = _playerTransform.position - transform.position;
            toPlayer.z = 0f;
            float dist = toPlayer.magnitude;

            if (dist <= collectDistance)
            {
                CollectInto(_playerInventory);
                return;
            }

            if (dist <= magnetRadius)
            {
                // 越靠近吸力越快
                float speedBoost = Mathf.Lerp(1.6f, 1.0f, dist / magnetRadius);
                transform.position = Vector3.MoveTowards(
                    transform.position,
                    _playerTransform.position,
                    magnetSpeed * speedBoost * Time.deltaTime);
            }
        }

        private void CollectInto(Inventory inventory)
        {
            if (_collected || inventory == null || itemData == null) return;

            _collected = true;
            inventory.Add(itemData, amount);
            Destroy(gameObject);
        }

        private bool EnsurePlayerRefs()
        {
            if (_playerTransform != null && _playerInventory != null) return true;

            PlayerController2D pc = FindFirstObjectByType<PlayerController2D>();
            if (pc == null) return false;

            _playerTransform = pc.transform;
            _playerInventory = pc.GetComponent<Inventory>();
            return _playerInventory != null;
        }

        private void ApplyVisual()
        {
            if (visualRenderer == null || itemData == null) return;

            visualRenderer.color = itemData.tint;
            if (applyItemIconSprite && itemData.icon != null)
            {
                visualRenderer.sprite = itemData.icon;
            }
        }
    }
}