using UnityEngine;

namespace NeonBreach.LevelGen
{
    /// <summary>
    /// 隔離門邏輯與動畫橋接器：訂閱 LockedGate2D.OnGateOpened，觸發 Animator 的 "IsOpen" 布林參數。
    /// </summary>
    [RequireComponent(typeof(LockedGate2D))]
    public class GateAnimatorBridge : MonoBehaviour
    {
        private static readonly int IsOpenHash = Animator.StringToHash("IsOpen");

        [SerializeField] private LockedGate2D lockedGate;
        [SerializeField] private Animator animator;

        private void Awake()
        {
            if (lockedGate == null)
            {
                lockedGate = GetComponent<LockedGate2D>();
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        private void OnEnable()
        {
            if (lockedGate == null) lockedGate = GetComponent<LockedGate2D>();
            if (lockedGate != null)
            {
                lockedGate.OnGateOpened += HandleGateOpened;
            }
        }

        private void OnDisable()
        {
            if (lockedGate != null)
            {
                lockedGate.OnGateOpened -= HandleGateOpened;
            }
        }

        private void Start()
        {
            if (lockedGate != null && lockedGate.IsOpen)
            {
                SetAnimatorOpen(true);
            }
        }

        private void HandleGateOpened()
        {
            SetAnimatorOpen(true);
        }

        private void SetAnimatorOpen(bool isOpen)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            animator.SetBool(IsOpenHash, isOpen);
        }
    }
}