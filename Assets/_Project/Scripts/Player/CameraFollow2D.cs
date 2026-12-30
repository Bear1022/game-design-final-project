using NeonBreach.LevelGen;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.Player
{
    /// <summary>
    /// 2D 攝影機平滑跟隨：使用 SmoothDamp、滑鼠前瞻偏移與無漂移鏡頭震動，固定維持 z = -10。
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        [Header("跟隨目標")]
        [SerializeField] private Transform target;
        [SerializeField, Min(0.01f)] private float smoothTime = 0.14f;
        [SerializeField] private float fixedZ = -10f;

        [Header("滑鼠方向前瞻偏移（可選）")]
        [SerializeField] private bool enableLookAhead = true;
        [SerializeField, Min(0f)] private float lookAheadDistance = 1.6f;
        [SerializeField, Min(0.1f)] private float lookAheadSmoothing = 6f;

        private Camera _cam;
        private DungeonGenerator2D _dungeonGenerator;
        private Vector3 _basePosition;
        private Vector3 _smoothVelocity;
        private Vector2 _currentLookAhead;

        private float _shakeIntensity;
        private float _shakeDuration;
        private float _shakeTimer;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _basePosition = new Vector3(transform.position.x, transform.position.y, fixedZ);
        }

        private void OnEnable()
        {
            _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated += HandleLevelGenerated;
            }
        }

        private void OnDisable()
        {
            if (_dungeonGenerator != null)
            {
                _dungeonGenerator.OnLevelGenerated -= HandleLevelGenerated;
            }
        }

        private void Start()
        {
            EnsureTarget();
            SnapToTarget();
        }

        /// <summary>
        /// 觸發鏡頭震動（較強的震動不會被微弱震動覆寫）。
        /// </summary>
        public void AddShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;

            if (_shakeTimer <= 0f || intensity >= _shakeIntensity)
            {
                _shakeIntensity = intensity;
                _shakeDuration = duration;
                _shakeTimer = duration;
            }
        }

        private void LateUpdate()
        {
            if (!EnsureTarget()) return;

            Vector2 desiredLookAhead = Vector2.zero;
            if (enableLookAhead && Time.timeScale > 0f && _cam != null && Mouse.current != null)
            {
                Vector2 mouseScreen = Mouse.current.position.ReadValue();
                Vector3 viewportPos = _cam.ScreenToViewportPoint(new Vector3(mouseScreen.x, mouseScreen.y, Mathf.Abs(fixedZ)));
                Vector2 centered = new Vector2(viewportPos.x - 0.5f, viewportPos.y - 0.5f) * 2f;
                if (centered.sqrMagnitude > 1f) centered.Normalize();
                desiredLookAhead = centered * lookAheadDistance;
            }

            _currentLookAhead = Vector2.Lerp(_currentLookAhead, desiredLookAhead, Time.unscaledDeltaTime * lookAheadSmoothing);

            Vector3 desiredPos = new Vector3(
                target.position.x + _currentLookAhead.x,
                target.position.y + _currentLookAhead.y,
                fixedZ);

            _basePosition = Vector3.SmoothDamp(_basePosition, desiredPos, ref _smoothVelocity, smoothTime);
            _basePosition.z = fixedZ;

            Vector2 shakeOffset = Vector2.zero;
            if (_shakeTimer > 0f && Time.timeScale > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float damper = _shakeDuration > 0f ? Mathf.Clamp01(_shakeTimer / _shakeDuration) : 0f;
                shakeOffset = UnityEngine.Random.insideUnitCircle * (_shakeIntensity * damper);
            }

            transform.position = new Vector3(
                _basePosition.x + shakeOffset.x,
                _basePosition.y + shakeOffset.y,
                fixedZ);
        }

        public void SnapToTarget()
        {
            if (target == null) return;

            _smoothVelocity = Vector3.zero;
            _currentLookAhead = Vector2.zero;
            _shakeTimer = 0f;
            _shakeIntensity = 0f;
            _basePosition = new Vector3(target.position.x, target.position.y, fixedZ);
            transform.position = _basePosition;
        }

        private bool EnsureTarget()
        {
            if (target != null) return true;

            PlayerController2D player = FindFirstObjectByType<PlayerController2D>();
            if (player != null)
            {
                target = player.transform;
                return true;
            }

            return false;
        }

        private void HandleLevelGenerated(GridMapData map)
        {
            if (map == null) return;

            Vector3 startPos = map.CellToWorld(map.startCell);
            _smoothVelocity = Vector3.zero;
            _currentLookAhead = Vector2.zero;
            _shakeTimer = 0f;
            _shakeIntensity = 0f;
            _basePosition = new Vector3(startPos.x, startPos.y, fixedZ);
            transform.position = _basePosition;
        }
    }
}