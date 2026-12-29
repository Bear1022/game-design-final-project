using System.Collections.Generic;
using UnityEngine;

namespace NeonBreach.LevelGen
{
    /// <summary>
    /// 兩階段 BFS 與 DAG 鎖門驗證結果。
    /// </summary>
    [System.Serializable]
    public struct LevelValidationResult
    {
        public bool isValid;
        public bool wallIntegrityValid;
        public bool placementCountsValid;

        // Stage 1: 門關閉（鎖門狀態）
        public bool stage1KeycardReachable;
        public bool stage1ZoneACoreReachable;
        public bool stage1ZoneAMedkitReachable;
        public bool stage1GateFrontReachable;
        public bool stage1ZoneBSealed;

        // Stage 2: 門開啟（取得鑰匙後）
        public bool stage2AllCoresReachable;
        public bool stage2AllMedkitsReachable;
        public bool stage2ExitReachable;

        public bool dagOrderValid;

        public int reachableTilesStage1;
        public int reachableTilesStage2;

        /// <summary>Start -> Exit 在開門狀態下的最短步數（BFS 4 向）。</summary>
        public int shortestPathLength;

        /// <summary>Start -> Exit 的曼哈頓距離。</summary>
        public int manhattanDistance;

        /// <summary>繞路比 = shortestPathLength / manhattanDistance。</summary>
        public float detourRatio;

        /// <summary>強制 DAG 路徑步數：Start -> Keycard -> Gate -> Exit。</summary>
        public int criticalPathLength;

        public int startToKeycardDist;
        public int keycardToGateDist;
        public int gateToExitDist;

        public string failureReason;

        public string ToLogString(int seed, int attemptsUsed, bool usedFallback)
        {
            string status = isValid ? "PASS" : "FAIL";
            string fallbackTag = usedFallback ? " [FALLBACK]" : string.Empty;
            string reasonPart = string.IsNullOrEmpty(failureReason) ? string.Empty : $" | Reason={failureReason}";

            return $"[LevelValidator] {status}{fallbackTag} | Seed={seed} | Attempts={attemptsUsed} " +
                   $"| DAG={dagOrderValid} | WallSealed={wallIntegrityValid && stage1ZoneBSealed} " +
                   $"| BFS_S1={reachableTilesStage1} BFS_S2={reachableTilesStage2} " +
                   $"| ShortestPath={shortestPathLength} (Manhattan={manhattanDistance}) " +
                   $"| DetourRatio={detourRatio:F2} | CriticalPath={criticalPathLength} " +
                   $"({startToKeycardDist}+{keycardToGateDist}+{gateToExitDist}){reasonPart}";
        }
    }

    /// <summary>
    /// 執行雙區地牢的結構完整性、兩階段 BFS 可達性與 DAG 鎖門依賴驗證。
    /// </summary>
    public static class LevelValidator
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        public const int ExpectedZoneACores = 1;
        public const int ExpectedZoneBCores = 2;
        public const int ExpectedZoneAMedkits = 1;
        public const int ExpectedZoneBMedkits = 1;

