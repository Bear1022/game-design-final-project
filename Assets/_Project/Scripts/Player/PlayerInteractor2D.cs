using System;
using NeonBreach.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.Player
{
    /// <summary>
    /// 互動偵測器：以 OverlapCircleAll 找出 Interactable 圖層最近且可互動的 IInteractable。
    /// </summary>
    public class PlayerInteractor2D : MonoBehaviour
    {
        private const string InteractableLayerName = "Interactable";

        [Header("偵測設定")]
        [SerializeField, Min(0.2f)] private float interactRadius = 1.6f;
        [SerializeField] private LayerMask interactableLayerMask;

        public event Action<string> OnPromptChanged;

        public IInteractable CurrentInteractable { get; private set; }
        public string CurrentPrompt { get; private set; } = string.Empty;

        private void Awake()
        {
            if (interactableLayerMask.value == 0)
            {
                int layer = LayerMask.NameToLayer(InteractableLayerName);
                if (layer >= 0)
                {
                    interactableLayerMask = 1 << layer;
                }
            }
        }

        private void Update()
        {
            RefreshClosestInteractable();
        }

        /// <summary>
        /// 由 PlayerInput (Behavior = Send Messages) 自動呼叫。
        /// </summary>
        public void OnInteract(InputValue value)
        {
            if (!value.isPressed || Time.timeScale <= 0f) return;

            RefreshClosestInteractable();
            if (CurrentInteractable != null && CurrentInteractable.CanInteract(gameObject))
            {
                CurrentInteractable.Interact(gameObject);
                RefreshClosestInteractable();
            }
        }

        private void RefreshClosestInteractable()
        {
            IInteractable best = null;
            float bestDistSqr = float.MaxValue;

            if (interactableLayerMask.value != 0)
            {
                Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, interactRadius, interactableLayerMask);
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider2D col = hits[i];
                    if (col == null) continue;

                    IInteractable candidate = col.GetComponent<IInteractable>();
                    if (candidate == null)
                    {
                        candidate = col.GetComponentInParent<IInteractable>();
                    }

                    if (candidate == null || !candidate.CanInteract(gameObject)) continue;

                    float distSqr = ((Vector2)col.transform.position - (Vector2)transform.position).sqrMagnitude;
                    if (distSqr < bestDistSqr)
                    {
                        bestDistSqr = distSqr;
                        best = candidate;
                    }
                }
            }

            CurrentInteractable = best;
            string newPrompt = best != null ? best.Prompt : string.Empty;

            if (!string.Equals(CurrentPrompt, newPrompt, StringComparison.Ordinal))
            {
                CurrentPrompt = newPrompt;
                OnPromptChanged?.Invoke(CurrentPrompt);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.82f, 0.4f, 0.65f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}