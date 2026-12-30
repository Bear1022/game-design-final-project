using System.Collections.Generic;
using NeonBreach.Core;
using NeonBreach.Meta;
using NeonBreach.Player;
using NeonBreach.Upgrade;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonBreach.UI
{
    /// <summary>
    /// Step 5 專用暫時驗收 UI：在 UpgradeSelect / Paused / Win / GameOver 顯示選卡、結算與局外升級測試面板。
    /// Step 6 實作正式 uGUI Canvas 後直接關閉或移除此元件即可。
    /// </summary>
    public class Step5FlowTestOverlay : MonoBehaviour
    {
        private GameFlowManager _gameFlow;
        private RogueliteUpgradeManager _upgradeManager;
        private PlayerStats _playerStats;

        private int _lastStyledHeight = -1;
        private Font _font;
        private Texture2D _backdropTex;
        private Texture2D _panelBgTex;
        private Texture2D _cardBgTex;
        private Texture2D _accentTex;
        private GUIStyle _panelStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _centerStyle;
        private GUIStyle _buttonStyle;

        private void OnDestroy()
        {
            if (_backdropTex != null) Destroy(_backdropTex);
            if (_panelBgTex != null) Destroy(_panelBgTex);
            if (_cardBgTex != null) Destroy(_cardBgTex);
            if (_accentTex != null) Destroy(_accentTex);
            if (_font != null) Destroy(_font);
        }

        private void Update()
        {
            CacheRefs();
            if (_gameFlow == null || _upgradeManager == null) return;

            // UpgradeSelect 支援鍵盤 1 / 2 / 3 快速選卡
            if (_gameFlow.CurrentState == GameState.UpgradeSelect && Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) _upgradeManager.SelectUpgrade(0);
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) _upgradeManager.SelectUpgrade(1);
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) _upgradeManager.SelectUpgrade(2);
            }
        }

        private void OnGUI()
        {
            CacheRefs();
            if (_gameFlow == null) return;

            GameState state = _gameFlow.CurrentState;
            if (state == GameState.Playing || state == GameState.MainMenu) return;

            EnsureStyles();

            // 半透明全螢幕壓暗遮罩
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _backdropTex);

            switch (state)
            {
                case GameState.UpgradeSelect:
                    DrawUpgradeSelectOverlay();
                    break;
                case GameState.Paused:
                    DrawPauseAndMetaOverlay();
                    break;
                case GameState.Win:
                    DrawSettlementOverlay(true);
                    break;
                case GameState.GameOver:
                    DrawSettlementOverlay(false);
                    break;
            }
        }

        private void DrawUpgradeSelectOverlay()
        {
            if (_upgradeManager == null) return;

            IReadOnlyList<UpgradeData> options = _upgradeManager.CurrentOptions;
            int count = options.Count;
            if (count == 0) return;

            float panelW = Mathf.Min(Screen.width - 40f, 860f);
            float panelH = Mathf.Min(Screen.height - 60f, 410f);
            Rect panelRect = CenteredRect(panelW, panelH);

            DrawFramedPanel(panelRect);

            GUILayout.BeginArea(Inset(panelRect, 20f));
            GUILayout.Label("<b><color=#00F5D4>能源核心吸收完成 — 選擇一項戰術強化（點擊或按 1 / 2 / 3）</color></b>", _titleStyle);
            GUILayout.Space(16f);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < count; i++)
            {
                UpgradeData upg = options[i];
                GUILayout.BeginVertical(_cardStyle, GUILayout.ExpandHeight(true));
                GUILayout.Space(8f);
                GUILayout.Label($"<b><color=#FFE600>[{i + 1}] {upg.title}</color></b>", _centerStyle);
                GUILayout.Space(8f);
                GUILayout.Label($"<color=#00FFAA>{upg.upgradeType} +{upg.value}</color>", _centerStyle);
                GUILayout.Space(10f);
                GUILayout.Label(upg.description, _bodyStyle);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button($"選擇 [{i + 1}]", _buttonStyle, GUILayout.Height(40f)))
                {
                    _upgradeManager.SelectUpgrade(i);
                }
                GUILayout.Space(6f);
                GUILayout.EndVertical();

                if (i < count - 1) GUILayout.Space(14f);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawPauseAndMetaOverlay()
        {
            float panelW = Mathf.Min(Screen.width - 40f, 680f);
            float panelH = Mathf.Min(Screen.height - 40f, 590f);
            Rect panelRect = CenteredRect(panelW, panelH);

            DrawFramedPanel(panelRect);

            GUILayout.BeginArea(Inset(panelRect, 22f));
            GUILayout.Label("<b><color=#00F5D4>遊戲暫停（按 Esc 繼續）</color></b>", _titleStyle);
            GUILayout.Space(10f);

            DrawCurrentPlayerStatsLine();
            GUILayout.Space(12f);

            DrawMetaTestSection();
            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("繼續遊戲 (Esc)", _buttonStyle, GUILayout.Height(40f)))
            {
                _gameFlow.ResumeGame();
            }
            GUILayout.Space(10f);
            if (GUILayout.Button("重新開始本局", _buttonStyle, GUILayout.Height(40f)))
            {
                _gameFlow.RestartRun();
            }
            GUILayout.Space(10f);
            if (GUILayout.Button("返回主選單", _buttonStyle, GUILayout.Height(40f)))
            {
                _gameFlow.ReturnToMainMenu();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawSettlementOverlay(bool isWin)
        {
            float panelW = Mathf.Min(Screen.width - 40f, 700f);
            float panelH = Mathf.Min(Screen.height - 40f, 640f);
            Rect panelRect = CenteredRect(panelW, panelH);

            DrawFramedPanel(panelRect);

            RunSettlementResult r = _gameFlow.LastSettlement;
            string header = isWin
                ? "<b><color=#00FFAA>ESCAPED — 逃生成功！</color></b>"
                : "<b><color=#FF4D6D>SIGNAL LOST — 任務失敗</color></b>";

            GUILayout.BeginArea(Inset(panelRect, 22f));
            GUILayout.Label(header, _titleStyle);
            GUILayout.Space(10f);

            GUILayout.Label($"本局拾取異質碎片：<b>{r.collectedShards}</b>", _bodyStyle);
            GUILayout.Label(
                isWin
                    ? $"結算規則（勝利 100% + {MetaProgressionService.WinBonusShards} 獎勵）：<b><color=#00FFAA>+{r.keptShards} + {r.winBonusShards} = +{r.totalEarnedShards}</color></b>"
                    : $"結算規則（失敗保留 50% 無條件進位）：<b><color=#FFE600>+{r.keptShards}</color></b>",
                _bodyStyle);
            GUILayout.Label($"目前局外總碎片：<b><color=#B388FF>{MetaProgressionService.TotalShards}</color></b>", _bodyStyle);

            GUILayout.Space(10f);
            DrawCurrentPlayerStatsLine();
            GUILayout.Space(12f);

            DrawMetaTestSection();
            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("套用強化並重開一局", _buttonStyle, GUILayout.Height(42f)))
            {
                _gameFlow.RestartRun();
            }
            GUILayout.Space(12f);
            if (GUILayout.Button("返回主選單", _buttonStyle, GUILayout.Height(42f)))
            {
                _gameFlow.ReturnToMainMenu();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawCurrentPlayerStatsLine()
        {
            if (_playerStats == null) return;
            GUILayout.Label(
                $"目前屬性：HP {_playerStats.MaxHP} | DMG {_playerStats.Damage} | SPD {_playerStats.MoveSpeed:F1} | " +
                $"FireRate {_playerStats.FireRate:F1} | Bullets {_playerStats.ProjectileCount} | " +
                $"Pierce {_playerStats.PierceCount} | Bounce {_playerStats.BounceCount}",
                _bodyStyle);
        }

        private void DrawMetaTestSection()
        {
            GUILayout.Label($"<b><color=#B388FF>局外永久強化測試（save.json）</color></b>  |  總碎片：<b>{MetaProgressionService.TotalShards}</b>", _bodyStyle);
            GUILayout.Label($"<color=#94A3B8>存檔路徑：{MetaProgressionService.SaveFilePath}</color>", _bodyStyle);
            GUILayout.Space(6f);

            DrawMetaStatRow(MetaStatType.HP, $"生命強化（MaxHP={MetaProgressionService.TotalMaxHP}）");
            DrawMetaStatRow(MetaStatType.Damage, $"火力強化（DMG={MetaProgressionService.TotalDamage}）");
            DrawMetaStatRow(MetaStatType.Speed, $"機動強化（SPD={MetaProgressionService.TotalMoveSpeed:F1}）");
            DrawMetaStatRow(MetaStatType.Medkit, $"醫療強化（補血={MetaProgressionService.TotalMedkitHeal} / 開場補包={MetaProgressionService.StartingMedkitCount}）");

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("[測試] +50 碎片", _buttonStyle, GUILayout.Height(30f)))
            {
                MetaProgressionService.AddShards(50);
            }
            GUILayout.Space(10f);
            if (GUILayout.Button("[測試] 重置存檔 ResetSave", _buttonStyle, GUILayout.Height(30f)))
            {
                MetaProgressionService.ResetSave();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawMetaStatRow(MetaStatType stat, string label)
        {
            int lv = MetaProgressionService.GetLevel(stat);
            int cost = MetaProgressionService.GetNextCost(stat);
            bool canUpgrade = MetaProgressionService.CanUpgrade(stat);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}  Lv.{lv}/{MetaProgressionService.MaxLevel}", _bodyStyle, GUILayout.ExpandWidth(true));

            GUI.enabled = canUpgrade;
            string btnText = cost > 0 ? $"升級 (-{cost})" : "MAX";
            if (GUILayout.Button(btnText, _buttonStyle, GUILayout.Width(120f), GUILayout.Height(28f)))
            {
                MetaProgressionService.TryUpgrade(stat);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawFramedPanel(Rect rect)
        {
            GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), _accentTex);
            GUI.Box(rect, GUIContent.none, _panelStyle);
        }

        private static Rect CenteredRect(float w, float h)
        {
            return new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f), w, h);
        }

        private static Rect Inset(Rect r, float pad)
        {
            return new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
        }

        private void CacheRefs()
        {
            if (_gameFlow == null) _gameFlow = FindFirstObjectByType<GameFlowManager>();
            if (_upgradeManager == null) _upgradeManager = FindFirstObjectByType<RogueliteUpgradeManager>();
            if (_playerStats == null) _playerStats = FindFirstObjectByType<PlayerStats>();
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null && _lastStyledHeight == Screen.height) return;
            _lastStyledHeight = Screen.height;

            int bodySize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.017f), 15, 20);
            int titleSize = bodySize + 4;

            if (_font == null)
            {
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft JhengHei", "PingFang TC", "Segoe UI", "Arial" },
                    bodySize);
            }

            _backdropTex ??= MakeSolidTex(new Color(0f, 0f, 0f, 0.72f));
            _panelBgTex ??= MakeSolidTex(new Color(0.04f, 0.06f, 0.11f, 0.96f));
            _cardBgTex ??= MakeSolidTex(new Color(0.08f, 0.11f, 0.19f, 0.98f));
            _accentTex ??= MakeSolidTex(new Color(0.00f, 0.96f, 0.83f, 0.75f));

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelBgTex;

            _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 12, 12) };
            _cardStyle.normal.background = _cardBgTex;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = titleSize,
                font = _font,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = Color.white;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                richText = true,
                fontSize = bodySize,
                font = _font,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.92f, 0.96f, 1f, 1f);

            _centerStyle = new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = bodySize,
                font = _font,
                fontStyle = FontStyle.Bold
            };
        }

        private static Texture2D MakeSolidTex(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
    }
}