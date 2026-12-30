using System;
using NeonBreach.Core;
using NeonBreach.Inventory;
using UnityEngine;

namespace NeonBreach.LevelGen
{
    /// <summary>
    /// Zone B 逃生傳送門：需集齊全部能源核心 (3/3) 才亮起並允許啟動通關。
    /// </summary>
    public class ExitPortal2D : MonoBehaviour, IInteractable
    {
        [Header("視覺色票")]
        [SerializeField] private SpriteRenderer portalRenderer;
        [SerializeField] private Color lockedColor = new Color(0.290f, 0.333f, 0.408f, 1f); // #4A5568
        [SerializeField] private Color readyColor = new Color(0.000f, 0.898f, 1.000f, 1f);  // #00E5FF

        private QuestTracker _questTracker;
        private bool _activated;

        public event Action OnExitActivated;

        public bool IsReady => _questTracker != null && _questTracker.IsAllCoresCollected;
        public bool IsActivated => _activated;

        public string Prompt
        {
            get
            {
                if (_activated) return string.Empty;

                EnsureQuestTracker();
                int current = _questTracker != null ? _questTracker.CoreCount : 0;
                int required = _questTracker != null ? _questTracker.RequiredCoreCount : 3;

                return IsReady ? "按 E 啟動逃生傳送門" : $"能源核心不足 ({current}/{required})";
            }
        }

        private void Awake()
        {
            if (portalRenderer == null)
            {
                portalRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void OnEnable()
        {
            EnsureQuestTracker();
            if (_questTracker != null)
            {
                _questTracker.OnCoreProgressChanged += HandleCoreProgressChanged;
                _questTracker.OnAllCoresCollected += HandleAllCoresCollected;
            }
        }

        private void OnDisable()
        {
            if (_questTracker != null)
            {
                _questTracker.OnCoreProgressChanged -= HandleCoreProgressChanged;
                _questTracker.OnAllCoresCollected -= HandleAllCoresCollected;
            }
        }

        private void Start()
        {
            RefreshVisual();
        }

        public void Initialize()
        {
            _activated = false;
            if (portalRenderer == null)
            {
                portalRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            RefreshVisual();
        }

        public bool CanInteract(GameObject actor)
        {
            return !_activated;
        }

        public void Interact(GameObject actor)
        {
            if (_activated) return;

            EnsureQuestTracker();
            if (!IsReady)
            {
                int current = _questTracker != null ? _questTracker.CoreCount : 0;
                int required = _questTracker != null ? _questTracker.RequiredCoreCount : 3;
                Debug.Log($"[ExitPortal2D] 能源核心不足 ({current}/{required})，無法啟動逃生傳送門。");
                return;
            }

            _activated = true;
            Debug.Log("[ExitPortal2D] 逃生傳送門已啟動！通關成功！（Step 5 將接上結算流程）");
            OnExitActivated?.Invoke();
        }

        private void HandleCoreProgressChanged(int current, int required)
        {
            RefreshVisual();
        }

        private void HandleAllCoresCollected()
        {
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            EnsureQuestTracker();
            if (portalRenderer != null)
            {
                portalRenderer.color = IsReady ? readyColor : lockedColor;
            }
        }

        private void EnsureQuestTracker()
        {
            if (_questTracker == null)
            {
                _questTracker = FindFirstObjectByType<QuestTracker>();
            }
        }
    }
}