        public static LevelValidationResult Validate(GridMapData map)
        {
            var result = new LevelValidationResult
            {
                isValid = false,
                shortestPathLength = -1,
                criticalPathLength = -1,
                startToKeycardDist = -1,
                keycardToGateDist = -1,
                gateToExitDist = -1,
                detourRatio = 0f,
                failureReason = string.Empty
            };

            if (map == null || map.blocked == null || map.width < 8 || map.height < 6)
            {
                result.failureReason = "地圖資料為空或尺寸過小。";
                return result;
            }

            if (map.splitX <= 1 || map.splitX >= map.width - 2)
            {
                result.failureReason = "中牆 splitX 超出合理範圍。";
                return result;
            }

            // 1. 驗證中牆只有單一隔離門，外牆完整封閉
            result.wallIntegrityValid = CheckWallIntegrity(map, out string wallError);
            if (!result.wallIntegrityValid)
            {
                result.failureReason = wallError;
                return result;
            }

            // 2. 驗證物件數量、分區與座標無重疊
            result.placementCountsValid = CheckPlacementRules(map, out string placementError);
            if (!result.placementCountsValid)
            {
                result.failureReason = placementError;
                return result;
            }

            // 3. Stage 1 BFS：隔離門關閉狀態（從 Start 出發）
            int[,] distStage1 = RunBFS(map, map.startCell, false, out int reachableS1);
            result.reachableTilesStage1 = reachableS1;

            result.stage1KeycardReachable = IsReachable(distStage1, map.keycardCell);
            result.startToKeycardDist = GetDistance(distStage1, map.keycardCell);

            Vector2Int gateFrontCell = new Vector2Int(map.gateCell.x - 1, map.gateCell.y);
            result.stage1GateFrontReachable = IsReachable(distStage1, gateFrontCell);

            result.stage1ZoneACoreReachable = true;
            foreach (Vector2Int core in map.energyCoreCells)
            {
                if (map.IsZoneA(core) && !IsReachable(distStage1, core))
                {
                    result.stage1ZoneACoreReachable = false;
                }
            }

            result.stage1ZoneAMedkitReachable = true;
            foreach (Vector2Int medkit in map.medkitCells)
            {
                if (map.IsZoneA(medkit) && !IsReachable(distStage1, medkit))
                {
                    result.stage1ZoneAMedkitReachable = false;
                }
            }

            // 驗證鎖門時 Zone B 所有關鍵物件絕對不可達（防止破洞漏區）
            result.stage1ZoneBSealed = !IsReachable(distStage1, map.exitCell);
            if (result.stage1ZoneBSealed)
            {
                foreach (Vector2Int core in map.energyCoreCells)
                {
                    if (map.IsZoneB(core) && IsReachable(distStage1, core))
                    {
                        result.stage1ZoneBSealed = false;
                        break;
                    }
                }
            }
            if (result.stage1ZoneBSealed)
            {
                foreach (Vector2Int medkit in map.medkitCells)
                {
                    if (map.IsZoneB(medkit) && IsReachable(distStage1, medkit))
                    {
                        result.stage1ZoneBSealed = false;
                        break;
                    }
                }
            }

            // 4. Stage 2 BFS：隔離門開啟狀態（從 Start 出發）
            int[,] distStage2 = RunBFS(map, map.startCell, true, out int reachableS2);
            result.reachableTilesStage2 = reachableS2;

            result.stage2AllCoresReachable = true;
            foreach (Vector2Int core in map.energyCoreCells)
            {
                if (!IsReachable(distStage2, core))
                {
                    result.stage2AllCoresReachable = false;
                    break;
                }
            }

            result.stage2AllMedkitsReachable = true;
            foreach (Vector2Int medkit in map.medkitCells)
            {
                if (!IsReachable(distStage2, medkit))
                {
                    result.stage2AllMedkitsReachable = false;
                    break;
                }
            }

            result.stage2ExitReachable = IsReachable(distStage2, map.exitCell);

            // 5. 計算 ShortestPath、Manhattan 與 DetourRatio
            result.manhattanDistance = Mathf.Abs(map.exitCell.x - map.startCell.x) +
                                       Mathf.Abs(map.exitCell.y - map.startCell.y);
            if (result.stage2ExitReachable)
            {
                result.shortestPathLength = GetDistance(distStage2, map.exitCell);
                result.detourRatio = result.manhattanDistance > 0
                    ? (float)result.shortestPathLength / result.manhattanDistance
                    : 1f;
            }

            // 6. 計算關鍵 DAG 路徑步數：Start -> Keycard -> Gate -> Exit
            if (result.stage1KeycardReachable && result.stage1GateFrontReachable && result.stage2ExitReachable)
            {
                int[,] distFromKeycard = RunBFS(map, map.keycardCell, false, out _);
                int gateFrontFromKey = GetDistance(distFromKeycard, gateFrontCell);
                result.keycardToGateDist = gateFrontFromKey >= 0 ? gateFrontFromKey + 1 : -1;

                int[,] distFromGate = RunBFS(map, map.gateCell, true, out _);
                result.gateToExitDist = GetDistance(distFromGate, map.exitCell);

                if (result.startToKeycardDist >= 0 && result.keycardToGateDist >= 0 && result.gateToExitDist >= 0)
                {
                    result.criticalPathLength = result.startToKeycardDist +
                                                result.keycardToGateDist +
                                                result.gateToExitDist;
                }
            }

            // 7. 彙整 DAG 與總結果
            result.dagOrderValid = result.stage1KeycardReachable &&
                                   result.stage1GateFrontReachable &&
                                   result.stage1ZoneBSealed &&
                                   result.stage2AllCoresReachable &&
                                   result.stage2ExitReachable &&
                                   result.criticalPathLength >= 0;

            result.isValid = result.wallIntegrityValid &&
                             result.placementCountsValid &&
                             result.stage1KeycardReachable &&
                             result.stage1ZoneACoreReachable &&
                             result.stage1ZoneAMedkitReachable &&
                             result.stage1GateFrontReachable &&
                             result.stage1ZoneBSealed &&
                             result.stage2AllCoresReachable &&
                             result.stage2AllMedkitsReachable &&
                             result.stage2ExitReachable &&
                             result.dagOrderValid;

            if (!result.isValid)
            {
                result.failureReason = BuildFailureReason(result);
            }

            return result;
        }

