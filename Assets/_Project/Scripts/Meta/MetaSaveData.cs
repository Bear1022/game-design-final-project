using System;
using UnityEngine;

namespace NeonBreach.Meta
{
    public enum MetaStatType
    {
        HP,
        Damage,
        Speed,
        Medkit
    }

    /// <summary>
    /// 局外永久成長存檔結構（序列化存於 Application.persistentDataPath/save.json）。
    /// </summary>
    [Serializable]
    public class MetaSaveData
    {
        public int totalShards;
        public int hpLevel;
        public int dmgLevel;
        public int speedLevel;
        public int medkitLevel;

        public void Clamp(int maxLevel)
        {
            totalShards = Mathf.Max(0, totalShards);
            hpLevel = Mathf.Clamp(hpLevel, 0, maxLevel);
            dmgLevel = Mathf.Clamp(dmgLevel, 0, maxLevel);
            speedLevel = Mathf.Clamp(speedLevel, 0, maxLevel);
            medkitLevel = Mathf.Clamp(medkitLevel, 0, maxLevel);
        }

        public MetaSaveData Clone()
        {
            return new MetaSaveData
            {
                totalShards = totalShards,
                hpLevel = hpLevel,
                dmgLevel = dmgLevel,
                speedLevel = speedLevel,
                medkitLevel = medkitLevel
            };
        }
    }

    /// <summary>
    /// 單局結算明細。
    /// </summary>
    [Serializable]
    public struct RunSettlementResult
    {
        public bool isWin;
        public int collectedShards;
        public int keptShards;
        public int winBonusShards;
        public int totalEarnedShards;
        public int newTotalShards;
    }
}