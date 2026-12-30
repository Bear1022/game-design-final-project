using NeonBreach.Combat;
using NeonBreach.Player;
using UnityEngine;

namespace NeonBreach.AI
{
    /// <summary>
    /// 蜂群小怪 AI：Steering + Flocking (Separation 1/d? / Alignment / Cohesion) + Seek/Flee + 射線避牆。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(EnemyHealth))]
    public class EnemySwarmAgent : MonoBehaviour
    {
        private const string BoidLayerName = "Boid";
        private const string ObstacleLayerName = "Obstacle";
        private const string InteractableLayerName = "Interactable";

        [Header("數值與近戰攻擊")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 4.5f;
        [SerializeField, Min(1)] private int damage = 12;
        [SerializeField, Min(0.3f)] private float meleeRange = 0.9f;
        [SerializeField, Min(0.1f)] private float attackCooldown = 0.9f;
        [SerializeField, Min(0.1f)] private float fleeDuration = 0.65f;
        [SerializeField] private Color bodyColor = new Color(1.00f, 0.239f, 0.506f, 1f); // #FF3D81

        [Header("警戒與遊蕩")]
        [SerializeField, Min(1f)] private float aggroRange = 8.5f;
        [SerializeField, Min(1f)] private float deaggroRange = 12.0f;
        [SerializeField, Min(0.5f)] private float anchorRoamRadius = 2.4f;

        [Header("Flocking 權重")]
        [SerializeField, Min(0.5f)] private float neighborRadius = 2.6f;
        [SerializeField, Min(0f)] private float separationWeight = 2.4f;
        [SerializeField, Min(0f)] private float alignmentWeight = 1.0f;
        [SerializeField, Min(0f)] private float cohesionWeight = 0.95f;
        [SerializeField, Min(0f)] private float seekWeight = 1.9f;
        [SerializeField, Min(0f)] private float fleeWeight = 2.5f;
        [SerializeField, Min(0f)] private float anchorWeight = 1.2f;
        [SerializeField, Min(0f)] private float obstacleAvoidWeight = 3.2f;
        [SerializeField, Min(0.2f)] private float obstacleProbeDist = 1.15f;
        [SerializeField, Min(1f)] private float steeringSmooth = 7.5f;

        [Header("圖層設定")]
        [SerializeField] private LayerMask boidLayerMask;
        [SerializeField] private LayerMask obstacleLayerMask;

        private Rigidbody2D _rb;
        private EnemyHealth _health;
        private Transform _player;
        private PlayerHealth _playerHealth;
        private IDamageable _playerDamageable;

        private readonly RaycastHit2D[] _rayBuffer = new RaycastHit2D[4];
        private ContactFilter2D _solidObstacleFilter;

        private Vector2 _spawnAnchor;
        private Vector2 _currentHeading = Vector2.right;
        private bool _isAggro;
        private float _fleeTimer;
        private float _nextAttackTime;
        private float _flankSign = 1f;
        private float _wanderPhase;
        private float _lostSightTimer;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _health = GetComponent<EnemyHealth>();

            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;

            _health.SetBaseColor(bodyColor);

            int boidLayer = LayerMask.NameToLayer(BoidLayerName);
            int obsLayer = LayerMask.NameToLayer(ObstacleLayerName);
            int interLayer = LayerMask.NameToLayer(InteractableLayerName);

            if (boidLayerMask.value == 0 && boidLayer >= 0)
            {
                boidLayerMask = 1 << boidLayer;
            }

            if (obstacleLayerMask.value == 0 && obsLayer >= 0)
            {
                obstacleLayerMask = 1 << obsLayer;
            }

            LayerMask solidMask = obstacleLayerMask;
            if (interLayer >= 0)
            {
                solidMask |= 1 << interLayer;
            }

            _solidObstacleFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = solidMask
            };

            _spawnAnchor = transform.position;
            _wanderPhase = UnityEngine.Random.Range(0f, 25.5f);
            _flankSign = (UnityEngine.Random.value < 0.5f) ? 1f : -1f;
        }

        private void Start()
        {
            EnsurePlayerRef();
        }