        /// <summary>
        /// 執行 4 方向 BFS，回傳各格距離陣列（-1 代表不可達）。
        /// </summary>
        public static int[,] RunBFS(GridMapData map, Vector2Int start, bool treatGateAsOpen, out int reachableCount)
        {
            int[,] dist = new int[map.width, map.height];
            for (int x = 0; x < map.width; x++)
            {
                for (int y = 0; y < map.height; y++)
                {
                    dist[x, y] = -1;
                }
            }

            reachableCount = 0;
            if (!map.IsWalkable(start, treatGateAsOpen))
            {
                return dist;
            }

            var queue = new Queue<Vector2Int>();
            dist[start.x, start.y] = 0;
            queue.Enqueue(start);
            reachableCount = 1;

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                int nextDist = dist[current.x, current.y] + 1;

                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector2Int next = current + Directions[i];
                    if (!map.IsInBounds(next) || dist[next.x, next.y] != -1)
                    {
                        continue;
                    }

                    if (!map.IsWalkable(next, treatGateAsOpen))
                    {
                        continue;
                    }

                    dist[next.x, next.y] = nextDist;
                    queue.Enqueue(next);
                    reachableCount++;
                }
            }

            return dist;
        }

        private static bool CheckWallIntegrity(GridMapData map, out string error)
        {
            error = string.Empty;

            if (map.gateCell.x != map.splitX || map.gateCell.y <= 0 || map.gateCell.y >= map.height - 1)
            {
                error = $"隔離門座標 {map.gateCell} 不在中牆 x={map.splitX} 有效範圍內。";
                return false;
            }

            if (map.blocked[map.gateCell.x, map.gateCell.y])
            {
                error = $"隔離門座標 {map.gateCell} 被標記為永久阻擋。";
                return false;
            }

            for (int x = 0; x < map.width; x++)
            {
                if (!map.blocked[x, 0] || !map.blocked[x, map.height - 1])
                {
                    error = $"上下外牆在 x={x} 存在缺口。";
                    return false;
                }
            }

            for (int y = 0; y < map.height; y++)
            {
                if (!map.blocked[0, y] || !map.blocked[map.width - 1, y])
                {
                    error = $"左右外牆在 y={y} 存在缺口。";
                    return false;
                }

                if (y != map.gateCell.y && !map.blocked[map.splitX, y])
                {
                    error = $"中牆在 ({map.splitX}, {y}) 存在非隔離門的缺口。";
                    return false;
                }
            }

            return true;
        }

        private static bool CheckPlacementRules(GridMapData map, out string error)
        {
            error = string.Empty;
            var occupied = new HashSet<Vector2Int>();

            if (!map.IsZoneA(map.startCell) || map.blocked[map.startCell.x, map.startCell.y])
            {
                error = $"Start {map.startCell} 不在 Zone A 可行走格上。";
                return false;
            }
            occupied.Add(map.startCell);

            if (!map.IsZoneA(map.keycardCell) || map.blocked[map.keycardCell.x, map.keycardCell.y] || !occupied.Add(map.keycardCell))
            {
                error = $"Keycard {map.keycardCell} 位置不合法或重疊。";
                return false;
            }

            if (!map.IsZoneB(map.exitCell) || map.blocked[map.exitCell.x, map.exitCell.y] || !occupied.Add(map.exitCell))
            {
                error = $"Exit {map.exitCell} 位置不合法或重疊。";
                return false;
            }

            int coresA = 0, coresB = 0;
            foreach (Vector2Int core in map.energyCoreCells)
            {
                if (!map.IsInBounds(core) || map.blocked[core.x, core.y] || !occupied.Add(core))
                {
                    error = $"EnergyCore {core} 位置不合法或重疊。";
                    return false;
                }

                if (map.IsZoneA(core)) coresA++;
                else if (map.IsZoneB(core)) coresB++;
                else
                {
                    error = $"EnergyCore {core} 不在 Zone A 或 Zone B。";
                    return false;
                }
            }

            if (coresA != ExpectedZoneACores || coresB != ExpectedZoneBCores)
            {
                error = $"EnergyCore 數量不符：A={coresA}(預期 {ExpectedZoneACores})，B={coresB}(預期 {ExpectedZoneBCores})。";
                return false;
            }

            int medkitsA = 0, medkitsB = 0;
            foreach (Vector2Int medkit in map.medkitCells)
            {
                if (!map.IsInBounds(medkit) || map.blocked[medkit.x, medkit.y] || !occupied.Add(medkit))
                {
                    error = $"Medkit {medkit} 位置不合法或重疊。";
                    return false;
                }

                if (map.IsZoneA(medkit)) medkitsA++;
                else if (map.IsZoneB(medkit)) medkitsB++;
                else
                {
                    error = $"Medkit {medkit} 不在 Zone A 或 Zone B。";
                    return false;
                }
            }

            if (medkitsA != ExpectedZoneAMedkits || medkitsB != ExpectedZoneBMedkits)
            {
                error = $"Medkit 數量不符：A={medkitsA}(預期 {ExpectedZoneAMedkits})，B={medkitsB}(預期 {ExpectedZoneBMedkits})。";
                return false;
            }

            return true;
        }

        private static bool IsReachable(int[,] dist, Vector2Int cell)
        {
            return GetDistance(dist, cell) >= 0;
        }

        private static int GetDistance(int[,] dist, Vector2Int cell)
        {
            if (cell.x < 0 || cell.x >= dist.GetLength(0) || cell.y < 0 || cell.y >= dist.GetLength(1))
            {
                return -1;
            }
            return dist[cell.x, cell.y];
        }

        private static string BuildFailureReason(LevelValidationResult r)
        {
            var reasons = new List<string>();
            if (!r.stage1KeycardReachable) reasons.Add("Stage1 無法到達 Keycard");
            if (!r.stage1ZoneACoreReachable) reasons.Add("Stage1 無法到達 Zone A EnergyCore");
            if (!r.stage1ZoneAMedkitReachable) reasons.Add("Stage1 無法到達 Zone A Medkit");
            if (!r.stage1GateFrontReachable) reasons.Add("Stage1 無法到達 Gate 左側");
            if (!r.stage1ZoneBSealed) reasons.Add("鎖門狀態下 Zone B 仍可達（漏區）");
            if (!r.stage2AllCoresReachable) reasons.Add("Stage2 無法到達全部 EnergyCore");
            if (!r.stage2AllMedkitsReachable) reasons.Add("Stage2 無法到達全部 Medkit");
            if (!r.stage2ExitReachable) reasons.Add("Stage2 無法到達 Exit");
            return string.Join("; ", reasons);
        }
    }
}