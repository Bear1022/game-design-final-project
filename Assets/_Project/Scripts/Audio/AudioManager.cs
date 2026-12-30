using System.Collections.Generic;
using NeonBreach.AI;
using NeonBreach.Combat;
using NeonBreach.Core;
using NeonBreach.Inventory;
using NeonBreach.LevelGen;
using NeonBreach.Player;
using NeonBreach.Upgrade;
using UnityEngine;

namespace NeonBreach.Audio
{
    /// <summary>
    /// 事件驅動音效與背景音樂管理器：所有 AudioClip 皆具 null 防護，未指定音檔時安全跳過絕不報錯。
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Header("音源元件（留空自動建立）")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;

        [Header("音量與節流")]
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;
        [SerializeField, Min(0f)] private float minShootInterval = 0.05f;
        [SerializeField, Min(0f)] private float minHitInterval = 0.04f;

        [Header("音樂與音效（可留空）")]
        [SerializeField] private AudioClip bgmClip;
        [SerializeField] private AudioClip shootSfx;
        [SerializeField] private AudioClip hitSfx;
        [SerializeField] private AudioClip enemyKillSfx;
        [SerializeField] private AudioClip pickupSfx;
        [SerializeField] private AudioClip medkitSfx;
        [SerializeField] private AudioClip gateOpenSfx;
        [SerializeField] private AudioClip upgradeSfx;
        [SerializeField] private AudioClip playerHurtSfx;
        [SerializeField] private AudioClip winSfx;
        [SerializeField] private AudioClip loseSfx;

        private PlayerAimAndShoot _aimAndShoot;
        private EnemySpawner2D _enemySpawner;
        private Inventory.Inventory _inventory;
        private PlayerConsumable2D _consumable;
        private RogueliteUpgradeManager _upgradeManager;
        private PlayerHealth _playerHealth;
        private GameFlowManager _gameFlow;
        private DungeonGenerator2D _dungeonGenerator;
        private LockedGate2D _boundGate;

        private readonly Dictionary<ItemData, int> _lastItemCounts = new Dictionary<ItemData, int>();
        private int _lastPlayerHP = -1;
        private float _lastShootSfxTime = -99f;
        private float _lastHitSfxTime = -99f;

        private void Awake()
        {
            EnsureAudioSources();
        }

        private void OnEnable()
        {
            ResolveReferences();

            if (_aimAndShoot != null) _aimAndShoot.OnFired += HandlePlayerFired;
            if (_enemySpawner != null) _enemySpawner.OnAnyEnemyDied += HandleAnyEnemyDied;
            if (_inventory != null) _inventory.OnItemChanged += HandleItemChanged;
            if (_consumable != null) _consumable.OnMedkitUsed += HandleMedkitUsed;
            if (_upgradeManager != null) _upgradeManager.OnUpgradeApplied += HandleUpgradeApplied;
            if (_playerHealth != null) _playerHealth.OnHealthChanged += HandlePlayerHealthChanged;
            if (_gameFlow != null) _gameFlow.OnStateChanged += HandleGameStateChanged;
            if (_dungeonGenerator != null) _dungeonGenerator.OnLevelGenerated += HandleLevelGenerated;

            EnemyHealth.OnAnyEnemyDamaged += HandleAnyEnemyDamaged;
        }

        private void OnDisable()
        {
            if (_aimAndShoot != null) _aimAndShoot.OnFired -= HandlePlayerFired;
            if (_enemySpawner != null) _enemySpawner.OnAnyEnemyDied -= HandleAnyEnemyDied;
            if (_inventory != null) _inventory.OnItemChanged -= HandleItemChanged;
            if (_consumable != null) _consumable.OnMedkitUsed -= HandleMedkitUsed;
            if (_upgradeManager != null) _upgradeManager.OnUpgradeApplied -= HandleUpgradeApplied;
            if (_playerHealth != null) _playerHealth.OnHealthChanged -= HandlePlayerHealthChanged;
            if (_gameFlow != null) _gameFlow.OnStateChanged -= HandleGameStateChanged;
            if (_dungeonGenerator != null) _dungeonGenerator.OnLevelGenerated -= HandleLevelGenerated;

            EnemyHealth.OnAnyEnemyDamaged -= HandleAnyEnemyDamaged;
            UnbindGate();
        }

