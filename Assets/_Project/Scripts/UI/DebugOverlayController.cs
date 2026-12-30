using NeonBreach.AI;
using NeonBreach.LevelGen;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.UI
{
    /// <summary>
    /// F1 演算法透視開關：控制全部哨兵的 A* 路徑 LineRenderer，並以高解析度動態字體顯示 FSM 與驗證指標。
    /// </summary>
    public class DebugOverlayController : MonoBehaviour
    {
        [Header("顯示設定")]
        [SerializeField] private bool startVisible = false;
        [SerializeField] private float sentryLabelWorldOffsetY = 0.85f;

        private DungeonGenerator2D _dungeonGenerator;
        private EnemySpawner2D _enemySpawner;
        private Camera _mainCamera;

        private bool _isVisible;
        private int _lastStyledScreenHeight = -1;
        private Font _crispFont;
        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _labelStyle;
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
            if (!_isVisible) return;

            EnsureStyles();
            DrawTopLeftMetricsPanel();
            DrawSentryStateLabels();
        }

        private void DrawTopLeftMetricsPanel()
        {
            if (_dungeonGenerator == null) _dungeonGenerator = FindFirstObjectByType<DungeonGenerator2D>();
            if (_enemySpawner == null) _enemySpawner = FindFirstObjectByType<EnemySpawner2D>();

            int fontSize = _textStyle.fontSize;
            float panelW = Mathf.Round(fontSize * 25.5f);
            float panelH = Mathf.Round(fontSize * 14.2f);
            Rect panelRect = new Rect(16f, 16f, panelW, panelH);

            // 外框與底板
            GUI.DrawTexture(new Rect(panelRect.x - 1f, panelRect.y - 1f, panelRect.width + 2f, panelRect.height + 2f), _borderTex);
            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            float pad = Mathf.Round(fontSize * 0.85f);
            GUILayout.BeginArea(new Rect(panelRect.x + pad, panelRect.y + pad * 0.75f, panelRect.width - pad * 2f, panelRect.height - pad * 1.5f));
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

            GUILayout.Space(8f);
            if (_dungeonGenerator != null && GUILayout.Button("Regenerate Random Seed", _buttonStyle, GUILayout.Height(Mathf.Round(fontSize * 1.9f))))
            {
                _dungeonGenerator.RegenerateRandomSeed();
            }

            GUILayout.EndArea();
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
                    new[] { "Consolas", "Segoe UI", "Menlo", "Arial" },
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

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = bodySize,
                font = _crispFont,
                fontStyle = FontStyle.Bold
            };
        }
    }
}