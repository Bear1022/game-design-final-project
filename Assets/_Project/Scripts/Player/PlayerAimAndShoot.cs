using NeonBreach.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.Player
{
    /// <summary>
    /// 滑鼠 360° 瞄準、雷射槍線截斷顯示與射擊控制（支援點擊與按住連發、對稱散射與跳彈穿透屬性）。
    /// </summary>
    [RequireComponent(typeof(PlayerStats))]
    public class PlayerAimAndShoot : MonoBehaviour
    {
        private const string ObstacleLayerName = "Obstacle";
        private const string InteractableLayerName = "Interactable";

        [Header("射擊與彈道")]
        [SerializeField] private Projectile2D projectilePrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField, Min(1f)] private float projectileSpeed = 18f;
        [SerializeField, Min(0f)] private float muzzleOffset = 0.45f;
        [SerializeField, Range(0f, 45f)] private float spreadAngleStep = 11f;

        [Header("雷射槍線")]
        [SerializeField] private LineRenderer laserLine;
        [SerializeField] private LayerMask obstacleLayerMask;
        [SerializeField, Min(1f)] private float maxLaserDistance = 20f;
        [SerializeField] private Color laserColor = new Color(0.00f, 0.96f, 0.83f, 0.85f);
        [SerializeField, Min(0.005f)] private float laserStartWidth = 0.045f;
        [SerializeField, Min(0.005f)] private float laserEndWidth = 0.025f;

        [Header("輸入相容性")]
        [Tooltip("勾選後會以 Mouse.current.leftButton 狀態同步校正放開，避免 InputAction 未設 Release 時卡住連發。")]
        [SerializeField] private bool syncReleaseWithMouseLeft = true;

        private PlayerStats _stats;
        private PlayerHealth _health;
        private Camera _mainCamera;
        private Material _runtimeLaserMaterial;
        private ContactFilter2D _laserBlockFilter;
        private readonly RaycastHit2D[] _laserHitBuffer = new RaycastHit2D[4];

        private Vector2 _aimDirection = Vector2.right;
        private bool _isFiring;
        private bool _pendingTapShot;
        private float _nextFireTime;
        private bool _isDisabled;

        public Vector2 AimDirection => _aimDirection;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _health = GetComponent<PlayerHealth>();
            _mainCamera = Camera.main;

            if (obstacleLayerMask.value == 0)
            {
                int obsLayer = LayerMask.NameToLayer(ObstacleLayerName);
                if (obsLayer >= 0)
                {
                    obstacleLayerMask = 1 << obsLayer;
                }
            }

            LayerMask laserMask = obstacleLayerMask;
            int interLayer = LayerMask.NameToLayer(InteractableLayerName);
            if (interLayer >= 0)
            {
                laserMask |= 1 << interLayer;
            }

            _laserBlockFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = laserMask
            };

            SetupLaserLine();
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.OnPlayerDied += HandlePlayerDied;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.OnPlayerDied -= HandlePlayerDied;
            }

            _isFiring = false;
            _pendingTapShot = false;
        }

        private void OnDestroy()
        {
            if (_runtimeLaserMaterial != null)
            {
                Destroy(_runtimeLaserMaterial);
                _runtimeLaserMaterial = null;
            }
        }

        private void Update()
        {
            if (_isDisabled || Time.timeScale <= 0f)
            {
                _isFiring = false;
                _pendingTapShot = false;
                if (laserLine != null) laserLine.enabled = false;
                return;
            }

            UpdateAimDirection();
            UpdateLaserSight();

            if (syncReleaseWithMouseLeft && _isFiring && Mouse.current != null && !Mouse.current.leftButton.isPressed)
            {
                _isFiring = false;
            }

            if ((_isFiring || _pendingTapShot) && Time.time >= _nextFireTime)
            {
                FireVolley();
                _pendingTapShot = false;
                _nextFireTime = Time.time + (1f / _stats.FireRate);
            }
        }

        /// <summary>
        /// 由 PlayerInput (Behavior = Send Messages) 自動呼叫。
        /// </summary>
        public void OnFire(InputValue value)
        {
            if (_isDisabled || Time.timeScale <= 0f)
            {
                _isFiring = false;
                _pendingTapShot = false;
                return;
            }

            bool pressed = value.isPressed;
            _isFiring = pressed;
            if (pressed)
            {
                _pendingTapShot = true;
            }
        }

        private void UpdateAimDirection()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null) return;
            }

            if (Mouse.current == null) return;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            float depth = Mathf.Abs(_mainCamera.transform.position.z);
            Vector3 worldPos = _mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, depth));
            worldPos.z = 0f;

            Vector2 origin = GetFireOrigin();
            Vector2 delta = (Vector2)worldPos - origin;
            if (delta.sqrMagnitude > 0.0001f)
            {
                _aimDirection = delta.normalized;
            }
        }

        private void UpdateLaserSight()
        {
            if (laserLine == null) return;

            laserLine.enabled = true;
            Vector2 origin = GetFireOrigin();
            Vector2 endPoint = origin + _aimDirection * maxLaserDistance;

            if (_laserBlockFilter.layerMask.value != 0)
            {
                int hitCount = Physics2D.Raycast(origin, _aimDirection, _laserBlockFilter, _laserHitBuffer, maxLaserDistance);
                if (hitCount > 0 && _laserHitBuffer[0].collider != null)
                {
                    endPoint = _laserHitBuffer[0].point;
                }
            }

            laserLine.SetPosition(0, new Vector3(origin.x, origin.y, 0f));
            laserLine.SetPosition(1, new Vector3(endPoint.x, endPoint.y, 0f));
        }

        private void FireVolley()
        {
            if (projectilePrefab == null)
            {
                Debug.LogWarning("[PlayerAimAndShoot] 尚未指定 Projectile Prefab，無法發射子彈。");
                return;
            }

            int count = _stats.ProjectileCount;
            int damage = _stats.Damage;
            int pierce = _stats.PierceCount;
            int bounce = _stats.BounceCount;
            Vector2 origin = GetFireOrigin();

            for (int i = 0; i < count; i++)
            {
                float angleOffset = (i - (count - 1) * 0.5f) * spreadAngleStep;
                Vector2 dir = (Vector2)(Quaternion.Euler(0f, 0f, angleOffset) * _aimDirection);
                Vector3 spawnPos = origin + dir * muzzleOffset;

                Projectile2D proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
                proj.Initialize(damage, projectileSpeed, pierce, bounce, dir, gameObject);
            }
        }

        private Vector2 GetFireOrigin()
        {
            return firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
        }

        private void SetupLaserLine()
        {
            if (laserLine == null)
            {
                laserLine = GetComponent<LineRenderer>();
                if (laserLine == null)
                {
                    laserLine = gameObject.AddComponent<LineRenderer>();
                }
            }

            laserLine.useWorldSpace = true;
            laserLine.positionCount = 2;
            laserLine.startWidth = laserStartWidth;
            laserLine.endWidth = laserEndWidth;
            laserLine.startColor = laserColor;
            laserLine.endColor = new Color(laserColor.r, laserColor.g, laserColor.b, 0.2f);
            laserLine.sortingOrder = 10;

            if (laserLine.sharedMaterial == null)
            {
                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null)
                {
                    _runtimeLaserMaterial = new Material(spriteShader)
                    {
                        name = "RuntimeLaserMat",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    laserLine.material = _runtimeLaserMaterial;
                }
            }
        }

        private void HandlePlayerDied()
        {
            _isDisabled = true;
            _isFiring = false;
            _pendingTapShot = false;
            if (laserLine != null) laserLine.enabled = false;
        }
    }
}