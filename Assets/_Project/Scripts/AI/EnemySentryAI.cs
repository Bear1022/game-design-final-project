using System.Collections.Generic;
using NeonBreach.Combat;
using NeonBreach.LevelGen;
using NeonBreach.Player;
using UnityEngine;

namespace NeonBreach.AI
{
    public enum SentryState
    {
        Patrol,
        Chase,
        Attack,
        Return
    }

    /// <summary>
    /// 巡邏精英哨兵 AI：FSM (Patrol/Chase/Attack/Return) + LOS 視線遮蔽 + Hysteresis + A* 定期重算與防卡脫困。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(EnemyHealth))]
    public class EnemySentryAI : MonoBehaviour
    {
        private const string ObstacleLayerName = "Obstacle";
        private const string InteractableLayerName = "Interactable";
        private const string EnemyLayerName = "Enemy";

        [Header("數值與攻擊")]
        [SerializeField, Min(0.5f)] private float moveSpeed = 3.4f;
        [SerializeField, Min(1)] private int damage = 20;
        [SerializeField] private Projectile2D enemyProjectilePrefab;
        [SerializeField, Min(1f)] private float projectileSpeed = 12f;
        [SerializeField, Min(0f)] private float muzzleOffset = 0.55f;
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.1f;

        [Header("感知與 Hysteresis")]
        [SerializeField, Min(1f)] private float detectRange = 8.5f;
        [SerializeField, Min(1f)] private float loseRange = 11.5f;
        [SerializeField, Min(0.5f)] private float attackRange = 5.5f;
        [SerializeField, Min(0.5f)] private float attackExitRange = 6.3f;
        [SerializeField, Min(0.1f)] private float loseSightGrace = 1.5f;
        [SerializeField] private LayerMask obstacleLayerMask;

        [Header("巡邏與 A* 尋路")]
        [SerializeField, Min(0.1f)] private float repathInterval = 0.35f;
        [SerializeField, Min(0.05f)] private float waypointReachDist = 0.22f;
        [SerializeField, Min(0f)] private float patrolPauseTime = 0.5f;
        [SerializeField, Min(0.2f)] private float stuckTimeout = 0.75f;

        [Header("狀態色票")]
        [SerializeField] private Color patrolColor = new Color(1.00f, 0.718f, 0.012f, 1f);
        [SerializeField] private Color chaseColor = new Color(1.00f, 0.420f, 0.000f, 1f);
        [SerializeField] private Color attackColor = new Color(1.00f, 0.118f, 0.302f, 1f);
        [SerializeField] private Color returnColor = new Color(0.557f, 0.792f, 0.902f, 1f);

        [Header("F1 路徑透視 LineRenderer")]
        [SerializeField] private LineRenderer debugPathLine;
        [SerializeField] private Color debugLineColor = new Color(1.00f, 0.718f, 0.012f, 0.9f);
        [SerializeField, Min(0.01f)] private float debugLineWidth = 0.06f;

        private Rigidbody2D _rb;
        private EnemyHealth _health;
        private GridMapData _map;
        private Transform _player;
        private PlayerHealth _playerHealth;
        private Material _runtimeLineMaterial;
        private LayerMask _enemyLayerMask;

        private readonly List<Vector3> _patrolPoints = new List<Vector3>();
        private readonly List<Vector3> _currentPath = new List<Vector3>();
        private readonly RaycastHit2D[] _losBuffer = new RaycastHit2D[4];
        private ContactFilter2D _losFilter;

        private SentryState _currentState = SentryState.Patrol;
        private Vector3 _homePosition;
        private Vector3 _lastKnownPlayerPos;
        private Vector2 _lastProgressPos;
        private float _stuckTimer;
        private float _sidestepTimer;
        private float _sidestepSign = 1f;
        private int _patrolIndex;
        private int _pathIndex;
        private float _repathTimer;
        private float _patrolWaitTimer;
        private float _lastSeenTime = -999f;
        private float _nextAttackTime;
        private bool _showDebugPath;
        private bool _initialized;

        public SentryState CurrentState => _currentState;
        public IReadOnlyList<Vector3> CurrentPath => _currentPath;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _health = GetComponent<EnemyHealth>();

            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;

            int obsLayer = LayerMask.NameToLayer(ObstacleLayerName);
            int interLayer = LayerMask.NameToLayer(InteractableLayerName);
            int enemyLayer = LayerMask.NameToLayer(EnemyLayerName);

            if (obstacleLayerMask.value == 0 && obsLayer >= 0)
            {
                obstacleLayerMask = 1 << obsLayer;
            }

            if (enemyLayer >= 0)
            {
                _enemyLayerMask = 1 << enemyLayer;
            }

            LayerMask losMask = obstacleLayerMask;
            if (interLayer >= 0)
            {
                losMask |= 1 << interLayer;
            }

