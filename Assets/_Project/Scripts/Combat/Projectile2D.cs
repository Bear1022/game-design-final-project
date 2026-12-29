using System.Collections.Generic;
using UnityEngine;

namespace NeonBreach.Combat
{
    /// <summary>
    /// 2D 彈道投射物：支援穿透（HashSet 防重複命中）、障礙物法線跳彈與存活時間自動銷毀。
    /// 建議使用 Trigger Collider2D，牆壁法線改以 ContactFilter2D CircleCast 偵測，避免穿透敵人時產生物理阻擋。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class Projectile2D : MonoBehaviour
    {
        private const string ObstacleLayerName = "Obstacle";

        [Header("碰撞與壽命")]
        [SerializeField] private LayerMask obstacleLayerMask;
        [SerializeField, Min(0.1f)] private float lifeTime = 3.0f;
        [SerializeField, Min(0.01f)] private float bounceProbeRadius = 0.12f;
        [SerializeField, Min(0.005f)] private float bounceSkinOffset = 0.02f;

        private Rigidbody2D _rb;
        private Collider2D _collider;
        private readonly HashSet<Collider2D> _hitTargets = new HashSet<Collider2D>();
        private readonly RaycastHit2D[] _hitBuffer = new RaycastHit2D[4];
        private ContactFilter2D _obstacleFilter;

        private int _damage;
        private float _speed;
        private int _pierceRemaining;
        private int _bounceRemaining;
        private Vector2 _direction = Vector2.right;
        private GameObject _owner;
        private float _spawnTime;
        private bool _initialized;
        private bool _isDestroyed;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();

            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _collider.isTrigger = true;

            if (_collider is CircleCollider2D circle)
            {
                float maxScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
                bounceProbeRadius = Mathf.Max(0.02f, circle.radius * maxScale);
            }

            if (obstacleLayerMask.value == 0)
            {
                int obsLayer = LayerMask.NameToLayer(ObstacleLayerName);
                if (obsLayer >= 0)
                {
                    obstacleLayerMask = 1 << obsLayer;
                }
            }

            _obstacleFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = obstacleLayerMask
            };
        }

        /// <summary>
        /// 初始化子彈參數並啟動飛行。
        /// </summary>
        public void Initialize(
            int damage,
            float speed,
            int pierceCount,
            int bounceCount,
            Vector2 direction,
            GameObject owner = null)
        {
            _damage = Mathf.Max(0, damage);
            _speed = Mathf.Max(0.1f, speed);
            _pierceRemaining = Mathf.Max(0, pierceCount);
            _bounceRemaining = Mathf.Max(0, bounceCount);
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _owner = owner;
            _spawnTime = Time.time;
            _hitTargets.Clear();
            _initialized = true;
            _isDestroyed = false;

            ApplyVelocityAndRotation();
        }

        private void Update()
        {
            if (!_initialized || _isDestroyed) return;

            if (Time.time - _spawnTime >= lifeTime)
            {
                Despawn();
            }
        }

        private void FixedUpdate()
        {
            if (!_initialized || _isDestroyed) return;

            if (obstacleLayerMask.value == 0) return;

            float probeDist = _speed * Time.fixedDeltaTime + bounceProbeRadius * 0.5f;
            int hitCount = Physics2D.CircleCast(
                _rb.position,
                bounceProbeRadius,
                _direction,
                _obstacleFilter,
                _hitBuffer,
                probeDist);

            if (hitCount > 0)
            {
                // 取最近的有效撞牆結果
                int closestIdx = -1;
                float minDist = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit2D candidate = _hitBuffer[i];
                    if (candidate.collider == null || candidate.collider == _collider) continue;
                    if (candidate.distance < minDist)
                    {
                        minDist = candidate.distance;
                        closestIdx = i;
                    }
                }

                if (closestIdx >= 0)
                {
                    HandleObstacleHit(_hitBuffer[closestIdx]);
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_initialized || _isDestroyed || other == null) return;

            // 忽略發射者自身
            if (_owner != null && (other.gameObject == _owner || other.transform.IsChildOf(_owner.transform)))
            {
                return;
            }

            // 若剛生成即重疊到障礙物，以反向射線補抓法線
            if (IsInLayerMask(other.gameObject.layer, obstacleLayerMask))
            {
                RaycastHit2D hit = Physics2D.Raycast(
                    (Vector2)transform.position - _direction * (bounceProbeRadius + 0.1f),
                    _direction,
                    bounceProbeRadius + 0.25f,
                    obstacleLayerMask);

                if (hit.collider != null)
                {
                    HandleObstacleHit(hit);
                }
                else
                {
                    Vector2 closest = other.ClosestPoint(transform.position);
                    Vector2 fallbackNormal = ((Vector2)transform.position - closest);
                    if (fallbackNormal.sqrMagnitude < 0.0001f) fallbackNormal = -_direction;
                    ReflectOrDespawn(closest, fallbackNormal.normalized);
                }
                return;
            }

            // 命中可受傷目標（支援子物件 Collider）
            IDamageable damageable = other.GetComponent<IDamageable>();
            if (damageable == null)
            {
                damageable = other.GetComponentInParent<IDamageable>();
            }

            if (damageable == null) return;

            if (!_hitTargets.Add(other))
            {
                return;
            }

            damageable.TakeDamage(_damage, _direction);

            if (_pierceRemaining > 0)
            {
                _pierceRemaining--;
            }
            else
            {
                Despawn();
            }
        }

        private void HandleObstacleHit(RaycastHit2D hit)
        {
            ReflectOrDespawn(hit.point, hit.normal);
        }

        private void ReflectOrDespawn(Vector2 hitPoint, Vector2 normal)
        {
            if (_bounceRemaining > 0)
            {
                _bounceRemaining--;
                _direction = Vector2.Reflect(_direction, normal).normalized;
                _rb.position = hitPoint + normal * (bounceProbeRadius + bounceSkinOffset);
                ApplyVelocityAndRotation();
            }
            else
            {
                Despawn();
            }
        }

        private void ApplyVelocityAndRotation()
        {
            _rb.linearVelocity = _direction * _speed;
            float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static bool IsInLayerMask(int layer, LayerMask mask)
        {
            return (mask.value & (1 << layer)) != 0;
        }

        private void Despawn()
        {
            if (_isDestroyed) return;
            _isDestroyed = true;
            _rb.linearVelocity = Vector2.zero;
            Destroy(gameObject);
        }
    }
}