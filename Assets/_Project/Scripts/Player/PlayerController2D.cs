using NeonBreach.LevelGen;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.Player
{
    /// <summary>
    /// 俯視角 2D 玩家移動控制：接收 PlayerInput(Send Messages) OnMove，支援擊退疊加衰減與地牢出生點自動定位。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(PlayerStats))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("擊退衰減")]
        [SerializeField, Min(1f)] private float knockbackDecay = 28f;

        private Rigidbody2D _rb;
        private PlayerStats _stats;
        private PlayerHealth _health;
        private DungeonGenerator2D _dungeonGenerator;

        private Vector2 _moveInput;
        private Vector2 _knockbackVelocity;
        private bool _isDisabled;

        public Vector2 MoveInput => _moveInput;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _stats = GetComponent<PlayerStats>();
            _health = GetComponent<PlayerHealth>();

            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
        }

        private void OnEnable()
        {
            _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated += HandleLevelGenerated;
            }

            if (_health != null)
            {
                _health.OnPlayerDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated -= HandleLevelGenerated;
            }

            if (_health != null)
            {
                _health.OnPlayerDied -= HandlePlayerDied;
            }
        }

        private void Start()
        {
            if (_dungeonGenerator != null && _dungeonGenerator.CurrentMap != null)
            {
                MoveToStartCell(_dungeonGenerator.CurrentMap);
            }
        }

        private void FixedUpdate()
        {
            if (_isDisabled)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 desiredVelocity = _moveInput * _stats.MoveSpeed;
            _rb.linearVelocity = desiredVelocity + _knockbackVelocity;

            if (_knockbackVelocity.sqrMagnitude > 0.0001f)
            {
                _knockbackVelocity = Vector2.MoveTowards(
                    _knockbackVelocity,
                    Vector2.zero,
                    knockbackDecay * Time.fixedDeltaTime);
            }
        }

        /// <summary>
        /// 由 PlayerInput (Behavior = Send Messages) 自動呼叫。
        /// </summary>
        public void OnMove(InputValue value)
        {
            Vector2 input = value.Get<Vector2>();
            _moveInput = input.sqrMagnitude > 1f ? input.normalized : input;
        }

        /// <summary>
        /// 施加短暫受擊擊退速度。
        /// </summary>
        public void ApplyKnockback(Vector2 dir, float force)
        {
            if (force <= 0f || dir.sqrMagnitude < 0.0001f) return;
            _knockbackVelocity = dir.normalized * force;
        }

        private void HandleLevelGenerated(GridMapData map)
        {
            MoveToStartCell(map);
        }

        private void MoveToStartCell(GridMapData map)
        {
            if (map == null) return;

            Vector3 spawnPos = map.CellToWorld(map.startCell);
            transform.position = spawnPos;
            _rb.position = spawnPos;
            _rb.linearVelocity = Vector2.zero;
            _knockbackVelocity = Vector2.zero;
        }

        private void HandlePlayerDied()
        {
            _isDisabled = true;
            _moveInput = Vector2.zero;
            _knockbackVelocity = Vector2.zero;
            _rb.linearVelocity = Vector2.zero;
        }
    }
}