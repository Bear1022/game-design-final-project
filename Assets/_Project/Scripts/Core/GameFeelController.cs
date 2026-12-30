using NeonBreach.AI;
using NeonBreach.Player;
using UnityEngine;

namespace NeonBreach.Core
{
    /// <summary>
    /// 事件驅動打擊感控制器：訂閱射擊、受傷與敵人擊殺事件，觸發無漂移鏡頭震動與雙色霓虹爆破粒子。
    /// </summary>
    public class GameFeelController : MonoBehaviour
    {
        [Header("場景參考（留空自動尋找）")]
        [SerializeField] private CameraFollow2D cameraFollow;

        [Header("鏡頭震動參數（已適配廣視野地牢）")]
        [SerializeField, Min(0f)] private float shootShakeIntensity = 0.14f;
        [SerializeField, Min(0f)] private float shootShakeDuration = 0.07f;
        [SerializeField, Min(0f)] private float hurtShakeIntensity = 0.55f;
        [SerializeField, Min(0f)] private float hurtShakeDuration = 0.25f;
        [SerializeField, Min(0f)] private float killShakeIntensity = 0.35f;
        [SerializeField, Min(0f)] private float killShakeDuration = 0.18f;

        [Header("敵人擊殺霓虹爆破（DeathBurstVFX）")]
        [SerializeField] private GameObject deathVfxPrefab;
        [SerializeField] private Color sentryBurstColor = new Color(1.000f, 0.420f, 0.000f, 1f); // #FF6B00
        [SerializeField] private Color swarmBurstColor = new Color(1.000f, 0.239f, 0.506f, 1f);  // #FF3D81
        [SerializeField, Min(0.2f)] private float vfxFallbackDestroyDelay = 2.0f;

        private PlayerAimAndShoot _aimAndShoot;
        private PlayerHealth _playerHealth;
        private EnemySpawner2D _enemySpawner;
        private int _lastPlayerHP = -1;

        private void OnEnable()
        {
            ResolveReferences();

            if (_aimAndShoot != null) _aimAndShoot.OnFired += HandlePlayerFired;
            if (_playerHealth != null) _playerHealth.OnHealthChanged += HandlePlayerHealthChanged;
            if (_enemySpawner != null) _enemySpawner.OnAnyEnemyDied += HandleAnyEnemyDied;
        }

        private void OnDisable()
        {
            if (_aimAndShoot != null) _aimAndShoot.OnFired -= HandlePlayerFired;
            if (_playerHealth != null) _playerHealth.OnHealthChanged -= HandlePlayerHealthChanged;
            if (_enemySpawner != null) _enemySpawner.OnAnyEnemyDied -= HandleAnyEnemyDied;
        }

        private void Start()
        {
            ResolveReferences();
            if (_playerHealth != null)
            {
                _lastPlayerHP = _playerHealth.CurrentHP;
            }
        }

        private void HandlePlayerFired()
        {
            if (cameraFollow == null) cameraFollow = FindFirstObjectByType<CameraFollow2D>();
            cameraFollow?.AddShake(shootShakeIntensity, shootShakeDuration);
        }

        private void HandlePlayerHealthChanged(int current, int max)
        {
            if (_lastPlayerHP >= 0 && current < _lastPlayerHP && Time.timeSinceLevelLoad > 0.1f)
            {
                if (cameraFollow == null) cameraFollow = FindFirstObjectByType<CameraFollow2D>();
                cameraFollow?.AddShake(hurtShakeIntensity, hurtShakeDuration);
            }

            _lastPlayerHP = current;
        }

        private void HandleAnyEnemyDied(Vector3 deathPos, int shardCount)
        {
            if (cameraFollow == null) cameraFollow = FindFirstObjectByType<CameraFollow2D>();
            cameraFollow?.AddShake(killShakeIntensity, killShakeDuration);

            if (deathVfxPrefab != null)
            {
                GameObject vfx = Instantiate(deathVfxPrefab, deathPos, Quaternion.identity);

                ParticleSystem ps = vfx.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    // 先清空 PlayOnAwake 提前噴出的初始粒子，套完雙色後再重新爆破
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main;
                    main.startColor = shardCount >= 5 ? sentryBurstColor : swarmBurstColor;
                    ps.Play();
                }

                Destroy(vfx, vfxFallbackDestroyDelay);
            }
        }

        private void ResolveReferences()
        {
            if (cameraFollow == null) cameraFollow = FindFirstObjectByType<CameraFollow2D>();
            if (_aimAndShoot == null) _aimAndShoot = FindFirstObjectByType<PlayerAimAndShoot>();
            if (_playerHealth == null) _playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner2D>();
        }
    }
}