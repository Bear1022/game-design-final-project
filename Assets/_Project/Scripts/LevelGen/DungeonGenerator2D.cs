using System;
using System.Collections.Generic;
using NeonBreach.Core;
using NeonBreach.Inventory;
using UnityEngine;

namespace NeonBreach.LevelGen
{
    /// <summary>
    /// 雙區地牢生成器（預設 24×18、中牆單一隔離門、兩階段 BFS/DAG 驗證與保底）。
    /// 未指定 Prefab 時自動生成白盒色塊與互動元件。
    /// </summary>
    public class DungeonGenerator2D : MonoBehaviour
    {
        private const string GeneratedRootName = "_GeneratedDungeon";
        private const string ObstacleLayerName = "Obstacle";
        private const string InteractableLayerName = "Interactable";

        [Header("地圖參數")]
        [SerializeField, Min(10)] private int width = 24;
        [SerializeField, Min(8)] private int height = 18;
        [SerializeField, Min(0.5f)] private float cellSize = 1.2f;
        [SerializeField, Range(0f, 0.55f)] private float obstacleRate = 0.22f;
        [SerializeField] private int seed = 1403;
        [SerializeField, Min(1)] private int maxAttempts = 30;
        [SerializeField] private bool generateOnStart = true;

        [Header("物品資料（Step 4 互動整合）")]
        [SerializeField] private ItemData keycardItemData;
        [SerializeField] private ItemData energyCoreItemData;
        [SerializeField] private ItemData medkitItemData;

        [Header("可選 Prefab（留空則自動生成白盒色塊）")]
        [SerializeField] private GameObject floorPrefab;
        [SerializeField] private GameObject wallPrefab;
        [SerializeField] private GameObject obstaclePrefab;
        [SerializeField] private GameObject gatePrefab;
        [SerializeField] private GameObject startMarkerPrefab;
        [SerializeField] private GameObject keycardPrefab;
        [SerializeField] private GameObject energyCorePrefab;
        [SerializeField] private GameObject medkitPrefab;
        [SerializeField] private GameObject exitPortalPrefab;

        [Header("白盒配色（賽博青橙色票）")]
        [SerializeField] private Color floorZoneAColor = new Color(0.08f, 0.10f, 0.15f, 1f);
        [SerializeField] private Color floorZoneBColor = new Color(0.11f, 0.08f, 0.16f, 1f);
        [SerializeField] private Color wallColor = new Color(0.17f, 0.21f, 0.29f, 1f);
        [SerializeField] private Color obstacleColor = new Color(0.24f, 0.30f, 0.42f, 1f);
        [SerializeField] private Color gateColor = new Color(1.00f, 0.30f, 0.43f, 1f);
        [SerializeField] private Color startColor = new Color(0.00f, 0.96f, 0.83f, 1f);
        [SerializeField] private Color keycardColor = new Color(1.00f, 0.902f, 0.00f, 1f);
        [SerializeField] private Color energyCoreColor = new Color(0.00f, 1.00f, 0.667f, 1f);
        [SerializeField] private Color medkitColor = new Color(0.224f, 1.00f, 0.078f, 1f);
        [SerializeField] private Color exitColor = new Color(0.290f, 0.333f, 0.408f, 1f);

        public event Action<GridMapData> OnLevelGenerated;

        public GridMapData CurrentMap { get; private set; }
        public LevelValidationResult LastValidation { get; private set; }
        public int Seed { get => seed; set => seed = value; }
        public int AttemptsUsed { get; private set; }
        public bool UsedFallback { get; private set; }
        public GameObject LockedGateObject { get; private set; }
        public GameObject ExitPortalObject { get; private set; }

        private Texture2D _whiteBoxTexture;
        private Sprite _whiteBoxSprite;
        private bool _warnedMissingObstacleLayer;
        private bool _warnedMissingInteractableLayer;

