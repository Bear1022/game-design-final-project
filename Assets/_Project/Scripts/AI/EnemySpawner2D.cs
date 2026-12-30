using System;
using System.Collections.Generic;
using NeonBreach.Combat;
using NeonBreach.LevelGen;
using NeonBreach.Player;
using UnityEngine;

namespace NeonBreach.AI
{
    /// <summary>
    /// 依地牢 Seed 確定性生成 Zone A (1 哨兵 + 4 蜂群) 與 Zone B (2 哨兵 + 2×4 蜂群)，
    /// 透過 BFS 過濾孤立空格並維持安全起點距離，統一轉發死亡事件。
    /// </summary>
    public class EnemySpawner2D : MonoBehaviour
    {
        private const string SpawnedRootName = "_SpawnedEnemies";

        [Header("敵人 Prefab")]
        [SerializeField] private EnemySentryAI sentryPrefab;
        [SerializeField] private EnemySwarmAgent swarmPrefab;

        [Header("生成配額")]
        [SerializeField, Min(0)] private int zoneASentryCount = 1;
        [SerializeField, Min(0)] private int zoneASwarmClusterSize = 4;
        [SerializeField, Min(0)] private int zoneBSentryCount = 2;
        [SerializeField, Min(0)] private int zoneBSwarmClusters = 2;
        [SerializeField, Min(0)] private int zoneBSwarmClusterSize = 4;
        [SerializeField, Min(1)] private int minManhattanFromStart = 4;

        private DungeonGenerator2D _dungeonGenerator;
        private readonly List<EnemySentryAI> _sentries = new List<EnemySentryAI>();
        private readonly List<EnemySwarmAgent> _swarms = new List<EnemySwarmAgent>();
        private readonly List<EnemyHealth> _subscribedHealths = new List<EnemyHealth>();
        private bool _hasSpawnedForCurrentMap;

        public event Action<Vector3, int> OnAnyEnemyDied;
        public event Action OnEnemiesSpawned;

        public IReadOnlyList<EnemySentryAI> Sentries => _sentries;
        public IReadOnlyList<EnemySwarmAgent> Swarms => _swarms;
        public int AliveEnemyCount => _sentries.Count + _swarms.Count;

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

            UnsubscribeAllEnemies();
        }

        private void Start()
        {
            if (!_hasSpawnedForCurrentMap && _dungeonGenerator != null && _dungeonGenerator.CurrentMap != null)
            {
                SpawnForMap(_dungeonGenerator.CurrentMap);
            }
        }

        private void HandleLevelGenerated(GridMapData map)
        {
            SpawnForMap(map);
        }

        public void SpawnForMap(GridMapData map)
        {
            ClearExistingEnemies();
            if (map == null) return;

            _hasSpawnedForCurrentMap = true;

            var root = new GameObject(SpawnedRootName);
            root.transform.SetParent(transform, false);

            var rng = new System.Random(map.seed ^ 0x5A3C91);
            PlayerController2D playerController = FindFirstObjectByType<PlayerController2D>();
            Transform playerTransform = playerController != null ? playerController.transform : null;

            // 先執行開門狀態 BFS，確保絕不把敵人或巡邏點生在被障礙圍死的孤立死格
            int[,] reachableDist = LevelValidator.RunBFS(map, map.startCell, true, out _);

            List<Vector2Int> zoneACells = CollectValidSpawnCells(map, reachableDist, true);
            List<Vector2Int> zoneBCells = CollectValidSpawnCells(map, reachableDist, false);
            var usedCells = new HashSet<Vector2Int>();

            SpawnSentriesInZone(map, zoneACells, usedCells, zoneASentryCount, rng, root.transform, playerTransform, "Sentry_A");
            SpawnSwarmClustersInZone(map, zoneACells, usedCells, 1, zoneASwarmClusterSize, rng, root.transform, playerTransform, "Swarm_A");

            SpawnSentriesInZone(map, zoneBCells, usedCells, zoneBSentryCount, rng, root.transform, playerTransform, "Sentry_B");
            SpawnSwarmClustersInZone(map, zoneBCells, usedCells, zoneBSwarmClusters, zoneBSwarmClusterSize, rng, root.transform, playerTransform, "Swarm_B");

            OnEnemiesSpawned?.Invoke();
        }

        private void SpawnSentriesInZone(
            GridMapData map,
            List<Vector2Int> zoneCells,
            HashSet<Vector2Int> usedCells,
            int count,
            System.Random rng,
            Transform parent,
            Transform playerTransform,
            string namePrefix)
        {
            if (sentryPrefab == null || count <= 0 || zoneCells.Count == 0) return;

            var spawnedSentryCells = new List<Vector2Int>();

            for (int i = 0; i < count; i++)
            {
                Vector2Int spawnCell = PickSpacedCell(zoneCells, usedCells, spawnedSentryCells, 5, rng);
                usedCells.Add(spawnCell);
                spawnedSentryCells.Add(spawnCell);

                Vector3 spawnWorld = map.CellToWorld(spawnCell);
                EnemySentryAI sentry = Instantiate(sentryPrefab, spawnWorld, Quaternion.identity, parent);
                sentry.name = $"{namePrefix}_{i + 1}";

                List<Vector3> patrolPoints = BuildPatrolPoints(map, zoneCells, spawnCell, rng);
                sentry.Initialize(map, spawnWorld, patrolPoints, playerTransform);

                _sentries.Add(sentry);
                RegisterEnemyHealth(sentry.GetComponent<EnemyHealth>());
            }
        }

