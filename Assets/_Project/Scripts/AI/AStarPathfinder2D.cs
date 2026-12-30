using System.Collections.Generic;
using NeonBreach.LevelGen;
using UnityEngine;

namespace NeonBreach.AI
{
    /// <summary>
    /// 純 C# 網格 A* 尋路器：4 方向移動、Manhattan 啟發式 (dx+dy)*10、f=g+h（同 f 選 h 小）。
    /// 嚴格遵守 GridMapData.IsWalkable(cell)，隔離門鎖住時絕不穿門。
    /// </summary>
    public static class AStarPathfinder2D
    {
        private const int MoveCost = 10;

        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        /// <summary>
        /// 計算從 startWorld 到 goalWorld 的世界座標路徑；無路時回傳空清單而不報錯。
        /// </summary>
        public static List<Vector3> FindPath(GridMapData map, Vector3 startWorld, Vector3 goalWorld)
        {
            var result = new List<Vector3>();
            if (map == null || map.blocked == null || map.width <= 0 || map.height <= 0)
            {
                return result;
            }

            Vector2Int startCell = map.WorldToCell(startWorld);
            Vector2Int goalCell = map.WorldToCell(goalWorld);

            if (!map.IsWalkable(startCell))
            {
                if (!TryGetNearestWalkableNeighbor(map, startCell, startWorld, out startCell))
                {
                    return result;
                }
            }

            if (!map.IsWalkable(goalCell))
            {
                if (!TryGetNearestWalkableNeighbor(map, goalCell, goalWorld, out goalCell))
                {
                    return result;
                }
            }

            if (startCell == goalCell)
            {
                result.Add(map.CellToWorld(goalCell));
                return result;
            }

            int width = map.width;
            int height = map.height;

            int[,] gCost = new int[width, height];
            int[,] hCost = new int[width, height];
            int[,] fCost = new int[width, height];
            bool[,] inOpen = new bool[width, height];
            bool[,] inClosed = new bool[width, height];
            Vector2Int[,] parent = new Vector2Int[width, height];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    gCost[x, y] = int.MaxValue;
                    parent[x, y] = new Vector2Int(-1, -1);
                }
            }

            var openList = new List<Vector2Int>(64);
            gCost[startCell.x, startCell.y] = 0;
            hCost[startCell.x, startCell.y] = Heuristic(startCell, goalCell);
            fCost[startCell.x, startCell.y] = hCost[startCell.x, startCell.y];
            inOpen[startCell.x, startCell.y] = true;
            openList.Add(startCell);

            bool found = false;

            while (openList.Count > 0)
            {
                // 選出 f 最小（同 f 選 h 較小）的節點
                int bestIndex = 0;
                Vector2Int current = openList[0];
                int bestF = fCost[current.x, current.y];
                int bestH = hCost[current.x, current.y];

                for (int i = 1; i < openList.Count; i++)
                {
                    Vector2Int candidate = openList[i];
                    int cf = fCost[candidate.x, candidate.y];
                    int ch = hCost[candidate.x, candidate.y];

                    if (cf < bestF || (cf == bestF && ch < bestH))
                    {
                        bestIndex = i;
                        current = candidate;
                        bestF = cf;
                        bestH = ch;
                    }
                }

                openList.RemoveAt(bestIndex);
                inOpen[current.x, current.y] = false;
                inClosed[current.x, current.y] = true;

                if (current == goalCell)
                {
                    found = true;
                    break;
                }

                int currentG = gCost[current.x, current.y];

                for (int d = 0; d < Directions.Length; d++)
                {
                    Vector2Int neighbor = current + Directions[d];
                    if (!map.IsWalkable(neighbor) || inClosed[neighbor.x, neighbor.y])
                    {
                        continue;
                    }

                    int tentativeG = currentG + MoveCost;
                    if (!inOpen[neighbor.x, neighbor.y] || tentativeG < gCost[neighbor.x, neighbor.y])
                    {
                        parent[neighbor.x, neighbor.y] = current;
                        gCost[neighbor.x, neighbor.y] = tentativeG;
                        hCost[neighbor.x, neighbor.y] = Heuristic(neighbor, goalCell);
                        fCost[neighbor.x, neighbor.y] = tentativeG + hCost[neighbor.x, neighbor.y];

                        if (!inOpen[neighbor.x, neighbor.y])
                        {
                            inOpen[neighbor.x, neighbor.y] = true;
                            openList.Add(neighbor);
                        }
                    }
                }
            }

            if (!found)
            {
                return result;
            }

            // 沿 Parent 回溯重建路徑（加上限保護）
            var reversedCells = new List<Vector2Int>();
            Vector2Int trace = goalCell;
            int safetyLimit = width * height + 2;
            int steps = 0;

            while (trace.x >= 0 && trace.y >= 0 && steps < safetyLimit)
            {
                reversedCells.Add(trace);
                if (trace == startCell) break;
                trace = parent[trace.x, trace.y];
                steps++;
            }

            for (int i = reversedCells.Count - 1; i >= 0; i--)
            {
                result.Add(map.CellToWorld(reversedCells[i]));
            }

            return result;
        }

        private static int Heuristic(Vector2Int a, Vector2Int b)
        {
            return (Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y)) * MoveCost;
        }

        private static bool TryGetNearestWalkableNeighbor(
            GridMapData map,
            Vector2Int originCell,
            Vector3 worldPos,
            out Vector2Int walkableCell)
        {
            walkableCell = originCell;
            float bestDistSqr = float.MaxValue;
            bool found = false;

            for (int i = 0; i < Directions.Length; i++)
            {
                Vector2Int candidate = originCell + Directions[i];
                if (!map.IsWalkable(candidate)) continue;

                float distSqr = ((Vector2)map.CellToWorld(candidate) - (Vector2)worldPos).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    walkableCell = candidate;
                    found = true;
                }
            }

            return found;
        }
    }
}