        private void Start()
        {
            if (!generateOnStart) return;

            int targetSeed = seed;
            if (RunConfig.HasOverride)
            {
                obstacleRate = RunConfig.ObstacleRate;
                targetSeed = RunConfig.UseCustomSeed
                    ? RunConfig.CustomSeed
                    : (Guid.NewGuid().GetHashCode() & 0x7FFFFFFF);
            }

            GenerateDungeon(targetSeed);
        }

        private void OnDestroy()
        {
            ReleaseWhiteBoxAssets();
        }

        [ContextMenu("Regenerate Dungeon (Current Seed)")]
        public void RegenerateCurrentSeed()
        {
            GenerateDungeon(seed);
        }

        [ContextMenu("Regenerate Dungeon (Random Seed)")]
        public void RegenerateRandomSeed()
        {
            int newSeed = Guid.NewGuid().GetHashCode() & 0x7FFFFFFF;
            GenerateDungeon(newSeed);
        }

        [ContextMenu("Validate Current Dungeon")]
        public void ValidateCurrentDungeon()
        {
            if (CurrentMap == null)
            {
                Debug.LogWarning("[DungeonGenerator2D] 尚未生成地圖，請先執行 Regenerate Dungeon。");
                return;
            }

            LastValidation = LevelValidator.Validate(CurrentMap);
            Debug.Log(LastValidation.ToLogString(seed, AttemptsUsed, UsedFallback));
        }

        public GridMapData GenerateDungeon(int targetSeed)
        {
            seed = targetSeed;
            width = Mathf.Max(10, width);
            height = Mathf.Max(8, height);
            cellSize = Mathf.Max(0.5f, cellSize);

            int splitX = Mathf.Clamp(width / 2, 4, width - 5);
            Vector2 origin = new Vector2(-width * cellSize * 0.5f, -height * cellSize * 0.5f);

            var rng = new System.Random(seed);
            GridMapData validMap = null;
            LevelValidationResult validation = default;
            AttemptsUsed = 0;
            UsedFallback = false;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                AttemptsUsed = attempt;
                GridMapData candidate = BuildCandidateMap(rng, splitX, origin);
                validation = LevelValidator.Validate(candidate);

                if (validation.isValid)
                {
                    validMap = candidate;
                    break;
                }
            }

            if (validMap == null)
            {
                UsedFallback = true;
                validMap = BuildFallbackMap(splitX, origin);
                validation = LevelValidator.Validate(validMap);
            }

            CurrentMap = validMap;
            LastValidation = validation;

            RebuildVisuals(CurrentMap);
            Debug.Log(LastValidation.ToLogString(seed, AttemptsUsed, UsedFallback));

            OnLevelGenerated?.Invoke(CurrentMap);
            return CurrentMap;
        }

