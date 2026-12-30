using System;
using NeonBreach.Core;
using NeonBreach.Inventory;
using UnityEngine;

namespace NeonBreach.LevelGen
{
    using Inventory = NeonBreach.Inventory.Inventory;
    /// <summary>
    /// DAG 單一隔離門：
    /// - 父物件（Interactable Layer + Trigger BoxCollider2D）負責給 PlayerInteractor2D 偵測與提示。
    /// - 子物件 ObstacleBlocker（Obstacle Layer + 非 Trigger BoxCollider2D）負責擋人、擋子彈與擋視線。
    /// 開門後將 GridMapData.isGateOpen = true，關閉阻擋並通知 OnGateOpened。
    /// </summary>
    public class LockedGate2D : MonoBehaviour, IInteractable
    {
        private const string InteractableLayerName = "Interactable";
        private const string ObstacleLayerName = "Obstacle";
        private const string BlockerChildName = "ObstacleBlocker";

        [Header("碰撞與視覺")]
        [SerializeField] private BoxCollider2D interactTriggerCollider;
        [SerializeField] private BoxCollider2D obstacleBlockerCollider;
        [SerializeField] private SpriteRenderer gateRenderer;
        [SerializeField] private Color lockedColor = new Color(1.00f, 0.30f, 0.43f, 1f);
        [SerializeField] private Color openedColor = new Color(0.00f, 1.00f, 0.667f, 0.45f); // #00FFAA
        [SerializeField] private bool consumeKeycardOnOpen = false;

        private GridMapData _map;
        private QuestTracker _questTracker;
        private NeonBreach.Inventory.Inventory _playerInventory;
        private bool _isOpen;

        public event Action OnGateOpened;

        public bool IsOpen => _isOpen;

        public string Prompt
        {
            get
            {
                if (_isOpen) return string.Empty;
                return PlayerHasKeycard(null) ? "按 E 開啟隔離門" : "需要門禁卡（Zone A）";
            }
        }

        private void Awake()
        {
            EnsureSetup();
        }

        /// <summary>
        /// 由 DungeonGenerator2D 綁定當前地圖並重置為上鎖狀態。
        /// </summary>
        public void Initialize(GridMapData map)
        {
            _map = map;
            _isOpen = false;
            EnsureSetup();

            if (_map != null)
            {
                _map.isGateOpen = false;
            }

            ApplyGateState(false);
        }

        public bool CanInteract(GameObject actor)
        {
            return !_isOpen;
        }

        public void Interact(GameObject actor)
        {
            if (_isOpen) return;

            if (!PlayerHasKeycard(actor))
            {
                Debug.Log("[LockedGate2D] 需要門禁卡（Zone A）才能開啟隔離門。");
                return;
            }

            if (consumeKeycardOnOpen)
            {
                Inventory inv = actor != null ? actor.GetComponent<Inventory>() : FindFirstObjectByType<Inventory>();
                inv?.TryConsumeById(ItemData.IdKeycard, 1);
            }

            OpenGate();
        }

        public void OpenGate()
        {
            if (_isOpen) return;

            _isOpen = true;
            if (_map != null)
            {
                _map.isGateOpen = true;
            }

            ApplyGateState(true);
            Debug.Log("[LockedGate2D] 隔離門已開啟！Zone B 通路與 A* 跨區尋路已解鎖。");
            OnGateOpened?.Invoke();
        }

        private bool PlayerHasKeycard(GameObject actor)
        {
            if (actor != null)
            {
                Inventory actorInv = actor.GetComponent<Inventory>();
                if (actorInv != null)
                {
                    return actorInv.GetCountById(ItemData.IdKeycard) >= 1;
                }
            }

            if (_questTracker == null)
            {
                _questTracker = FindFirstObjectByType<QuestTracker>();
            }
            if (_questTracker != null)
            {
                return _questTracker.HasKeycard;
            }

            if (_playerInventory == null)
            {
                _playerInventory = FindFirstObjectByType<Inventory>();
            }

            return _playerInventory != null && _playerInventory.GetCountById(ItemData.IdKeycard) >= 1;
        }

        private void EnsureSetup()
        {
            if (gateRenderer == null)
            {
                gateRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            // 確保父物件在 Interactable 圖層且為略大的 Trigger 感應區
            int interLayer = LayerMask.NameToLayer(InteractableLayerName);
            if (interLayer >= 0)
            {
                gameObject.layer = interLayer;
            }

            if (interactTriggerCollider == null)
            {
                interactTriggerCollider = GetComponent<BoxCollider2D>();
                if (interactTriggerCollider == null)
                {
                    interactTriggerCollider = gameObject.AddComponent<BoxCollider2D>();
                }
            }
            interactTriggerCollider.isTrigger = true;
            interactTriggerCollider.size = new Vector2(1.35f, 1.35f);

            // 確保子物件 ObstacleBlocker 在 Obstacle 圖層且為實體非 Trigger 阻擋體
            if (obstacleBlockerCollider == null)
            {
                Transform blockerTf = transform.Find(BlockerChildName);
                if (blockerTf == null)
                {
                    var blockerObj = new GameObject(BlockerChildName);
                    blockerTf = blockerObj.transform;
                    blockerTf.SetParent(transform, false);
                }

                int obsLayer = LayerMask.NameToLayer(ObstacleLayerName);
                if (obsLayer >= 0)
                {
                    blockerTf.gameObject.layer = obsLayer;
                }

                obstacleBlockerCollider = blockerTf.GetComponent<BoxCollider2D>();
                if (obstacleBlockerCollider == null)
                {
                    obstacleBlockerCollider = blockerTf.gameObject.AddComponent<BoxCollider2D>();
                }
            }
            obstacleBlockerCollider.isTrigger = false;
            obstacleBlockerCollider.size = new Vector2(1.04f, 1.04f);
        }

        private void ApplyGateState(bool open)
        {
            if (obstacleBlockerCollider != null)
            {
                obstacleBlockerCollider.enabled = !open;
            }

            if (interactTriggerCollider != null)
            {
                interactTriggerCollider.enabled = !open;
            }

            if (gateRenderer != null)
            {
                gateRenderer.color = open ? openedColor : lockedColor;
                gateRenderer.sortingOrder = open ? -2 : 2;
            }
        }
    }
}