        public void Initialize(Vector3 spawnAnchor, Transform playerTarget = null)
        {
            _spawnAnchor = spawnAnchor;
            if (playerTarget != null)
            {
                _player = playerTarget;
                _playerHealth = _player.GetComponent<PlayerHealth>();
                _playerDamageable = _player.GetComponent<IDamageable>();
            }
        }

        private void FixedUpdate()
        {
            if (_health.IsDead)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            if (_health.IsKnockedBack)
            {
                _rb.linearVelocity = _health.KnockbackVelocity;
                return;
            }

            EnsurePlayerRef();
            UpdateAggroState();

            if (_fleeTimer > 0f)
            {
                _fleeTimer -= Time.fixedDeltaTime;
            }

            Vector2 pos = _rb.position;

            // 1. Flocking 三規則：Separation (1/d?) + Alignment + Cohesion
            ComputeFlocking(pos, out Vector2 separation, out Vector2 alignment, out Vector2 cohesion);

            // 2. 目標導向：Seek / Flee / 繞錨點群聚遊蕩
            Vector2 goalSteering = ComputeGoalSteering(pos);

            // 3. 簡易 3 射線避牆（Obstacle + 未開實體門）
            Vector2 avoidance = ComputeObstacleAvoidance(pos);

            Vector2 combined =
                separation * separationWeight +
                alignment * alignmentWeight +
                cohesion * cohesionWeight +
                goalSteering +
                avoidance * obstacleAvoidWeight;

            if (combined.sqrMagnitude < 0.0001f)
            {
                combined = _currentHeading;
            }

            Vector2 desiredVelocity = combined.normalized * moveSpeed;
            Vector2 nextVelocity = Vector2.Lerp(_rb.linearVelocity, desiredVelocity, steeringSmooth * Time.fixedDeltaTime);
            _rb.linearVelocity = nextVelocity;

            if (nextVelocity.sqrMagnitude > 0.01f)
            {
                _currentHeading = nextVelocity.normalized;
            }

            // 4. 近戰判定與短暫拉開（Flee）
            TryMeleeAttack(pos);
        }

        private void ComputeFlocking(Vector2 pos, out Vector2 separation, out Vector2 alignment, out Vector2 cohesion)
        {
            separation = Vector2.zero;
            alignment = Vector2.zero;
            cohesion = Vector2.zero;

            if (boidLayerMask.value == 0) return;

            Collider2D[] neighbors = Physics2D.OverlapCircleAll(pos, neighborRadius, boidLayerMask);
            int neighborCount = 0;
            Vector2 centerSum = Vector2.zero;
            Vector2 velocitySum = Vector2.zero;

            for (int i = 0; i < neighbors.Length; i++)
            {
                Collider2D col = neighbors[i];
                if (col == null || col.gameObject == gameObject) continue;
                if (col.attachedRigidbody == _rb) continue;

                Vector2 nPos = col.attachedRigidbody != null
                    ? col.attachedRigidbody.position
                    : (Vector2)col.transform.position;

                Vector2 diff = pos - nPos;
                float d2 = Mathf.Max(diff.sqrMagnitude, 0.01f); // 1/d? 防除零

                Vector2 pushDir = diff.sqrMagnitude > 0.0001f ? diff.normalized : Vector2.right;
                separation += pushDir / d2;

                if (col.attachedRigidbody != null)
                {
                    velocitySum += col.attachedRigidbody.linearVelocity;
                }

                centerSum += nPos;
                neighborCount++;
            }

            if (neighborCount > 0)
            {
                // 保留 1/d? 強度比例並做上限防爆
                separation = Vector2.ClampMagnitude(separation / neighborCount, 3.0f);

                Vector2 avgVel = velocitySum / neighborCount;
                if (avgVel.sqrMagnitude > 0.001f)
                {
                    alignment = avgVel.normalized;
                }

                Vector2 centerOfMass = centerSum / neighborCount;
                Vector2 toCenter = centerOfMass - pos;
                if (toCenter.sqrMagnitude > 0.01f)
                {
                    cohesion = toCenter.normalized;
                }
            }
        }