        private GridMapData BuildCandidateMap(System.Random rng, int splitX, Vector2 origin)
        {
            var map = new GridMapData(width, height, cellSize, splitX, origin, seed);

            for (int x = 0; x < width; x++)
            {
                map.blocked[x, 0] = true;
                map.blocked[x, height - 1] = true;
            }

            for (int y = 0; y < height; y++)
            {
                map.blocked[0, y] = true;
                map.blocked[width - 1, y] = true;
                map.blocked[splitX, y] = true;
            }

            int gateY = rng.Next(2, height - 2);
            map.gateCell = new Vector2Int(splitX, gateY);
            map.blocked[splitX, gateY] = false;
            map.isGateOpen = false;

            var reservedClear = new HashSet<Vector2Int>
            {
                new Vector2Int(splitX - 1, gateY),
                new Vector2Int(splitX + 1, gateY)
            };

            for (int x = 1; x < width - 1; x++)
            {
                if (x == splitX) continue;

                for (int y = 1; y < height - 1; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (reservedClear.Contains(cell)) continue;

                    if (rng.NextDouble() < obstacleRate)
                    {
                        map.blocked[x, y] = true;
                    }
                }
            }

            var freeZoneA = new List<Vector2Int>();
            var freeZoneB = new List<Vector2Int>();

            for (int x = 1; x < width - 1; x++)
            {
                if (x == splitX) continue;

                for (int y = 1; y < height - 1; y++)
                {
                    if (map.blocked[x, y]) continue;

                    if (x < splitX) freeZoneA.Add(new Vector2Int(x, y));
                    else freeZoneB.Add(new Vector2Int(x, y));
                }
            }

            if (freeZoneA.Count < 4 || freeZoneB.Count < 4)
            {
                return map;
            }

            var usedCells = new HashSet<Vector2Int>();
            map.startCell = PickCell(freeZoneA, usedCells, rng, c => c.x <= Mathf.Max(2, splitX / 2), null, 0);
            map.keycardCell = PickCell(freeZoneA, usedCells, rng, null, map.startCell, 4);
            map.energyCoreCells.Add(PickCell(freeZoneA, usedCells, rng, null, map.startCell, 3));
            map.medkitCells.Add(PickCell(freeZoneA, usedCells, rng, null, map.startCell, 2));

            int rightThreshold = splitX + Mathf.Max(2, (width - 1 - splitX) / 2);
            map.exitCell = PickCell(freeZoneB, usedCells, rng, c => c.x >= rightThreshold, map.gateCell, 4);
            map.energyCoreCells.Add(PickCell(freeZoneB, usedCells, rng, null, map.exitCell, 3));
            map.energyCoreCells.Add(PickCell(freeZoneB, usedCells, rng, null, map.gateCell, 2));
            map.medkitCells.Add(PickCell(freeZoneB, usedCells, rng, null, map.exitCell, 2));

            return map;
        }

        private GridMapData BuildFallbackMap(int splitX, Vector2 origin)
        {
            var map = new GridMapData(width, height, cellSize, splitX, origin, seed);

            for (int x = 0; x < width; x++)
            {
                map.blocked[x, 0] = true;
                map.blocked[x, height - 1] = true;
            }

            for (int y = 0; y < height; y++)
            {
                map.blocked[0, y] = true;
                map.blocked[width - 1, y] = true;
                map.blocked[splitX, y] = true;
            }

            int gateY = height / 2;
            map.gateCell = new Vector2Int(splitX, gateY);
            map.blocked[splitX, gateY] = false;
            map.isGateOpen = false;

            int topY = Mathf.Max(2, height - 4);
            int bottomY = Mathf.Min(height - 3, 2);

            int leftA = 2;
            int rightA = Mathf.Max(leftA + 1, splitX - 2);
            if (rightA >= splitX) rightA = splitX - 1;
            if (leftA >= rightA) leftA = 1;

            int leftB = Mathf.Min(width - 3, splitX + 2);
            int rightB = Mathf.Max(leftB + 1, width - 3);
            if (rightB >= width - 1) rightB = width - 2;
            if (leftB >= rightB) leftB = splitX + 1;

            map.startCell = new Vector2Int(leftA, gateY);
            map.keycardCell = new Vector2Int(Mathf.Min(leftA + 1, rightA - 1), bottomY);
            if (map.keycardCell == map.startCell) map.keycardCell = new Vector2Int(leftA, bottomY);
            map.energyCoreCells.Add(new Vector2Int(rightA, topY));
            map.medkitCells.Add(new Vector2Int(rightA, bottomY));

            map.exitCell = new Vector2Int(rightB, gateY);
            int midB = (leftB + rightB) / 2;
            if (midB == rightB) midB = leftB;
            map.energyCoreCells.Add(new Vector2Int(midB, topY));
            map.energyCoreCells.Add(new Vector2Int(midB, bottomY));
            map.medkitCells.Add(new Vector2Int(leftB, bottomY));

            return map;
        }

        private Vector2Int PickCell(
            List<Vector2Int> candidates,
            HashSet<Vector2Int> used,
            System.Random rng,
            Predicate<Vector2Int> filter,
            Vector2Int? farFrom,
            int minManhattanDist)
        {
            var pool = new List<Vector2Int>();

            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2Int c = candidates[i];
                if (used.Contains(c)) continue;
                if (filter != null && !filter(c)) continue;
                if (farFrom.HasValue && Manhattan(c, farFrom.Value) < minManhattanDist) continue;
                pool.Add(c);
            }

