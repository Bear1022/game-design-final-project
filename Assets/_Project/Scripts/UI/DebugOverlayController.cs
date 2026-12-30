using NeonBreach.AI;
using NeonBreach.Inventory;
using NeonBreach.LevelGen;
using NeonBreach.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.UI
{
    /// <summary>
    /// F1 演算法透視開關：顯示 A* 路徑線、FSM 狀態、地牢驗證指標、背包數量、任務進度與當前互動 Prompt。
    /// </summary>
    public class DebugOverlayController : MonoBehaviour
    {
        [Header("顯示設定")]
        [SerializeField] private bool startVisible = false;
        [SerializeField] private float sentryLabelWorldOffsetY = 0.85f;
        [Tooltip("Step 6 正式地下城 HUD 完成前，即使未開 F1 也在下方顯示互動提示條。")]
        [SerializeField] private bool alwaysShowPromptBeforeHUD = false;

        private DungeonGenerator2D _dungeonGenerator;
        private EnemySpawner2D _enemySpawner;
        private Inventory.Inventory _inventory;
        private QuestTracker _questTracker;
        private PlayerInteractor2D _interactor;
        private PlayerHealth _playerHealth;
        private Camera _mainCamera;

        private bool _isVisible;
        private int _lastStyledScreenHeight = -1;
        private Font _crispFont;
        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _buttonStyle;
        private Texture2D _panelBgTex;
        private Texture2D _borderTex;

        public bool IsVisible => _isVisible;

        private void Awake()
        {
            _isVisible = startVisible;
            _mainCamera = Camera.main;
        }

        private void OnEnable()
        {
            _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
            _enemySpawner = FindFirstObjectByType<EnemySpawner2D>();

            if (_enemySpawner != null)
            {
                _enemySpawner.OnEnemiesSpawned += HandleEnemiesSpawned;
            }
        }

        private void OnDisable()
        {
            if (_enemySpawner != null)
            {
                _enemySpawner.OnEnemiesSpawned -= HandleEnemiesSpawned;
            }
        }

        private void Start()
        {
            CacheGameplayRefs();
            ApplyDebugVisibilityToSentries();
        }

        private void OnDestroy()
        {
            if (_panelBgTex != null) Destroy(_panelBgTex);
            if (_borderTex != null) Destroy(_borderTex);
            if (_crispFont != null) Destroy(_crispFont);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                ToggleDebugOverlay();
            }
        }

        public void ToggleDebugOverlay()
        {
            _isVisible = !_isVisible;
            ApplyDebugVisibilityToSentries();
        }

        private void HandleEnemiesSpawned()
        {
            ApplyDebugVisibilityToSentries();
        }

        private void CacheGameplayRefs()
        {
            if (_dungeonGenerator == null) _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
            if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner2D>();
            if (_inventory == null) _inventory = FindFirstObjectByType<Inventory.Inventory>();
            if (_questTracker == null) _questTracker = FindFirstObjectByType<QuestTracker>();
            if (_interactor == null) _interactor = FindFirstObjectByType<PlayerInteractor2D>();
            if (_playerHealth == null) _playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        private void ApplyDebugVisibilityToSentries()
        {
            if (_enemySpawner != null && _enemySpawner.Sentries != null)
            {
                var sentries = _enemySpawner.Sentries;
                for (int i = 0; i < sentries.Count; i++)
                {
                    if (sentries[i] != null)
                    {
                        sentries[i].SetDebugPathVisible(_isVisible);
                    }
                }
                return;
            }

            EnemySentryAI[] allSentries = FindObjectsByType<EnemySentryAI>(FindObjectsSortMode.None);
            for (int i = 0; i < allSentries.Length; i++)
            {
                if (allSentries[i] != null)
                {
                    allSentries[i].SetDebugPathVisible(_isVisible);
                }
            }
        }

        private void OnGUI()
        {
            if (!_isVisible && !alwaysShowPromptBeforeHUD) return;

            CacheGameplayRefs();
            EnsureStyles();

            if (_isVisible)
            {
                DrawTopLeftMetricsPanel();
                DrawSentryStateLabels();
            }

            DrawBottomPromptBanner();
        }

        private void DrawTopLeftMetricsPanel()
        {
            int fontSize = _textStyle.fontSize;
            float panelW = Mathf.Round(fontSize * 27.5f);
            float panelH = Mathf.Round(fontSize * 21.0f);
            Rect panelRect = new Rect(16f, 16f, panelW, panelH);

            GUI.DrawTexture(new Rect(panelRect.x - 1f, panelRect.y - 1f, panelRect.width + 2f, panelRect.height + 2f), _borderTex);
            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            float pad = Mathf.Round(fontSize * 0.85f);
            GUILayout.BeginArea(new Rect(panelRect.x + pad, panelRect.y + pad * 0.7f, panelRect.width - pad * 2f, panelRect.height - pad * 1.4f));
            GUILayout.Label("<b><color=#00F5D4>[F1] NEON BREACH — DEBUG</color></b>", _titleStyle);
            GUILayout.Space(4f);

            if (_dungeonGenerator != null && _dungeonGenerator.CurrentMap != null)
            {
                LevelValidationResult v = _dungeonGenerator.LastValidation;
                GridMapData map = _dungeonGenerator.CurrentMap;
                string fallbackTag = _dungeonGenerator.UsedFallback ? " (FALLBACK)" : string.Empty;

                GUILayout.Label($"Seed: <b>{map.seed}</b>  |  Attempts: {_dungeonGenerator.AttemptsUsed}{fallbackTag}", _textStyle);
                GUILayout.Label($"BFS ShortestPath: <b>{v.shortestPathLength}</b>  (Manhattan: {v.manhattanDistance})", _textStyle);
                GUILayout.Label($"DetourRatio: <b>{v.detourRatio:F2}</b>  |  CriticalPath: {v.criticalPathLength}", _textStyle);
                GUILayout.Label($"DAG Valid: <b>{(v.dagOrderValid ? "<color=#4CE07A>TRUE</color>" : "<color=#FF4D6D>FALSE</color>")}</b>  |  Gate Open: {map.isGateOpen}", _textStyle);
            }
            else
            {
                GUILayout.Label("DungeonGenerator2D 未就緒", _textStyle);
            }

            if (_enemySpawner != null)
            {
                GUILayout.Label(
                    $"Alive Enemies: <b>{_enemySpawner.AliveEnemyCount}</b> (Sentry: {_enemySpawner.Sentries.Count}, Swarm: {_enemySpawner.Swarms.Count})",
                    _textStyle);
            }

            GUILayout.Space(6f);

            if (_playerHealth != null)
            {
                GUILayout.Label($"Player HP: <b>{_playerHealth.CurrentHP} / {_playerHealth.MaxHP}</b>  (按 Q 用急救包)", _textStyle);
            }

            if (_inventory != null)
            {
                int keyCount = _inventory.GetCountById(ItemData.IdKeycard);
                int coreCount = _inventory.GetCountById(ItemData.IdEnergyCore);
                int medCount = _inventory.GetCountById(ItemData.IdMedkit);
                int shardCount = _inventory.GetCountById(ItemData.IdMetaShard);

                GUILayout.Label(
                    $"Bag: <color=#FFE600>Key:{keyCount}</color> | <color=#00FFAA>Core:{coreCount}</color> | <color=#39FF14>Med:{medCount}</color> | <color=#B388FF>Shard:{shardCount}</color>",
                    _textStyle);
            }

            if (_questTracker != null)
            {
                string keyTag = _questTracker.HasKeycard ? "<color=#FFE600>OK</color>" : "NO";
                string portalTag = _questTracker.IsAllCoresCollected ? "<color=#00E5FF>READY</color>" : "LOCKED";
                GUILayout.Label(
                    $"Quest: Keycard={keyTag} | Cores={_questTracker.CoreCount}/{_questTracker.RequiredCoreCount} | Exit={portalTag}",
                    _textStyle);
            }

            string promptDisplay = (_interactor != null && !string.IsNullOrEmpty(_interactor.CurrentPrompt))
                ? $"<color=#FFE600>{_interactor.CurrentPrompt}</color>"
                : "(無)";
            GUILayout.Label($"Prompt: {promptDisplay}", _textStyle);

            GUILayout.Space(6f);
            if (_dungeonGenerator != null && GUILayout.Button("Regenerate Random Seed", _buttonStyle, GUILayout.Height(Mathf.Round(fontSize * 1.85f))))
            {
                _dungeonGenerator.RegenerateRandomSeed();
            }

            GUILayout.EndArea();
        }

        private void DrawBottomPromptBanner()
        {
            if (_interactor == null || string.IsNullOrEmpty(_interactor.CurrentPrompt)) return;

            int fontSize = _promptStyle.fontSize;
            float w = Mathf.Max(260f, _interactor.CurrentPrompt.Length * fontSize * 1.05f + 40f);
            float h = fontSize * 2.2f;
            Rect rect = new Rect(Mathf.Round((Screen.width - w) * 0.5f), Screen.height - h - 28f, w, h);

            GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), _borderTex);
            GUI.Box(rect, GUIContent.none, _panelStyle);
            GUI.Label(rect, $"<b><color=#FFE600>{_interactor.CurrentPrompt}</color></b>", _promptStyle);
        }

        private void DrawSentryStateLabels()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null) return;
            }

            if (_enemySpawner != null && _enemySpawner.Sentries != null)
            {
                var sentries = _enemySpawner.Sentries;
                for (int i = 0; i < sentries.Count; i++)
                {
                    DrawSingleSentryLabel(sentries[i]);
                }
            }
            else
            {
                EnemySentryAI[] allSentries = FindObjectsByType<EnemySentryAI>(FindObjectsSortMode.None);
                for (int i = 0; i < allSentries.Length; i++)
                {
                    DrawSingleSentryLabel(allSentries[i]);
                }
            }
        }

        private void DrawSingleSentryLabel(EnemySentryAI sentry)
        {
            if (sentry == null) return;

            Vector3 worldPos = sentry.transform.position + Vector3.up * sentryLabelWorldOffsetY;
            Vector3 screenPos = _mainCamera.WorldToScreenPoint(worldPos);
            if (screenPos.z <= 0f) return;

            float guiX = Mathf.Round(screenPos.x);
            float guiY = Mathf.Round(Screen.height - screenPos.y);

            string stateText = sentry.CurrentState.ToString().ToUpperInvariant();
            string hexColor = sentry.CurrentState switch
            {
                SentryState.Patrol => "#FFB703",
                SentryState.Chase => "#FF6B00",
                SentryState.Attack => "#FF1E4D",
                SentryState.Return => "#8ECAE6",
                _ => "#FFFFFF"
            };

            float w = Mathf.Round(_labelStyle.fontSize * 6.8f);
            float h = Mathf.Round(_labelStyle.fontSize * 1.75f);
            Rect rect = new Rect(Mathf.Round(guiX - w * 0.5f), Mathf.Round(guiY - h * 0.5f), w, h);

            GUI.Box(rect, GUIContent.none, _panelStyle);
            GUI.Label(rect, $"<b><color={hexColor}>{stateText}</color></b>", _labelStyle);
        }

        private void EnsureStyles()
        {
            int currentHeight = Screen.height;
            if (_panelStyle != null && _lastStyledScreenHeight == currentHeight)
            {
                return;
            }

            _lastStyledScreenHeight = currentHeight;
            int bodySize = Mathf.Clamp(Mathf.RoundToInt(currentHeight * 0.017f), 15, 22);
            int titleSize = bodySize + 2;
            int badgeSize = Mathf.Max(13, bodySize - 2);

            if (_crispFont == null)
            {
                _crispFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "PingFang TC", "Consolas", "Segoe UI", "Arial" },
                    bodySize);
            }

            if (_panelBgTex == null)
            {
                _panelBgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _panelBgTex.SetPixel(0, 0, new Color(0.03f, 0.05f, 0.09f, 0.88f));
                _panelBgTex.Apply();
            }

            if (_borderTex == null)
            {
                _borderTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _borderTex.SetPixel(0, 0, new Color(0.00f, 0.96f, 0.83f, 0.55f));
                _borderTex.Apply();
            }

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = titleSize,
                font = _crispFont
            };
            _titleStyle.normal.textColor = Color.white;

            _textStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = bodySize,
                font = _crispFont,
                wordWrap = false
            };
            _textStyle.normal.textColor = new Color(0.92f, 0.96f, 1f, 1f);

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = badgeSize,
                font = _crispFont,
                alignment = TextAnchor.MiddleCenter
            };

            _promptStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = titleSize,
                font = _crispFont,
                alignment = TextAnchor.MiddleCenter
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = bodySize,
                font = _crispFont,
                fontStyle = FontStyle.Bold
            };
        }
    }
}