        private Vector2 ComputeGoalSteering(Vector2 pos)
        {
            if (_isAggro && _player != null && (_playerHealth == null || !_playerHealth.IsDead))
            {
                Vector2 toPlayer = (Vector2)_player.position - pos;
                Vector2 dirToPlayer = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : _currentHeading;

                if (_fleeTimer > 0f)
                {
                    // 命中後短暫後撤並微幅側移包夾
                    Vector2 tangent = new Vector2(-dirToPlayer.y, dirToPlayer.x) * _flankSign;
                    return (-dirToPlayer + tangent * 0.6f).normalized * fleeWeight;
                }

                return dirToPlayer * seekWeight;
            }

            // 未進入警戒時繞出生錨點群聚遊蕩
            _wanderPhase += Time.fixedDeltaTime * 1.1f;
            Vector2 roamTarget = _spawnAnchor + new Vector2(Mathf.Cos(_wanderPhase), Mathf.Sin(_wanderPhase)) * (anchorRoamRadius * 0.7f);
            Vector2 toTarget = roamTarget - pos;
            float distFromAnchor = Vector2.Distance(pos, _spawnAnchor);

            if (distFromAnchor > anchorRoamRadius)
            {
                return (_spawnAnchor - pos).normalized * (anchorWeight * 1.5f);
            }

            return (toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : _currentHeading) * anchorWeight;
        }

        private Vector2 ComputeObstacleAvoidance(Vector2 pos)
        {
            Vector2 forward = _currentHeading.sqrMagnitude > 0.001f ? _currentHeading : Vector2.right;
            Vector2 avoid = Vector2.zero;

            float[] angles = { 0f, 35f, -35f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector2 rayDir = (Vector2)(Quaternion.Euler(0f, 0f, angles[i]) * forward);
                int hitCount = Physics2D.Raycast(pos, rayDir, _solidObstacleFilter, _rayBuffer, obstacleProbeDist);
                if (hitCount > 0 && _rayBuffer[0].collider != null)
                {
                    float weight = 1f - (_rayBuffer[0].distance / obstacleProbeDist);
                    avoid += _rayBuffer[0].normal * Mathf.Clamp01(weight + 0.25f);
                }
            }

            return avoid;
        }

        private void UpdateAggroState()
        {
            if (_player == null || (_playerHealth != null && _playerHealth.IsDead))
            {
                _isAggro = false;
                return;
            }

            Vector2 pos = _rb.position;
            Vector2 delta = (Vector2)_player.position - pos;
            float dist = delta.magnitude;

            bool hasLOS = dist < 0.05f ||
                          Physics2D.Raycast(pos, delta / dist, _solidObstacleFilter, _rayBuffer, dist) == 0;

            if (!_isAggro)
            {
                if (dist <= aggroRange && hasLOS)
                {
                    _isAggro = true;
                    _lostSightTimer = 0f;
                }
            }
            else
            {
                if (hasLOS)
                {
                    _lostSightTimer = 0f;
                }
                else
                {
                    _lostSightTimer += Time.fixedDeltaTime;
                }

                if (dist > deaggroRange || _lostSightTimer >= 3.0f)
                {
                    _isAggro = false;
                }
            }
        }

        private void TryMeleeAttack(Vector2 pos)
        {
            if (!_isAggro || _player == null || _playerDamageable == null) return;
            if (_playerHealth != null && _playerHealth.IsDead) return;
            if (Time.time < _nextAttackTime) return;

            Vector2 toPlayer = (Vector2)_player.position - pos;
            if (toPlayer.magnitude <= meleeRange)
            {
                Vector2 knockDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : _currentHeading;
                _playerDamageable.TakeDamage(damage, knockDir);
                _nextAttackTime = Time.time + attackCooldown;
                _fleeTimer = fleeDuration;
                _flankSign = -_flankSign;
            }
        }

        private void EnsurePlayerRef()
        {
            if (_player != null) return;
            PlayerController2D pc = FindFirstObjectByType<PlayerController2D>();
            if (pc != null)
            {
                _player = pc.transform;
                _playerHealth = pc.GetComponent<PlayerHealth>();
                _playerDamageable = pc.GetComponent<IDamageable>();
            }
        }
    }
}