        private void SpawnSwarmClustersInZone(
            GridMapData map,
            List<Vector2Int> zoneCells,
            HashSet<Vector2Int> usedCells,
            int clusterCount,
            int clusterSize,
            System.Random rng,
            Transform parent,
            Transform playerTransform,
            string namePrefix)
        {
            if (swarmPrefab == null || clusterCount <= 0 || clusterSize <= 0 || zoneCells.Count == 0) return;

            var anchors = new List<Vector2Int>();

            for (int c = 0; c < clusterCount; c++)
            {
                Vector2Int anchorCell = PickSpacedCell(zoneCells, usedCells, anchors, 6, rng);
                anchors.Add(anchorCell);
                Vector3 anchorWorld = map.CellToWorld(anchorCell);

                List<Vector2Int> nearby = new List<Vector2Int>(zoneCells);
                nearby.Sort((a, b) => Manhattan(a, anchorCell).CompareTo(Manhattan(b, anchorCell)));

                int spawned = 0;
                for (int idx = 0; idx < nearby.Count && spawned < clusterSize; idx++)
                {
                    Vector2Int cell = nearby[idx];
                    if (usedCells.Contains(cell)) continue;

                    usedCells.Add(cell);
                    Vector3 worldPos = map.CellToWorld(cell);
                    EnemySwarmAgent swarm = Instantiate(swarmPrefab, worldPos, Quaternion.identity, parent);
                    swarm.name = $"{namePrefix}_C{c + 1}_{spawned + 1}";
                    swarm.Initialize(anchorWorld, playerTransform);

                    _swarms.Add(swarm);
                    RegisterEnemyHealth(swarm.GetComponent<EnemyHealth>());
                    spawned++;
                }
            }
        }

        private List<Vector3> BuildPatrolPoints(
            GridMapData map,
            List<Vector2Int> zoneCells,
            Vector2Int homeCell,
            System.Random rng)
        {
            var patrolWorldPoints = new List<Vector3> { map.CellToWorld(homeCell) };
            var chosenCells = new List<Vector2Int> { homeCell };

            int extraPoints = rng.Next(1, 3);
            for (int p = 0; p < extraPoints; p++)
            {
                var candidates = new List<Vector2Int>();
                for (int i = 0; i < zoneCells.Count; i++)
                {
                    Vector2Int c = zoneCells[i];
                    if (chosenCells.Contains(c)) continue;

                    int distHome = Manhattan(c, homeCell);
                    if (distHome >= 3 && distHome <= 9)
                    {
                        candidates.Add(c);
                    }
                }

                if (candidates.Count == 0) break;

                Vector2Int picked = candidates[rng.Next(candidates.Count)];
                chosenCells.Add(picked);
                patrolWorldPoints.Add(map.CellToWorld(picked));
            }

            return patrolWorldPoints;
        }

        private List<Vector2Int> CollectValidSpawnCells(GridMapData map, int[,] reachableDist, bool isZoneA)
        {
            var cells = new List<Vector2Int>();
            int minX = isZoneA ? 1 : map.splitX + 1;
            int maxX = isZoneA ? map.splitX - 1 : map.width - 2;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = 1; y < map.height - 1; y++)
                {
                    var cell = new Vector2Int(x, y);
                    if (map.blocked[x, y]) continue;
                    if (reachableDist[x, y] < 0) continue; // 排除孤立死角
                    if (cell == map.startCell || cell == map.gateCell || cell == map.exitCell) continue;
                    if (Manhattan(cell, map.startCell) < minManhattanFromStart) continue;

                    cells.Add(cell);
                }
            }

            return cells;
        }

        private Vector2Int PickSpacedCell(
            List<Vector2Int> candidates,
            HashSet<Vector2Int> usedCells,
            List<Vector2Int> spacedFrom,
            int minDist,
            System.Random rng)
        {
            var pool = new List<Vector2Int>();
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2Int c = candidates[i];
                if (usedCells.Contains(c)) continue;

                bool farEnough = true;
                for (int j = 0; j < spacedFrom.Count; j++)
                {
                    if (Manhattan(c, spacedFrom[j]) < minDist)
                    {
                        farEnough = false;
                        break;
                    }
                }

                if (farEnough) pool.Add(c);
            }

            if (pool.Count == 0)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!usedCells.Contains(candidates[i])) pool.Add(candidates[i]);
                }
            }

            if (pool.Count == 0) return candidates[0];
            return pool[rng.Next(pool.Count)];
        }

        private void RegisterEnemyHealth(EnemyHealth health)
        {
            if (health == null) return;
            health.OnEnemyDied += HandleEnemyDied;
            _subscribedHealths.Add(health);
        }

        private void HandleEnemyDied(EnemyHealth deadEnemy, Vector3 deathPos, int shardCount)
        {
            if (deadEnemy != null)
            {
                deadEnemy.OnEnemyDied -= HandleEnemyDied;
                _subscribedHealths.Remove(deadEnemy);

                EnemySentryAI sentry = deadEnemy.GetComponent<EnemySentryAI>();
                if (sentry != null) _sentries.Remove(sentry);

                EnemySwarmAgent swarm = deadEnemy.GetComponent<EnemySwarmAgent>();
                if (swarm != null) _swarms.Remove(swarm);
            }

            OnAnyEnemyDied?.Invoke(deathPos, shardCount);
        }

        private void UnsubscribeAllEnemies()
        {
            for (int i = 0; i < _subscribedHealths.Count; i++)
            {
                if (_subscribedHealths[i] != null)
                {
                    _subscribedHealths[i].OnEnemyDied -= HandleEnemyDied;
                }
            }
            _subscribedHealths.Clear();
        }

        private void ClearExistingEnemies()
        {
            UnsubscribeAllEnemies();
            _sentries.Clear();
            _swarms.Clear();

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == SpawnedRootName)
                {
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    Destroy(child.gameObject);
                }
            }
        }

        private static int Manhattan(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }
    }
}