            if (pool.Count == 0)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    Vector2Int c = candidates[i];
                    if (!used.Contains(c))
                    {
                        pool.Add(c);
                    }
                }
            }

            if (pool.Count == 0)
            {
                return Vector2Int.zero;
            }

            Vector2Int chosen = pool[rng.Next(pool.Count)];
            used.Add(chosen);
            return chosen;
        }

        private static int Manhattan(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }

        private void RebuildVisuals(GridMapData map)
        {
            ClearGenerated();
            EnsureWhiteBoxSprite();

            var root = new GameObject(GeneratedRootName);
            root.transform.SetParent(transform, false);

            var floorParent = CreateGroup("Floors", root.transform);
            var wallParent = CreateGroup("Walls", root.transform);
            var obstacleParent = CreateGroup("Obstacles", root.transform);
            var markerParent = CreateGroup("MarkersAndPickups", root.transform);

            int obstacleLayer = GetLayerSafe(ObstacleLayerName, ref _warnedMissingObstacleLayer);
            int interactableLayer = GetLayerSafe(InteractableLayerName, ref _warnedMissingInteractableLayer);

            for (int x = 0; x < map.width; x++)
            {
                for (int y = 0; y < map.height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    Vector3 worldPos = map.CellToWorld(cell);

                    bool isBorderOrSplit = x == 0 || x == map.width - 1 ||
                                           y == 0 || y == map.height - 1 ||
                                           x == map.splitX;

                    Color floorCol = x > map.splitX ? floorZoneBColor : floorZoneAColor;
                    SpawnTile(floorPrefab, $"Floor_{x}_{y}", worldPos, floorParent, floorCol, cellSize, -10, false, false, 0);

                    if (!map.blocked[x, y]) continue;

                    if (isBorderOrSplit)
                    {
                        SpawnTile(wallPrefab, $"Wall_{x}_{y}", worldPos, wallParent, wallColor, cellSize, 0, true, false, obstacleLayer);
                    }
                    else
                    {
                        SpawnTile(obstaclePrefab, $"Obstacle_{x}_{y}", worldPos, obstacleParent, obstacleColor, cellSize * 0.92f, 0, true, false, obstacleLayer);
                    }
                }
            }

            LockedGateObject = SpawnTile(
                gatePrefab,
                "LockedGate",
                map.CellToWorld(map.gateCell),
                markerParent,
                gateColor,
                cellSize * 0.96f,
                2,
                true,
                true,
                interactableLayer);

            LockedGate2D gate = LockedGateObject.GetComponent<LockedGate2D>();
            if (gate == null) gate = LockedGateObject.AddComponent<LockedGate2D>();
            gate.Initialize(map);

            SpawnTile(startMarkerPrefab, "StartMarker", map.CellToWorld(map.startCell), markerParent, startColor, cellSize * 0.55f, 1, false, false, 0, 45f);

            GameObject keyObj = SpawnTile(keycardPrefab, "Keycard", map.CellToWorld(map.keycardCell), markerParent, keycardColor, cellSize * 0.50f, 5, true, true, interactableLayer, 45f);
            BindPickup(keyObj, keycardItemData, 1);

            for (int i = 0; i < map.energyCoreCells.Count; i++)
            {
                GameObject coreObj = SpawnTile(energyCorePrefab, $"EnergyCore_{i + 1}", map.CellToWorld(map.energyCoreCells[i]), markerParent, energyCoreColor, cellSize * 0.52f, 5, true, true, interactableLayer, 45f);
                BindPickup(coreObj, energyCoreItemData, 1);
            }

            for (int i = 0; i < map.medkitCells.Count; i++)
            {
                GameObject medObj = SpawnTile(medkitPrefab, $"Medkit_{i + 1}", map.CellToWorld(map.medkitCells[i]), markerParent, medkitColor, cellSize * 0.48f, 5, true, true, interactableLayer, 0f);
                BindPickup(medObj, medkitItemData, 1);
            }

            ExitPortalObject = SpawnTile(
                exitPortalPrefab,
                "ExitPortal",
                map.CellToWorld(map.exitCell),
                markerParent,
                exitColor,
                cellSize * 0.72f,
                5,
                true,
                true,
                interactableLayer,
                45f);

            ExitPortal2D portal = ExitPortalObject.GetComponent<ExitPortal2D>();
            if (portal == null) portal = ExitPortalObject.AddComponent<ExitPortal2D>();
            portal.Initialize();
        }

        private void BindPickup(GameObject targetObj, ItemData itemData, int amount)
        {
            if (targetObj == null) return;

            PickupItem2D pickup = targetObj.GetComponent<PickupItem2D>();
            if (pickup == null)
            {
                pickup = targetObj.AddComponent<PickupItem2D>();
            }

            if (itemData != null)
            {
                pickup.Initialize(itemData, amount, false);
            }
            else if (pickup.ItemData == null)
            {
                Debug.LogWarning($"[DungeonGenerator2D] {targetObj.name} 尚未指定對應的 ItemData，請至 DungeonGenerator Inspector 拖入。");
            }
        }

        private GameObject SpawnTile(
            GameObject prefab,
            string objName,
            Vector3 worldPos,
            Transform parent,
            Color whiteBoxColor,
            float size,
            int sortingOrder,
            bool addColliderIfMissing,
            bool isTrigger,
            int layer,
            float rotationZ = 0f)
        {
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, worldPos, Quaternion.Euler(0f, 0f, rotationZ), parent);
                go.name = objName;
            }
            else
            {
                go = new GameObject(objName);
                go.transform.SetParent(parent, false);
                go.transform.position = worldPos;
                go.transform.rotation = Quaternion.Euler(0f, 0f, rotationZ);
                go.transform.localScale = new Vector3(size, size, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _whiteBoxSprite;
                sr.color = whiteBoxColor;
                sr.sortingOrder = sortingOrder;
            }

            if (layer >= 0)
            {
                go.layer = layer;
            }

            if (addColliderIfMissing && go.GetComponent<Collider2D>() == null)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = isTrigger;
            }

            return go;
        }

        private Transform CreateGroup(string groupName, Transform parent)
        {
            var group = new GameObject(groupName);
            group.transform.SetParent(parent, false);
            return group.transform;
        }

        private int GetLayerSafe(string layerName, ref bool warnedFlag)
        {
            int layerIndex = LayerMask.NameToLayer(layerName);
            if (layerIndex == -1)
            {
                if (!warnedFlag)
                {
                    Debug.LogWarning($"[DungeonGenerator2D] 找不到 Physics Layer '{layerName}'，暫時使用 Default Layer。");
                    warnedFlag = true;
                }
                return 0;
            }

            return layerIndex;
        }

        private void ClearGenerated()
        {
            LockedGateObject = null;
            ExitPortalObject = null;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == GeneratedRootName)
                {
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    SafeDestroy(child.gameObject);
                }
            }
        }

        private void EnsureWhiteBoxSprite()
        {
            if (_whiteBoxSprite != null && _whiteBoxTexture != null) return;

            _whiteBoxTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "NeonBreach_WhiteBoxTex",
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            _whiteBoxTexture.SetPixel(0, 0, Color.white);
            _whiteBoxTexture.Apply();

            _whiteBoxSprite = Sprite.Create(
                _whiteBoxTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f);
            _whiteBoxSprite.name = "NeonBreach_WhiteBoxSprite";
            _whiteBoxSprite.hideFlags = HideFlags.HideAndDontSave;
        }

        private void ReleaseWhiteBoxAssets()
        {
            if (_whiteBoxSprite != null)
            {
                SafeDestroy(_whiteBoxSprite);
                _whiteBoxSprite = null;
            }

            if (_whiteBoxTexture != null)
            {
                SafeDestroy(_whiteBoxTexture);
                _whiteBoxTexture = null;
            }
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}