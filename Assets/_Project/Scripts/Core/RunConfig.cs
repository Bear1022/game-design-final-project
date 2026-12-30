using UnityEngine;

namespace NeonBreach.Core
{
    /// <summary>
    /// 跨場景靜態局前設定（供 MainMenu 寫入、Gameplay 讀取 Seed 與難度障礙率）。
    /// </summary>
    public static class RunConfig
    {
        public static bool HasOverride { get; private set; }
        public static bool UseCustomSeed { get; private set; }
        public static int CustomSeed { get; private set; } = 1403;
        public static float ObstacleRate { get; private set; } = 0.22f;
        public static string DifficultyLabel { get; private set; } = "Normal";

        public static void SetRun(bool useCustom, int seed, float rate, string label)
        {
            UseCustomSeed = useCustom;
            CustomSeed = seed;
            ObstacleRate = Mathf.Clamp(rate, 0.05f, 0.50f);
            DifficultyLabel = string.IsNullOrWhiteSpace(label) ? "Normal" : label;
            HasOverride = true;
        }

        public static void ClearOverride()
        {
            HasOverride = false;
            UseCustomSeed = false;
            CustomSeed = 1403;
            ObstacleRate = 0.22f;
            DifficultyLabel = "Normal";
        }
    }
}