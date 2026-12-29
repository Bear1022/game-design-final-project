using System;
using UnityEngine;

namespace NeonBreach.Player
{
    /// <summary>
    /// 玩家 7 項核心數值：基底值 + 局外永久加成 + 局內肉鴿強化疊加。
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [Header("企劃基準數值（可直接於 Inspector 調整測試）")]
        [SerializeField, Min(1)] private int baseMaxHP = 100;
        [SerializeField, Min(1)] private int baseDamage = 20;
        [SerializeField, Min(0.5f)] private float baseMoveSpeed = 6.0f;
        [SerializeField, Min(0.1f)] private float baseFireRate = 4.0f;
        [SerializeField, Min(1)] private int baseProjectileCount = 1;
        [SerializeField, Min(0)] private int basePierceCount = 0;
        [SerializeField, Min(0)] private int baseBounceCount = 0;

        // 局外加成
        private int _metaMaxHP;
        private int _metaDamage;
        private float _metaMoveSpeed;
        private float _metaFireRate;
        private int _metaProjectileCount;
        private int _metaPierceCount;
        private int _metaBounceCount;

        // 局內肉鴿強化加成
        private int _runMaxHP;
        private int _runDamage;
        private float _runMoveSpeed;
        private float _runFireRate;
        private int _runProjectileCount;
        private int _runPierceCount;
        private int _runBounceCount;

        public event Action OnStatsChanged;

        public int MaxHP => Mathf.Max(1, baseMaxHP + _metaMaxHP + _runMaxHP);
        public int Damage => Mathf.Max(1, baseDamage + _metaDamage + _runDamage);
        public float MoveSpeed => Mathf.Max(0.5f, baseMoveSpeed + _metaMoveSpeed + _runMoveSpeed);
        public float FireRate => Mathf.Max(0.1f, baseFireRate + _metaFireRate + _runFireRate);
        public int ProjectileCount => Mathf.Max(1, baseProjectileCount + _metaProjectileCount + _runProjectileCount);
        public int PierceCount => Mathf.Max(0, basePierceCount + _metaPierceCount + _runPierceCount);
        public int BounceCount => Mathf.Max(0, baseBounceCount + _metaBounceCount + _runBounceCount);

        /// <summary>
        /// 套用局外永久強化加成（覆寫式更新，避免重複累加）。
        /// </summary>
        public void ApplyMetaBonus(
            int maxHPBonus = 0,
            int damageBonus = 0,
            float moveSpeedBonus = 0f,
            float fireRateBonus = 0f,
            int projectileCountBonus = 0,
            int pierceBonus = 0,
            int bounceBonus = 0)
        {
            _metaMaxHP = maxHPBonus;
            _metaDamage = damageBonus;
            _metaMoveSpeed = moveSpeedBonus;
            _metaFireRate = fireRateBonus;
            _metaProjectileCount = projectileCountBonus;
            _metaPierceCount = pierceBonus;
            _metaBounceCount = bounceBonus;

            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// 疊加局內三選一強化加成（加法疊加）。
        /// </summary>
        public void AddUpgrade(
            int maxHPDelta = 0,
            int damageDelta = 0,
            float moveSpeedDelta = 0f,
            float fireRateDelta = 0f,
            int projectileCountDelta = 0,
            int pierceDelta = 0,
            int bounceDelta = 0)
        {
            _runMaxHP += maxHPDelta;
            _runDamage += damageDelta;
            _runMoveSpeed += moveSpeedDelta;
            _runFireRate += fireRateDelta;
            _runProjectileCount += projectileCountDelta;
            _runPierceCount += pierceDelta;
            _runBounceCount += bounceDelta;

            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// 重置局內強化（新局開始用）。
        /// </summary>
        public void ResetRunUpgrades()
        {
            _runMaxHP = 0;
            _runDamage = 0;
            _runMoveSpeed = 0f;
            _runFireRate = 0f;
            _runProjectileCount = 0;
            _runPierceCount = 0;
            _runBounceCount = 0;

            OnStatsChanged?.Invoke();
        }

        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                OnStatsChanged?.Invoke();
            }
        }
    }
}