            _losFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = losMask
            };

            _sidestepSign = (UnityEngine.Random.value < 0.5f) ? 1f : -1f;
            SetupDebugPathLine();
        }

        private void Start()
        {
            if (!_initialized)
            {
                DungeonGenerator2D gen = FindFirstObjectByType<DungeonGenerator2D>();
                GridMapData map = gen != null ? gen.CurrentMap : null;
                Initialize(map, transform.position, null, null);
            }
        }

        private void OnDestroy()
        {
            if (_runtimeLineMaterial != null)
            {
                Destroy(_runtimeLineMaterial);
                _runtimeLineMaterial = null;
            }
        }

        public void Initialize(GridMapData map, Vector3 homePosition, List<Vector3> patrolPoints, Transform playerTarget = null)
        {
            _map = map;
            _homePosition = homePosition;
            _lastProgressPos = homePosition;
            _patrolPoints.Clear();

            if (patrolPoints != null && patrolPoints.Count > 0)
            {
                _patrolPoints.AddRange(patrolPoints);
            }
            else
            {
                _patrolPoints.Add(homePosition);
            }

            _player = playerTarget;
            if (_player == null)
            {
                PlayerController2D pc = FindFirstObjectByType<PlayerController2D>();
                if (pc != null) _player = pc.transform;
            }

            if (_player != null)
            {
                _playerHealth = _player.GetComponent<PlayerHealth>();
            }

            _patrolIndex = 0;
            _initialized = true;
            SetState(SentryState.Patrol);
            RequestPathTo(_patrolPoints[_patrolIndex]);
        }

        public void SetDebugPathVisible(bool visible)
        {
            _showDebugPath = visible;
            if (debugPathLine != null)
            {
                debugPathLine.enabled = visible && _currentPath.Count > 0;
            }
            RefreshDebugLine();
        }

        private void Update()
        {
            if (_health.IsDead || Time.timeScale <= 0f) return;

            EnsurePlayerRef();

            switch (_currentState)
            {
                case SentryState.Patrol:
                    UpdatePatrolState();
                    break;
                case SentryState.Chase:
                    UpdateChaseState();
                    break;
                case SentryState.Attack:
                    UpdateAttackState();
                    break;
                case SentryState.Return:
                    UpdateReturnState();
                    break;
            }

            UpdateStuckDetection();
            RefreshDebugLine();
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

            if (_currentState == SentryState.Attack || (_currentState == SentryState.Patrol && _patrolWaitTimer > 0f))
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            FollowCurrentPath();
        }

        private void UpdatePatrolState()
        {
            if (HasLineOfSightToPlayer(detectRange, out _))
            {
                _lastKnownPlayerPos = _player.position;
                _lastSeenTime = Time.time;
                SetState(SentryState.Chase);
                RequestPathTo(_lastKnownPlayerPos);
                _repathTimer = repathInterval;
                return;
            }

            if (_patrolPoints.Count <= 1) return;

            if (_patrolWaitTimer > 0f)
            {
                _patrolWaitTimer -= Time.deltaTime;
                if (_patrolWaitTimer <= 0f)
                {
                    AdvancePatrolWaypoint();
                }
                return;
            }

            if (_currentPath.Count == 0 || _pathIndex >= _currentPath.Count)
            {
                _patrolWaitTimer = patrolPauseTime;
            }
        }

        private void AdvancePatrolWaypoint()
        {
            if (_patrolPoints.Count == 0) return;
            _patrolIndex = (_patrolIndex + 1) % _patrolPoints.Count;
            RequestPathTo(_patrolPoints[_patrolIndex]);
        }

        private void UpdateChaseState()
        {
            bool seesPlayer = HasLineOfSightToPlayer(loseRange, out float distToPlayer);
            if (seesPlayer)
            {
                _lastKnownPlayerPos = _player.position;
                _lastSeenTime = Time.time;

                if (distToPlayer <= attackRange)
                {
                    SetState(SentryState.Attack);
                    return;
                }
            }
            else
            {
                bool graceExpired = (Time.time - _lastSeenTime) >= loseSightGrace;
                bool reachedLastKnown = Vector2.Distance(transform.position, _lastKnownPlayerPos) <= waypointReachDist * 1.8f;
                if (graceExpired || reachedLastKnown)
                {
                    SetState(SentryState.Return);
                    RequestPathTo(_homePosition);
                    _repathTimer = repathInterval;
                    return;
                }
            }

            _repathTimer -= Time.deltaTime;
            if (_repathTimer <= 0f)
            {
                _repathTimer = repathInterval;
                RequestPathTo(_lastKnownPlayerPos);

                if (_currentPath.Count == 0 && !seesPlayer)
                {
                    SetState(SentryState.Return);
                    RequestPathTo(_homePosition);
                }
            }
        }

        private void UpdateAttackState()
        {
            bool seesPlayer = HasLineOfSightToPlayer(loseRange, out float distToPlayer);
            if (!seesPlayer)
            {
                SetState(SentryState.Chase);
                RequestPathTo(_lastKnownPlayerPos);
                _repathTimer = repathInterval;
                return;
            }

            _lastKnownPlayerPos = _player.position;
            _lastSeenTime = Time.time;

            if (distToPlayer > attackExitRange)
            {
                SetState(SentryState.Chase);
                RequestPathTo(_lastKnownPlayerPos);
                _repathTimer = repathInterval;
                return;
            }

            if (Time.time >= _nextAttackTime)
            {
                FireAtPlayer();
                _nextAttackTime = Time.time + attackCooldown;
            }
        }

        private void UpdateReturnState()
        {
            if (HasLineOfSightToPlayer(detectRange, out _))
            {
                _lastKnownPlayerPos = _player.position;
                _lastSeenTime = Time.time;
                SetState(SentryState.Chase);
                RequestPathTo(_lastKnownPlayerPos);
                _repathTimer = repathInterval;
                return;
            }

            if (Vector2.Distance(transform.position, _homePosition) <= waypointReachDist * 1.8f)
            {
                _patrolIndex = 0;
                SetState(SentryState.Patrol);
                RequestPathTo(_patrolPoints[_patrolIndex]);
                return;
            }

            _repathTimer -= Time.deltaTime;
            if (_repathTimer <= 0f || _currentPath.Count == 0)
            {
                _repathTimer = repathInterval * 2f;
                RequestPathTo(_homePosition);
            }
        }

        private void UpdateStuckDetection()
        {
            if (_sidestepTimer > 0f)
            {
                _sidestepTimer -= Time.deltaTime;
            }

            bool shouldBeMoving = _currentState != SentryState.Attack &&
                                  !(_currentState == SentryState.Patrol && _patrolWaitTimer > 0f) &&
                                  _currentPath.Count > 0 &&
                                  _pathIndex < _currentPath.Count;

            if (!shouldBeMoving)
            {
                _stuckTimer = 0f;
                _lastProgressPos = transform.position;
                return;
            }

            if (Vector2.Distance(transform.position, _lastProgressPos) > 0.14f)
            {
                _lastProgressPos = transform.position;
                _stuckTimer = 0f;
                return;
            }

            _stuckTimer += Time.deltaTime;
            if (_stuckTimer >= stuckTimeout)
            {
                _stuckTimer = 0f;
                _lastProgressPos = transform.position;
                _sidestepSign = -_sidestepSign;
                _sidestepTimer = 0.28f;

                if (_currentState == SentryState.Patrol)
                {
                    AdvancePatrolWaypoint();
                }
                else if (_currentState == SentryState.Chase)
                {
                    RequestPathTo(_lastKnownPlayerPos);
                }
                else if (_currentState == SentryState.Return)
                {
                    RequestPathTo(_homePosition);
                }
            }
        }

        private void FollowCurrentPath()
        {
            if (_currentPath.Count == 0 || _pathIndex >= _currentPath.Count)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 currentPos = _rb.position;
            while (_pathIndex < _currentPath.Count)
            {
                Vector2 target = _currentPath[_pathIndex];
                if (Vector2.Distance(currentPos, target) <= waypointReachDist)
                {
                    _pathIndex++;
                }
                else
                {
                    break;
                }
            }

            if (_pathIndex >= _currentPath.Count)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 dir = ((Vector2)_currentPath[_pathIndex] - currentPos).normalized;

            // 同層哨兵靠太近時微幅側移禮讓，避免走廊迎頭頂死
            Vector2 peerPush = ComputePeerSeparation(currentPos);
            if (_sidestepTimer > 0f)
            {
                Vector2 perp = new Vector2(-dir.y, dir.x) * _sidestepSign;
                dir = (dir * 0.65f + perp * 0.75f).normalized;
            }
            else if (peerPush.sqrMagnitude > 0.001f)
            {
                dir = (dir + peerPush * 0.85f).normalized;
            }

            _rb.linearVelocity = dir * moveSpeed;
        }

        private Vector2 ComputePeerSeparation(Vector2 pos)
        {
            if (_enemyLayerMask.value == 0) return Vector2.zero;

            Collider2D[] hits = Physics2D.OverlapCircleAll(pos, 1.05f, _enemyLayerMask);
            Vector2 push = Vector2.zero;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null || col.gameObject == gameObject || col.attachedRigidbody == _rb) continue;

                Vector2 away = pos - (Vector2)col.transform.position;
                float dist = Mathf.Max(away.magnitude, 0.05f);
                // 帶一點切線分力避免純正面互頂
                Vector2 tangent = new Vector2(-away.y, away.x).normalized * _sidestepSign * 0.45f;
                push += (away.normalized + tangent) / dist;
            }

            return Vector2.ClampMagnitude(push, 1.2f);
        }

        private void RequestPathTo(Vector3 targetWorld)
        {
            _currentPath.Clear();
            _pathIndex = 0;

            if (_map == null) return;

            List<Vector3> path = AStarPathfinder2D.FindPath(_map, transform.position, targetWorld);
            if (path.Count > 0)
            {
                _currentPath.AddRange(path);
                // 僅在非常接近首格中心時才跳至下一格，避免轉角斜切勾到障礙物邊緣
                if (_currentPath.Count > 1 && Vector2.Distance(transform.position, _currentPath[0]) <= waypointReachDist)
                {
                    _pathIndex = 1;
                }
            }
        }

        private bool HasLineOfSightToPlayer(float maxRange, out float distance)
        {
            distance = float.MaxValue;
            if (_player == null || (_playerHealth != null && _playerHealth.IsDead))
            {
                return false;
            }

            Vector2 origin = transform.position;
            Vector2 delta = (Vector2)_player.position - origin;
            distance = delta.magnitude;

            if (distance > maxRange) return false;
            if (distance < 0.05f) return true;

            int hitCount = Physics2D.Raycast(origin, delta / distance, _losFilter, _losBuffer, distance);
            return hitCount == 0;
        }

        private void FireAtPlayer()
        {
            if (enemyProjectilePrefab == null || _player == null)
            {
                if (enemyProjectilePrefab == null)
                {
                    Debug.LogWarning("[EnemySentryAI] 尚未指定 EnemyProjectile Prefab，無法開火。");
                }
                return;
            }

            Vector2 origin = transform.position;
            Vector2 dir = ((Vector2)_player.position - origin).normalized;
            Vector3 spawnPos = origin + dir * muzzleOffset;

            Projectile2D proj = Instantiate(enemyProjectilePrefab, spawnPos, Quaternion.identity);
            proj.Initialize(damage, projectileSpeed, 0, 0, dir, gameObject);
        }

        private void SetState(SentryState newState)
        {
            _currentState = newState;
            _stuckTimer = 0f;
            _lastProgressPos = transform.position;

            Color stateColor = newState switch
            {
                SentryState.Patrol => patrolColor,
                SentryState.Chase => chaseColor,
                SentryState.Attack => attackColor,
                SentryState.Return => returnColor,
                _ => patrolColor
            };

            _health.SetBaseColor(stateColor);

            if (debugPathLine != null)
            {
                debugPathLine.startColor = stateColor;
                debugPathLine.endColor = new Color(stateColor.r, stateColor.g, stateColor.b, 0.35f);
            }

            if (newState == SentryState.Attack)
            {
                _currentPath.Clear();
                _pathIndex = 0;
                _rb.linearVelocity = Vector2.zero;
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
            }
        }

        private void SetupDebugPathLine()
        {
            if (debugPathLine == null)
            {
                debugPathLine = GetComponent<LineRenderer>();
                if (debugPathLine == null)
                {
                    debugPathLine = gameObject.AddComponent<LineRenderer>();
                }
            }

            debugPathLine.useWorldSpace = true;
            debugPathLine.positionCount = 0;
            debugPathLine.startWidth = debugLineWidth;
            debugPathLine.endWidth = debugLineWidth * 0.65f;
            debugPathLine.startColor = debugLineColor;
            debugPathLine.endColor = new Color(debugLineColor.r, debugLineColor.g, debugLineColor.b, 0.35f);
            debugPathLine.sortingOrder = 15;
            debugPathLine.enabled = false;

            if (debugPathLine.sharedMaterial == null)
            {
                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null)
                {
                    _runtimeLineMaterial = new Material(spriteShader)
                    {
                        name = "SentryPathDebugMat",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    debugPathLine.material = _runtimeLineMaterial;
                }
            }
        }

        private void RefreshDebugLine()
        {
            if (debugPathLine == null) return;

            if (!_showDebugPath || _currentPath.Count == 0 || _pathIndex >= _currentPath.Count)
            {
                debugPathLine.enabled = false;
                return;
            }

            debugPathLine.enabled = true;
            int remaining = _currentPath.Count - _pathIndex;
            debugPathLine.positionCount = remaining + 1;
            debugPathLine.SetPosition(0, new Vector3(transform.position.x, transform.position.y, 0f));

            for (int i = 0; i < remaining; i++)
            {
                Vector3 wp = _currentPath[_pathIndex + i];
                debugPathLine.SetPosition(i + 1, new Vector3(wp.x, wp.y, 0f));
            }
        }
    }
}