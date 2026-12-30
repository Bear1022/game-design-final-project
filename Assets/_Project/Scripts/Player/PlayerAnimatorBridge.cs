using UnityEngine;

namespace NeonBreach.Player
{
    /// <summary>
    /// 玩家邏輯與動畫橋接器：讀取 Rigidbody2D.linearVelocity.magnitude 驅動 Animator 的 "Speed" 浮點參數。
    /// </summary>
    public class PlayerAnimatorBridge : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [SerializeField] private Rigidbody2D targetRigidbody;
        [SerializeField] private Animator animator;

        private void Awake()
        {
            if (targetRigidbody == null)
            {
                targetRigidbody = GetComponent<Rigidbody2D>();
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        private void Update()
        {
            if (animator == null || animator.runtimeAnimatorController == null || targetRigidbody == null)
            {
                return;
            }

            float speed = targetRigidbody.linearVelocity.magnitude;
            animator.SetFloat(SpeedHash, speed);
        }
    }
}