        private void Start()
        {
            if (_playerHealth != null) _lastPlayerHP = _playerHealth.CurrentHP;
            if (_dungeonGenerator != null && _dungeonGenerator.LockedGateObject != null)
            {
                BindGate(_dungeonGenerator.LockedGateObject);
            }

            if (bgmClip != null)
            {
                PlayBgm(bgmClip);
            }
        }

        public void PlayBgm(AudioClip clip)
        {
            if (clip == null) return;
            EnsureAudioSources();

            if (bgmSource.clip == clip && bgmSource.isPlaying) return;

            bgmSource.clip = clip;
            bgmSource.volume = bgmVolume;
            bgmSource.loop = true;
            bgmSource.Play();
        }

        public void StopBgm()
        {
            if (bgmSource != null && bgmSource.isPlaying)
            {
                bgmSource.Stop();
            }
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null) return;
            EnsureAudioSources();
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
        }

        private void HandlePlayerFired()
        {
            if (Time.unscaledTime - _lastShootSfxTime < minShootInterval) return;
            _lastShootSfxTime = Time.unscaledTime;
            PlaySfx(shootSfx);
        }

        private void HandleAnyEnemyDamaged()
        {
            if (Time.unscaledTime - _lastHitSfxTime < minHitInterval) return;
            _lastHitSfxTime = Time.unscaledTime;
            PlaySfx(hitSfx);
        }

        private void HandleAnyEnemyDied(Vector3 pos, int shardCount)
        {
            PlaySfx(enemyKillSfx);
        }

        private void HandleItemChanged(ItemData item, int newCount)
        {
            if (item == null) return;

            _lastItemCounts.TryGetValue(item, out int prevCount);
            _lastItemCounts[item] = newCount;

            // 略過開局前 0.25s 系統自動發放開場補包，僅在實際拾取增加時播音效
            if (newCount > prevCount && Time.timeSinceLevelLoad > 0.25f)
            {
                PlaySfx(pickupSfx);
            }
        }

        private void HandleMedkitUsed(int healedAmount)
        {
            PlaySfx(medkitSfx);
        }

        private void HandleGateOpened()
        {
            PlaySfx(gateOpenSfx);
        }

        private void HandleUpgradeApplied(UpgradeData chosen)
        {
            PlaySfx(upgradeSfx);
        }

        private void HandlePlayerHealthChanged(int current, int max)
        {
            if (_lastPlayerHP >= 0 && current < _lastPlayerHP && Time.timeSinceLevelLoad > 0.1f)
            {
                PlaySfx(playerHurtSfx);
            }
            _lastPlayerHP = current;
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.Win)
            {
                PlaySfx(winSfx);
            }
            else if (state == GameState.GameOver)
            {
                PlaySfx(loseSfx);
            }
        }

        private void HandleLevelGenerated(GridMapData map)
        {
            if (_dungeonGenerator != null && _dungeonGenerator.LockedGateObject != null)
            {
                BindGate(_dungeonGenerator.LockedGateObject);
            }
        }

        private void BindGate(GameObject gateObj)
        {
            UnbindGate();
            if (gateObj == null) return;

            _boundGate = gateObj.GetComponent<LockedGate2D>();
            if (_boundGate != null)
            {
                _boundGate.OnGateOpened += HandleGateOpened;
            }
        }

        private void UnbindGate()
        {
            if (_boundGate != null)
            {
                _boundGate.OnGateOpened -= HandleGateOpened;
                _boundGate = null;
            }
        }

        private void EnsureAudioSources()
        {
            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
            }
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;
            bgmSource.volume = bgmVolume;

            if (sfxSource == null || sfxSource == bgmSource)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
            }
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 1f;
        }

        private void ResolveReferences()
        {
            if (_aimAndShoot == null) _aimAndShoot = FindFirstObjectByType<PlayerAimAndShoot>();
            if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner2D>();
            if (_inventory == null) _inventory = FindFirstObjectByType<Inventory.Inventory>();
            if (_consumable == null) _consumable = FindFirstObjectByType<PlayerConsumable2D>();
            if (_upgradeManager == null) _upgradeManager = FindFirstObjectByType<RogueliteUpgradeManager>();
            if (_playerHealth == null) _playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (_gameFlow == null) _gameFlow = FindFirstObjectByType<GameFlowManager>();
            if (_dungeonGenerator == null) _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
        }
    }
}