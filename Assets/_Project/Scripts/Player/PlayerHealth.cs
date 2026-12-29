using System;
using NeonBreach.Combat;
using UnityEngine;

namespace NeonBreach.Player
{
    /// <summary>
    /// 玩家生命值管理（實作 IDamageable）：支援無敵時間、治療、受擊擊退與死亡事件。
    /// </summary>
    [RequireComponent(typeof(PlayerStats))]
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("受擊設定")]
        [SerializeField, Min(0f)] private float invulnerableDuration = 0.5f;
        [SerializeField, Min(0f)] private float knockbackForce = 7.5f;
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color hurtFlashColor = new Color(1f, 0.35f, 0.35f, 1f);

        private PlayerStats _stats;
        private PlayerController2D _controller;

        private int _currentHP;
        private int _lastKnownMaxHP;
        private float _invulnerableTimer;
        private bool _isDead;
        private Color _originalColor = Color.white;
        private bool _hasOriginalColor;

        public event Action<int, int> OnHealthChanged;
        public event Action OnPlayerDied;

        public int CurrentHP => _currentHP;
        public int MaxHP => _stats != null ? _stats.MaxHP : _lastKnownMaxHP;
        public bool IsDead => _isDead;
        public bool IsInvulnerable => _invulnerableTimer > 0f;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _controller = GetComponent<PlayerController2D>();

            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (bodyRenderer != null)
            {
                _originalColor = bodyRenderer.color;
                _hasOriginalColor = true;
            }

            _lastKnownMaxHP = _stats.MaxHP;
            _currentHP = _lastKnownMaxHP;
        }

        private void OnEnable()
        {
            if (_stats != null)
            {
                _stats.OnStatsChanged += HandleStatsChanged;
            }
        }

        private void OnDisable()
        {
            if (_stats != null)
            {
                _stats.OnStatsChanged -= HandleStatsChanged;
            }
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(_currentHP, _stats.MaxHP);
        }

        private void Update()
        {
            if (_invulnerableTimer > 0f)
            {
                _invulnerableTimer -= Time.deltaTime;
                if (bodyRenderer != null && _hasOriginalColor)
                {
                    bool flash = Mathf.FloorToInt(_invulnerableTimer * 18f) % 2 == 0;
                    bodyRenderer.color = flash ? hurtFlashColor : _originalColor;
                }

                if (_invulnerableTimer <= 0f && bodyRenderer != null && _hasOriginalColor)
                {
                    bodyRenderer.color = _originalColor;
                }
            }
        }

        public void TakeDamage(int amount, Vector2 knockbackDir)
        {
            if (_isDead || _invulnerableTimer > 0f || amount <= 0) return;

            _currentHP = Mathf.Max(0, _currentHP - amount);
            _invulnerableTimer = invulnerableDuration;

            if (_controller != null && knockbackDir.sqrMagnitude > 0.0001f)
            {
                _controller.ApplyKnockback(knockbackDir, knockbackForce);
            }

            OnHealthChanged?.Invoke(_currentHP, _stats.MaxHP);

            if (_currentHP == 0)
            {
                _isDead = true;
                if (bodyRenderer != null && _hasOriginalColor)
                {
                    bodyRenderer.color = new Color(_originalColor.r, _originalColor.g, _originalColor.b, 0.35f);
                }
                OnPlayerDied?.Invoke();
            }
        }

        public void Heal(int amount)
        {
            if (_isDead || amount <= 0) return;

            int newHP = Mathf.Min(_stats.MaxHP, _currentHP + amount);
            if (newHP == _currentHP) return;

            _currentHP = newHP;
            OnHealthChanged?.Invoke(_currentHP, _stats.MaxHP);
        }

        public void ResetHealth()
        {
            _isDead = false;
            _invulnerableTimer = 0f;
            _lastKnownMaxHP = _stats.MaxHP;
            _currentHP = _lastKnownMaxHP;

            if (bodyRenderer != null && _hasOriginalColor)
            {
                bodyRenderer.color = _originalColor;
            }

            OnHealthChanged?.Invoke(_currentHP, _stats.MaxHP);
        }

        private void HandleStatsChanged()
        {
            int newMax = _stats.MaxHP;
            int delta = newMax - _lastKnownMaxHP;

            if (delta > 0 && !_isDead)
            {
                _currentHP += delta;
            }

            _currentHP = Mathf.Clamp(_currentHP, 0, newMax);
            _lastKnownMaxHP = newMax;

            OnHealthChanged?.Invoke(_currentHP, newMax);
        }
    }
}