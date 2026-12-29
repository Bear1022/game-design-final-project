using UnityEngine;

namespace NeonBreach.Combat
{
    /// <summary>
    /// 可承受傷害與擊退的對象介面。
    /// </summary>
    public interface IDamageable
    {
        void TakeDamage(int amount, Vector2 knockbackDir);
    }
}