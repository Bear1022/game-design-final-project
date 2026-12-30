using System;
using UnityEngine;

namespace NeonBreach.Combat
{
    /// <summary>
    /// 敵人生命值與受擊回饋（實作 IDamageable）：支援閃白、短暫擊退鎖定與死亡碎片掉落事件。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyHealth : MonoBehaviour, IDamageable
    {
        [Header("生命與掉落")]
        [SerializeField, Min(1)] private int maxHP = 100;
        [SerializeField, Min(0)] private int shardDropCount = 2;

        [Header("受擊回饋")]
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Color hurtFlashColor = Color.white;
        [SerializeField, Min(0.02f)] private float hurtFlashDuration = 0.1f;
        [SerializeField, Min(0f)] private float knockbackForce = 6.5f;
        [SerializeField, Min(0f)] private float knockbackDuration = 0.12f;

        private Rigidbody2D _rb;
        private int _currentHP;
        private bool _isDead;
        private float _flashTimer;
        private float _knockbackTimer;
        private Vector2 _knockbackVelocity;
        private Color _baseColor = Color.white;
        private bool _hasBaseColor;

        public event Action<int, int> OnHealthChanged;
        public event Action<EnemyHealth, Vector3, int> OnEnemyDied;

        public int CurrentHP => _currentHP;
        public int MaxHP => maxHP;
        public int ShardDropCount => shardDropCount;
        public bool IsDead => _isDead;
        public bool IsFlashing => _flashTimer > 0f;
        public bool IsKnockedBack => _knockbackTimer > 0f;
        public Vector2 KnockbackVelocity => _knockbackVelocity;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (bodyRenderer != null)
            {
                _baseColor = bodyRenderer.color;
                _hasBaseColor = true;
            }

            _currentHP = maxHP;
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(_currentHP, maxHP);
        }

        private void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f && bodyRenderer != null && _hasBaseColor)
                {
                    bodyRenderer.color = _baseColor;
                }
            }
        }

        private void FixedUpdate()
        {
            if (_knockbackTimer > 0f)
            {
                _knockbackTimer -= Time.fixedDeltaTime;
                _knockbackVelocity = Vector2.Lerp(_knockbackVelocity, Vector2.zero, Time.fixedDeltaTime * 12f);
                if (_knockbackTimer <= 0f)
                {
                    _knockbackVelocity = Vector2.zero;
                }
            }
        }

        /// <summary>
        /// 更新敵人目前常駐色（如哨兵切換 FSM 狀態色），避免受擊閃白結束後被舊色覆寫。
        /// </summary>
        public void SetBaseColor(Color color)
        {
            _baseColor = color;
            _hasBaseColor = true;
            if (!IsFlashing && bodyRenderer != null)
            {
                bodyRenderer.color = _baseColor;
            }
        }

        public void TakeDamage(int amount, Vector2 knockbackDir)
        {
            if (_isDead || amount <= 0) return;

            _currentHP = Mathf.Max(0, _currentHP - amount);

            if (bodyRenderer != null)
            {
                _flashTimer = hurtFlashDuration;
                bodyRenderer.color = hurtFlashColor;
            }

            if (knockbackDuration > 0f && knockbackForce > 0f && knockbackDir.sqrMagnitude > 0.0001f)
            {
                _knockbackTimer = knockbackDuration;
                _knockbackVelocity = knockbackDir.normalized * knockbackForce;
                if (_rb != null)
                {
                    _rb.linearVelocity = _knockbackVelocity;
                }
            }

            OnHealthChanged?.Invoke(_currentHP, maxHP);

            if (_currentHP == 0)
            {
                _isDead = true;
                OnEnemyDied?.Invoke(this, transform.position, shardDropCount);
                Destroy(gameObject);
            }
        }
    }
}