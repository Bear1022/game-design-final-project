#if UNITY_EDITOR
using System;
using NeonBreach.Audio;
using NeonBreach.Meta;
using NeonBreach.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonBreach.Editor
{
    /// <summary>
    /// 一鍵在目前開啟的 MainMenu.unity 自動建立 1920×1080 賽博青橙雙欄主選單、
    /// InputSystemUIInputModule EventSystem，並自動綁定 MainMenuController 所有欄位。
    /// </summary>
    public static class MainMenuQuickBuilder
    {
        private const string CanvasName = "Canvas_MainMenu";

        // 賽博青橙色票
        private static readonly Color BgDark = new Color(0.020f, 0.031f, 0.063f, 1f);        // #050810
        private static readonly Color PanelBg = new Color(0.039f, 0.059f, 0.102f, 0.90f);    // #0A0F1A
        private static readonly Color CardBg = new Color(0.055f, 0.086f, 0.149f, 0.95f);     // #0E1626
        private static readonly Color BtnBg = new Color(0.067f, 0.106f, 0.180f, 1f);         // #111B2E
        private static readonly Color StartBtnBg = new Color(0.039f, 0.141f, 0.200f, 1f);    // #0A2433
        private static readonly Color DangerBtnBg = new Color(0.165f, 0.055f, 0.086f, 1f);   // #2A0E16
        private static readonly Color InputBg = new Color(0.024f, 0.039f, 0.075f, 1f);       // #060A13
        private static readonly Color Cyan = new Color(0.000f, 0.941f, 1.000f, 1f);          // #00F0FF
        private static readonly Color CyanDim = new Color(0.122f, 0.431f, 0.549f, 1f);       // #1F6E8C
        private static readonly Color CyanShadow = new Color(0.000f, 0.231f, 0.302f, 0.9f);  // #003B4D
        private static readonly Color TextLight = new Color(0.902f, 0.969f, 1.000f, 1f);     // #E6F7FF
        private static readonly Color TextMuted = new Color(0.545f, 0.639f, 0.722f, 1f);     // #8BA3B8
        private static readonly Color Yellow = new Color(1.000f, 0.902f, 0.000f, 1f);        // #FFE600
        private static readonly Color Purple = new Color(0.702f, 0.533f, 1.000f, 1f);        // #B388FF
        private static readonly Color DangerRed = new Color(1.000f, 0.165f, 0.329f, 1f);     // #FF2A54

        private struct CardRefs
        {
            public MetaStatType StatType;
            public TMP_Text LevelText;
            public TMP_Text BonusText;
            public TMP_Text CostText;
            public Button UpgradeButton;
        }

        [MenuItem("Tools/NeonBreach/Build MainMenu UI")]
        public static void BuildMainMenuUI()
        {
            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!string.Equals(activeScene.name, "MainMenu", StringComparison.OrdinalIgnoreCase))
            {
                bool proceed = EditorUtility.DisplayDialog(
                    "確認目前場景",
                    $"目前開啟的場景是「{activeScene.name}」，並非 MainMenu。\n建議先雙擊打開 MainMenu.unity 再執行。\n\n確定要在目前場景建立 MainMenu UI 嗎？",
                    "確定建立",
                    "取消");
                if (!proceed) return;
            }

            TMP_FontAsset font = FindProjectChineseFont();

            SetupCamera();
            SetupEventSystem();
            SetupOptionalAudioManager();
            BuildCanvasAndBind(font);

            EditorSceneManager.MarkSceneDirty(activeScene);
            Debug.Log("[MainMenuQuickBuilder] MainMenu 雙欄賽博青橙 UI 建立並綁定完成！請按 Ctrl+S 存檔場景。");
        }

        private static void SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<Camera>();

            if (cam == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                camObj.transform.position = new Vector3(0f, 0f, -10f);
                cam = camObj.AddComponent<Camera>();
                cam.orthographic = true;
                camObj.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgDark;
            EditorUtility.SetDirty(cam);
        }

        private static void SetupEventSystem()
        {
            EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }

            // 移除舊版 StandaloneInputModule，強制使用 Unity 6 InputSystemUIInputModule
            StandaloneInputModule legacyModule = es.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                UnityEngine.Object.DestroyImmediate(legacyModule);
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            EditorUtility.SetDirty(es.gameObject);
        }

        private static void SetupOptionalAudioManager()
        {
            AudioManager existing = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
            if (existing != null) return;

            var audioObj = new GameObject("AudioManager");
            AudioManager manager = audioObj.AddComponent<AudioManager>();

            // 自動搜尋專案內的 BGM 音檔並綁定（找不到就安全留空）
            string[] bgmGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Project/Audio/BGM" });
            if (bgmGuids != null && bgmGuids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(bgmGuids[0]);
                AudioClip bgmClip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (bgmClip != null)
                {
                    var so = new SerializedObject(manager);
                    SerializedProperty bgmProp = so.FindProperty("bgmClip");
                    if (bgmProp != null)
                    {
                        bgmProp.objectReferenceValue = bgmClip;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            EditorUtility.SetDirty(audioObj);
        }

        private static void BuildCanvasAndBind(TMP_FontAsset font)
        {
            // 若已有舊的 Canvas_MainMenu 先清除再重建，避免重複堆疊
            GameObject oldCanvas = GameObject.Find(CanvasName);
            if (oldCanvas != null)
            {
                UnityEngine.Object.DestroyImmediate(oldCanvas);
            }

            // 1. 建立 Canvas_MainMenu
            var canvasObj = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            MainMenuController controller = canvasObj.AddComponent<MainMenuController>();

            // 全螢幕深色底板（避免看到裸露邊緣）
            GameObject backdrop = CreatePanel("Bg_Backdrop", canvasObj.transform, BgDark, false, Color.clear);
            StretchFull(backdrop.GetComponent<RectTransform>());
            backdrop.GetComponent<Image>().raycastTarget = false;

            // 2. 主雙欄容器 Panel_MainContainer
            GameObject container = CreateUIObject("Panel_MainContainer", canvasObj.transform);
            RectTransform containerRect = container.GetComponent<RectTransform>();
            StretchFull(containerRect, 84f, 84f, 56f, 56f);

            HorizontalLayoutGroup mainHlg = container.AddComponent<HorizontalLayoutGroup>();
            mainHlg.spacing = 44f;
            mainHlg.childAlignment = TextAnchor.MiddleCenter;
            mainHlg.childControlWidth = true;
            mainHlg.childControlHeight = true;
            mainHlg.childForceExpandWidth = false;
            mainHlg.childForceExpandHeight = true;

            // ==================== 左欄：標題 + 操作說明 + Seed/難度 + 開始/離開 ====================
            GameObject leftCol = CreateUIObject("Panel_MenuLeft", container.transform);
            LayoutElement leftLe = leftCol.AddComponent<LayoutElement>();
            leftLe.preferredWidth = 740f;
            leftLe.flexibleWidth = 0f;

            VerticalLayoutGroup leftVlg = leftCol.AddComponent<VerticalLayoutGroup>();
            leftVlg.spacing = 18f;
            leftVlg.childAlignment = TextAnchor.UpperLeft;
            leftVlg.childControlWidth = true;
            leftVlg.childControlHeight = false;
            leftVlg.childForceExpandWidth = true;
            leftVlg.childForceExpandHeight = false;

            // 標題
            TextMeshProUGUI mainTitle = CreateText("TitleText", leftCol.transform, "NEON BREACH", 66, FontStyles.Bold, Cyan, TextAlignmentOptions.Left, font, 78f);
            Shadow titleShadow = mainTitle.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = CyanShadow;
            titleShadow.effectDistance = new Vector2(3f, -3f);

            CreateText("SubtitleText", leftCol.transform, "霓虹突圍 // 2D 俯視角滑鼠槍線肉鴿", 20, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left, font, 30f);

            // 精簡操作說明盒
            GameObject controlsBox = CreatePanel("Box_Controls", leftCol.transform, PanelBg, true, CyanDim);
            SetHeight(controlsBox, 168f);
            VerticalLayoutGroup ctrlVlg = controlsBox.AddComponent<VerticalLayoutGroup>();
            ctrlVlg.padding = new RectOffset(22, 22, 16, 16);
            ctrlVlg.spacing = 8f;
            ctrlVlg.childControlWidth = true;
            ctrlVlg.childControlHeight = false;
            ctrlVlg.childForceExpandWidth = true;
            ctrlVlg.childForceExpandHeight = false;

            CreateText("ControlsHeader", controlsBox.transform, "操作說明", 22, FontStyles.Bold, Cyan, TextAlignmentOptions.Left, font, 30f);
            TextMeshProUGUI ctrlBody = CreateText(
                "ControlsBody",
                controlsBox.transform,
                "<color=#FFE600>WASD</color> 移動　　<color=#FFE600>滑鼠 / 左鍵</color> 360° 雷射瞄準射擊\n" +
                "<color=#FFE600>E</color> 互動（拾取 / 開門 / 撤離）　　<color=#39FF14>Q</color> 使用急救包\n" +
                "<color=#FFE600>Esc</color> 暫停選單　　<color=#00F0FF>F1</color> 演算法透視（A* / FSM / BFS）",
                18,
                FontStyles.Normal,
                TextLight,
                TextAlignmentOptions.Left,
                font,
                96f);
            ctrlBody.lineSpacing = 10f;

            // 出擊設定盒（Seed + 難度）
            GameObject deployBox = CreatePanel("Box_RunConfig", leftCol.transform, PanelBg, true, CyanDim);
            SetHeight(deployBox, 266f);
            VerticalLayoutGroup deployVlg = deployBox.AddComponent<VerticalLayoutGroup>();
            deployVlg.padding = new RectOffset(22, 22, 18, 18);
            deployVlg.spacing = 16f;
            deployVlg.childControlWidth = true;
            deployVlg.childControlHeight = false;
            deployVlg.childForceExpandWidth = true;
            deployVlg.childForceExpandHeight = false;

            CreateText("DeployHeader", deployBox.transform, "出擊設定", 22, FontStyles.Bold, Cyan, TextAlignmentOptions.Left, font, 30f);

            // Seed 橫排
            GameObject seedRow = CreateUIObject("Row_Seed", deployBox.transform);
            SetHeight(seedRow, 54f);
            HorizontalLayoutGroup seedHlg = seedRow.AddComponent<HorizontalLayoutGroup>();
            seedHlg.spacing = 12f;
            seedHlg.childControlWidth = true;
            seedHlg.childControlHeight = true;
            seedHlg.childForceExpandWidth = false;
            seedHlg.childForceExpandHeight = true;

            TMP_InputField seedInput = CreateInputField("SeedInputField", seedRow.transform, "自訂 Seed（留空＝隨機）", font);
            LayoutElement seedLe = seedInput.gameObject.AddComponent<LayoutElement>();
            seedLe.flexibleWidth = 1f;

            Button randomSeedBtn = CreateButton("Btn_RandomSeed", seedRow.transform, "隨機", 22, FontStyles.Bold, TextLight, BtnBg, CyanDim, font);
            LayoutElement randLe = randomSeedBtn.gameObject.AddComponent<LayoutElement>();
            randLe.preferredWidth = 112f;

            // 難度 3 顆按鈕橫排
            GameObject diffRow = CreateUIObject("Row_Difficulty", deployBox.transform);
            SetHeight(diffRow, 54f);
            HorizontalLayoutGroup diffHlg = diffRow.AddComponent<HorizontalLayoutGroup>();
            diffHlg.spacing = 14f;
            diffHlg.childControlWidth = true;
            diffHlg.childControlHeight = true;
            diffHlg.childForceExpandWidth = true;
            diffHlg.childForceExpandHeight = true;

            Button easyBtn = CreateButton("Btn_Easy", diffRow.transform, "Easy 輕鬆", 21, FontStyles.Bold, TextLight, BtnBg, CyanDim, font);
            Button normalBtn = CreateButton("Btn_Normal", diffRow.transform, "Normal 標準", 21, FontStyles.Bold, TextLight, BtnBg, Cyan, font);
            Button hardBtn = CreateButton("Btn_Hard", diffRow.transform, "Hard 高危", 21, FontStyles.Bold, TextLight, BtnBg, CyanDim, font);

            TextMeshProUGUI diffInfoText = CreateText("DifficultyInfoText", deployBox.transform, "難度：Normal（障礙物密度 22%）", 19, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left, font, 30f);

            // 主操作按鈕：開始突圍 / 離開遊戲
            Button startBtn = CreateButton("Btn_StartGame", leftCol.transform, "開始突圍", 30, FontStyles.Bold, Cyan, StartBtnBg, Cyan, font);
            SetHeight(startBtn.gameObject, 76f);

            Button quitBtn = CreateButton("Btn_QuitGame", leftCol.transform, "離開遊戲", 22, FontStyles.Normal, TextMuted, PanelBg, CyanDim, font);
            SetHeight(quitBtn.gameObject, 52f);

            // ==================== 右欄：局外永久強化商店（2×2 卡片 + 重置存檔） ====================
            GameObject rightCol = CreatePanel("Panel_MetaUpgrades", container.transform, PanelBg, true, CyanDim);
            LayoutElement rightLe = rightCol.AddComponent<LayoutElement>();
            rightLe.preferredWidth = 960f;
            rightLe.flexibleWidth = 1f;

            VerticalLayoutGroup rightVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rightVlg.padding = new RectOffset(28, 28, 26, 26);
            rightVlg.spacing = 20f;
            rightVlg.childControlWidth = true;
            rightVlg.childControlHeight = false;
            rightVlg.childForceExpandWidth = true;
            rightVlg.childForceExpandHeight = false;

            // 頂部標題與總碎片列
            GameObject currencyHeader = CreateUIObject("Header_Currency", rightCol.transform);
            SetHeight(currencyHeader, 52f);
            HorizontalLayoutGroup curHlg = currencyHeader.AddComponent<HorizontalLayoutGroup>();
            curHlg.spacing = 12f;
            curHlg.childAlignment = TextAnchor.MiddleLeft;
            curHlg.childControlWidth = true;
            curHlg.childControlHeight = true;
            curHlg.childForceExpandWidth = false;
            curHlg.childForceExpandHeight = true;

            TextMeshProUGUI shopTitle = CreateText("ShopTitle", currencyHeader.transform, "局外強化模組", 30, FontStyles.Bold, TextLight, TextAlignmentOptions.MidlineLeft, font, 52f);
            LayoutElement shopTitleLe = shopTitle.gameObject.AddComponent<LayoutElement>();
            shopTitleLe.flexibleWidth = 1f;

            // 紫色幾何菱形碎片圖示（對齊遊戲內掉落碎片造型）
            GameObject shardDiamondWrap = CreateUIObject("ShardIconWrap", currencyHeader.transform);
            LayoutElement diamondWrapLe = shardDiamondWrap.AddComponent<LayoutElement>();
            diamondWrapLe.preferredWidth = 34f;
            CreateDiamondIcon("ShardIcon", shardDiamondWrap.transform, 22f, Purple);

            TextMeshProUGUI shardLabel = CreateText("ShardLabel", currencyHeader.transform, "異質碎片：", 22, FontStyles.Normal, Purple, TextAlignmentOptions.MidlineRight, font, 52f);
            LayoutElement shardLabelLe = shardLabel.gameObject.AddComponent<LayoutElement>();
            shardLabelLe.preferredWidth = 120f;

            TextMeshProUGUI totalShardsText = CreateText("TotalShardsText", currencyHeader.transform, "0", 30, FontStyles.Bold, Purple, TextAlignmentOptions.MidlineRight, font, 52f);
            LayoutElement totalShardsLe = totalShardsText.gameObject.AddComponent<LayoutElement>();
            totalShardsLe.preferredWidth = 96f;

            // 4 項升級卡片 2×2 Grid
            GameObject cardsGrid = CreateUIObject("Grid_MetaCards", rightCol.transform);
            SetHeight(cardsGrid, 550f);
            GridLayoutGroup grid = cardsGrid.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(436f, 260f);
            grid.spacing = new Vector2(24f, 24f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            CardRefs[] cards = new CardRefs[4];
            cards[0] = CreateMetaCard("Card_HP", cardsGrid.transform, MetaStatType.HP, "裝甲強化", "生命上限：100（+0）", font);
            cards[1] = CreateMetaCard("Card_Damage", cardsGrid.transform, MetaStatType.Damage, "火力強化", "基礎傷害：20（+0）", font);
            cards[2] = CreateMetaCard("Card_Speed", cardsGrid.transform, MetaStatType.Speed, "敏捷強化", "移動速度：6.0（+0.0）", font);
            cards[3] = CreateMetaCard("Card_Medkit", cardsGrid.transform, MetaStatType.Medkit, "戰術補給", "補血 35 / 開場補包 x1", font);

            // 底部右對齊「重置存檔」列
            GameObject footerRow = CreateUIObject("Footer_Shop", rightCol.transform);
            SetHeight(footerRow, 50f);
            HorizontalLayoutGroup footHlg = footerRow.AddComponent<HorizontalLayoutGroup>();
            footHlg.childAlignment = TextAnchor.MiddleRight;
            footHlg.childControlWidth = true;
            footHlg.childControlHeight = true;
            footHlg.childForceExpandWidth = false;
            footHlg.childForceExpandHeight = true;

            TextMeshProUGUI saveHint = CreateText("SaveHintText", footerRow.transform, "強化進度自動儲存於 save.json", 17, FontStyles.Normal, TextMuted, TextAlignmentOptions.MidlineLeft, font, 50f);
            LayoutElement hintLe = saveHint.gameObject.AddComponent<LayoutElement>();
            hintLe.flexibleWidth = 1f;

            Button resetSaveBtn = CreateButton("Btn_ResetSave", footerRow.transform, "重置存檔", 20, FontStyles.Bold, DangerRed, DangerBtnBg, DangerRed, font);
            LayoutElement resetLe = resetSaveBtn.gameObject.AddComponent<LayoutElement>();
            resetLe.preferredWidth = 176f;

            // ==================== SerializedObject 自動綁定 MainMenuController ====================
            var so = new SerializedObject(controller);
            SetProp(so, "gameplaySceneName", "Gameplay");
            SetObjProp(so, "seedInputField", seedInput);
            SetObjProp(so, "randomSeedButton", randomSeedBtn);
            SetObjProp(so, "easyButton", easyBtn);
            SetObjProp(so, "normalButton", normalBtn);
            SetObjProp(so, "hardButton", hardBtn);
            SetObjProp(so, "difficultyInfoText", diffInfoText);
            SetObjProp(so, "startGameButton", startBtn);
            SetObjProp(so, "quitGameButton", quitBtn);
            SetObjProp(so, "totalShardsText", totalShardsText);
            SetObjProp(so, "resetSaveButton", resetSaveBtn);

            SerializedProperty metaRowsProp = so.FindProperty("metaRows");
            if (metaRowsProp != null)
            {
                metaRowsProp.arraySize = cards.Length;
                for (int i = 0; i < cards.Length; i++)
                {
                    SerializedProperty rowProp = metaRowsProp.GetArrayElementAtIndex(i);
                    rowProp.FindPropertyRelative("statType").enumValueIndex = (int)cards[i].StatType;
                    rowProp.FindPropertyRelative("levelText").objectReferenceValue = cards[i].LevelText;
                    rowProp.FindPropertyRelative("bonusText").objectReferenceValue = cards[i].BonusText;
                    rowProp.FindPropertyRelative("costText").objectReferenceValue = cards[i].CostText;
                    rowProp.FindPropertyRelative("upgradeButton").objectReferenceValue = cards[i].UpgradeButton;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            Selection.activeGameObject = canvasObj;
        }

        private static CardRefs CreateMetaCard(
            string name,
            Transform parent,
            MetaStatType statType,
            string title,
            string defaultBonus,
            TMP_FontAsset font)
        {
            GameObject card = CreatePanel(name, parent, CardBg, true, CyanDim);
            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(22, 22, 20, 20);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 上列：名稱 + 等級
            GameObject topRow = CreateUIObject("TopRow", card.transform);
            SetHeight(topRow, 38f);
            HorizontalLayoutGroup topHlg = topRow.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 8f;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = true;

            TextMeshProUGUI nameTxt = CreateText("CardName", topRow.transform, title, 25, FontStyles.Bold, Cyan, TextAlignmentOptions.MidlineLeft, font, 38f);
            LayoutElement nameLe = nameTxt.gameObject.AddComponent<LayoutElement>();
            nameLe.flexibleWidth = 1f;

            TextMeshProUGUI levelTxt = CreateText("LevelText", topRow.transform, "Lv.0 / 5", 22, FontStyles.Bold, Yellow, TextAlignmentOptions.MidlineRight, font, 38f);
            LayoutElement lvLe = levelTxt.gameObject.AddComponent<LayoutElement>();
            lvLe.preferredWidth = 110f;

            // 中段：數值加成
            TextMeshProUGUI bonusTxt = CreateText("BonusText", card.transform, defaultBonus, 20, FontStyles.Normal, TextLight, TextAlignmentOptions.TopLeft, font, 94f);
            bonusTxt.lineSpacing = 6f;

            // 下列：費用 + 升級按鈕
            GameObject bottomRow = CreateUIObject("BottomRow", card.transform);
            SetHeight(bottomRow, 52f);
            HorizontalLayoutGroup botHlg = bottomRow.AddComponent<HorizontalLayoutGroup>();
            botHlg.spacing = 10f;
            botHlg.childAlignment = TextAnchor.MiddleLeft;
            botHlg.childControlWidth = true;
            botHlg.childControlHeight = true;
            botHlg.childForceExpandWidth = false;
            botHlg.childForceExpandHeight = true;

            GameObject costDiamondWrap = CreateUIObject("CostIconWrap", bottomRow.transform);
            LayoutElement cdLe = costDiamondWrap.AddComponent<LayoutElement>();
            cdLe.preferredWidth = 24f;
            CreateDiamondIcon("CostIcon", costDiamondWrap.transform, 16f, Purple);

            TextMeshProUGUI costTxt = CreateText("CostText", bottomRow.transform, "10", 23, FontStyles.Bold, Purple, TextAlignmentOptions.MidlineLeft, font, 52f);
            LayoutElement costLe = costTxt.gameObject.AddComponent<LayoutElement>();
            costLe.flexibleWidth = 1f;

            Button upgradeBtn = CreateButton("UpgradeButton", bottomRow.transform, "升級", 22, FontStyles.Bold, TextLight, StartBtnBg, Cyan, font);
            LayoutElement upgLe = upgradeBtn.gameObject.AddComponent<LayoutElement>();
            upgLe.preferredWidth = 136f;

            // 碎片不足或滿級時按鈕明顯變灰不可點
            ColorBlock cb = upgradeBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.disabledColor = new Color(0.35f, 0.38f, 0.44f, 0.45f);
            upgradeBtn.colors = cb;

            return new CardRefs
            {
                StatType = statType,
                LevelText = levelTxt,
                BonusText = bonusTxt,
                CostText = costTxt,
                UpgradeButton = upgradeBtn
            };
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, string placeholderStr, TMP_FontAsset font)
        {
            GameObject root = CreatePanel(name, parent, InputBg, true, CyanDim);
            TMP_InputField input = root.AddComponent<TMP_InputField>();
            input.targetGraphic = root.GetComponent<Image>();

            GameObject textArea = CreateUIObject("Text Area", root.transform);
            RectTransform areaRect = textArea.GetComponent<RectTransform>();
            StretchFull(areaRect, 14f, 14f, 6f, 6f);
            textArea.AddComponent<RectMask2D>();

            TextMeshProUGUI placeholder = CreateText("Placeholder", textArea.transform, placeholderStr, 20, FontStyles.Normal, TextMuted, TextAlignmentOptions.MidlineLeft, font, 0f);
            StretchFull(placeholder.rectTransform);
            placeholder.raycastTarget = false;

            TextMeshProUGUI textComp = CreateText("Text", textArea.transform, string.Empty, 22, FontStyles.Bold, TextLight, TextAlignmentOptions.MidlineLeft, font, 0f);
            StretchFull(textComp.rectTransform);
            textComp.raycastTarget = false;

            input.textViewport = areaRect;
            input.textComponent = textComp;
            input.placeholder = placeholder;
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.caretColor = Cyan;
            input.selectionColor = new Color(0f, 0.94f, 1f, 0.3f);
            if (font != null) input.fontAsset = font;
            input.pointSize = 22f;

            return input;
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            string label,
            int fontSize,
            FontStyles style,
            Color textColor,
            Color bgColor,
            Color outlineColor,
            TMP_FontAsset font)
        {
            GameObject btnObj = CreatePanel(name, parent, bgColor, true, outlineColor);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnObj.GetComponent<Image>();

            TextMeshProUGUI txt = CreateText("Label", btnObj.transform, label, fontSize, style, textColor, TextAlignmentOptions.Center, font, 0f);
            StretchFull(txt.rectTransform, 8f, 8f, 4f, 4f);
            txt.raycastTarget = false;

            return btn;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color bgColor, bool addOutline, Color outlineColor)
        {
            GameObject obj = CreateUIObject(name, parent);
            Image img = obj.AddComponent<Image>();
            img.sprite = null;
            img.color = bgColor;

            if (addOutline)
            {
                Outline outline = obj.AddComponent<Outline>();
                outline.effectColor = outlineColor;
                outline.effectDistance = new Vector2(2f, -2f);
            }

            return obj;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment,
            TMP_FontAsset font,
            float height)
        {
            GameObject obj = CreateUIObject(name, parent);
            if (height > 0f) SetHeight(obj, height);

            TextMeshProUGUI txt = obj.AddComponent<TextMeshProUGUI>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.textWrappingMode = TextWrappingModes.Normal;
            if (font != null) txt.font = font;

            return txt;
        }

        private static void CreateDiamondIcon(string name, Transform parent, float size, Color color)
        {
            GameObject icon = CreateUIObject(name, parent);
            RectTransform rt = icon.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);

            Image img = icon.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static void StretchFull(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetHeight(GameObject obj, float height)
        {
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
        }

        private static void SetProp(SerializedObject so, string propName, string value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.stringValue = value;
        }

        private static void SetObjProp(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static TMP_FontAsset FindProjectChineseFont()
        {
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/_Project" });
            TMP_FontAsset fallbackFirst = null;

            if (guids != null)
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                    if (asset == null) continue;

                    fallbackFirst ??= asset;
                    string lower = path.ToLowerInvariant();
                    if (lower.Contains("noto") || lower.Contains("tc") || lower.Contains("msjh") || lower.Contains("cubic") || lower.Contains("cjk"))
                    {
                        Debug.Log($"[MainMenuQuickBuilder] 自動套用繁體中文字體：{path}");
                        return asset;
                    }
                }
            }

            if (fallbackFirst != null)
            {
                Debug.Log($"[MainMenuQuickBuilder] 自動套用專案字體：{AssetDatabase.GetAssetPath(fallbackFirst)}");
                return fallbackFirst;
            }

            Debug.LogWarning("[MainMenuQuickBuilder] 在 Assets/_Project 底下找不到自訂繁中 TMP_FontAsset，暫用 TMP 預設字體；若中文變方塊請至 Project Settings > TextMesh Pro > Settings 指定中文字體。");
            return TMP_Settings.defaultFontAsset;
        }
    }
}
#endif