using System.Collections.Generic;
using UnityEngine;

namespace NeonBreach.LevelGen
{
    /// <summary>
    /// 儲存單張雙區地牢的網格資料、隔離門狀態與關鍵物件座標。
    /// </summary>
    [System.Serializable]
    public class GridMapData
    {
        public int width;
        public int height;
        public float cellSize;
        public bool[,] blocked;
        public int splitX;
        public Vector2Int gateCell;
        public bool isGateOpen;

        public Vector2 origin;
        public int seed;

        public Vector2Int startCell;
        public Vector2Int keycardCell;
        public List<Vector2Int> energyCoreCells = new List<Vector2Int>();
        public List<Vector2Int> medkitCells = new List<Vector2Int>();
        public Vector2Int exitCell;

        public GridMapData(int width, int height, float cellSize, int splitX, Vector2 origin, int seed)
        {
            this.width = width;
            this.height = height;
            this.cellSize = cellSize;
            this.splitX = splitX;
            this.origin = origin;
            this.seed = seed;
            this.blocked = new bool[width, height];
            this.isGateOpen = false;
        }

        public bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < width && y >= 0 && y < height;
        }

        public bool IsInBounds(Vector2Int cell)
        {
            return IsInBounds(cell.x, cell.y);
        }

        /// <summary>
        /// 依目前 isGateOpen 狀態判斷該格是否可行走。
        /// </summary>
        public bool IsWalkable(int x, int y)
        {
            return IsWalkable(new Vector2Int(x, y), isGateOpen);
        }

        /// <summary>
        /// 依目前 isGateOpen 狀態判斷該格是否可行走。
        /// </summary>
        public bool IsWalkable(Vector2Int cell)
        {
            return IsWalkable(cell, isGateOpen);
        }

        /// <summary>
        /// 可覆寫門狀態的可行走判斷（供兩階段 BFS 驗證使用，不修改實際狀態）。
        /// </summary>
        public bool IsWalkable(Vector2Int cell, bool treatGateAsOpen)
        {
            if (!IsInBounds(cell) || blocked == null)
            {
                return false;
            }

            if (cell == gateCell && !treatGateAsOpen)
            {
                return false;
            }

            return !blocked[cell.x, cell.y];
        }

        /// <summary>
        /// 將網格座標轉為該格中心的世界座標。
        /// </summary>
        public Vector3 CellToWorld(Vector2Int cell)
        {
            float wx = origin.x + (cell.x + 0.5f) * cellSize;
            float wy = origin.y + (cell.y + 0.5f) * cellSize;
            return new Vector3(wx, wy, 0f);
        }

        /// <summary>
        /// 將世界座標轉為所屬網格座標。
        /// </summary>
        public Vector2Int WorldToCell(Vector3 worldPos)
        {
            int x = Mathf.FloorToInt((worldPos.x - origin.x) / cellSize);
            int y = Mathf.FloorToInt((worldPos.y - origin.y) / cellSize);
            return new Vector2Int(x, y);
        }

        public bool IsZoneA(int x)
        {
            return x > 0 && x < splitX;
        }

        public bool IsZoneB(int x)
        {
            return x > splitX && x < width - 1;
        }

        public bool IsZoneA(Vector2Int cell)
        {
            return IsZoneA(cell.x) && cell.y > 0 && cell.y < height - 1;
        }

        public bool IsZoneB(Vector2Int cell)
        {
            return IsZoneB(cell.x) && cell.y > 0 && cell.y < height - 1;
        }
    }
}