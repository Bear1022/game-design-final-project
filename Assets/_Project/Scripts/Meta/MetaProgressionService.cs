using System;
using System.IO;
using UnityEngine;

namespace NeonBreach.Meta
{
    /// <summary>
    /// 局外永久成長與 JSON 存檔服務（純 C# 靜態類別，存於 Application.persistentDataPath/save.json）。
    /// </summary>
    public static class MetaProgressionService
    {
        public const int MaxLevel = 5;
        public const int WinBonusShards = 22;

        // Lv.1=10, Lv.2=25, Lv.3=45, Lv.4=75, Lv.5=120
        private static readonly int[] UpgradeCosts = { 10, 25, 45, 75, 120 };

        private static MetaSaveData _data;
        private static bool _isLoaded;

        public static event Action<MetaSaveData> OnMetaDataChanged;

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, "save.json");

        public static MetaSaveData CurrentData
        {
            get
            {
                if (!_isLoaded || _data == null)
                {
                    Load();
                }
                return _data;
            }
        }

        // 企劃公式計算屬性（基底值＋局外加成）
        public static int TotalShards => CurrentData.totalShards;

        public static int BonusMaxHP => 20 * CurrentData.hpLevel;
        public static int TotalMaxHP => 100 + BonusMaxHP;

        public static int BonusDamage => 4 * CurrentData.dmgLevel;
        public static int TotalDamage => 20 + BonusDamage;

        public static float BonusMoveSpeed => 0.4f * CurrentData.speedLevel;
        public static float TotalMoveSpeed => 6.0f + BonusMoveSpeed;

        public static int BonusMedkitHeal => 10 * CurrentData.medkitLevel;
        public static int TotalMedkitHeal => 35 + BonusMedkitHeal;

        public static int StartingMedkitCount
        {
            get
            {
                int lv = CurrentData.medkitLevel;
                return 1 + (lv >= 3 ? 1 : 0) + (lv >= 5 ? 1 : 0);
            }
        }

        public static MetaSaveData Load()
        {
            string path = SaveFilePath;
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    MetaSaveData parsed = JsonUtility.FromJson<MetaSaveData>(json);
                    _data = parsed ?? new MetaSaveData();
                }
                else
                {
                    _data = new MetaSaveData();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MetaProgressionService] 讀取存檔失敗，改用預設資料：{ex.Message}");
                _data = new MetaSaveData();
            }

            _data.Clamp(MaxLevel);
            _isLoaded = true;
            OnMetaDataChanged?.Invoke(_data);
            return _data;
        }

        public static void Save()
        {
            if (_data == null)
            {
                _data = new MetaSaveData();
            }

            _data.Clamp(MaxLevel);
            string path = SaveFilePath;

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(_data, true);
                File.WriteAllText(path, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MetaProgressionService] 寫入 save.json 失敗：{ex.Message}");
            }
        }

        public static void ResetSave()
        {
            _data = new MetaSaveData();
            _isLoaded = true;
            Save();
            Debug.Log($"[MetaProgressionService] 已重置局外存檔：{SaveFilePath}");
            OnMetaDataChanged?.Invoke(_data);
        }

        public static int GetLevel(MetaStatType stat)
        {
            MetaSaveData d = CurrentData;
            return stat switch
            {
                MetaStatType.HP => d.hpLevel,
                MetaStatType.Damage => d.dmgLevel,
                MetaStatType.Speed => d.speedLevel,
                MetaStatType.Medkit => d.medkitLevel,
                _ => 0
            };
        }

        /// <summary>
        /// 取得升至下一級所需碎片數；已達滿級 (5) 時回傳 -1。
        /// </summary>
        public static int GetNextCost(MetaStatType stat)
        {
            int lv = GetLevel(stat);
            if (lv < 0 || lv >= MaxLevel) return -1;
            return UpgradeCosts[lv];
        }

        public static bool CanUpgrade(MetaStatType stat)
        {
            int cost = GetNextCost(stat);
            return cost > 0 && CurrentData.totalShards >= cost;
        }

        public static bool TryUpgrade(MetaStatType stat)
        {
            if (!CanUpgrade(stat)) return false;

            int cost = GetNextCost(stat);
            MetaSaveData d = CurrentData;
            d.totalShards -= cost;

            switch (stat)
            {
                case MetaStatType.HP: d.hpLevel++; break;
                case MetaStatType.Damage: d.dmgLevel++; break;
                case MetaStatType.Speed: d.speedLevel++; break;
                case MetaStatType.Medkit: d.medkitLevel++; break;
            }

            d.Clamp(MaxLevel);
            Save();
            Debug.Log($"[MetaProgressionService] 升級 {stat} -> Lv.{GetLevel(stat)}，剩餘碎片：{d.totalShards}");
            OnMetaDataChanged?.Invoke(d);
            return true;
        }

        public static void AddShards(int amount)
        {
            if (amount <= 0) return;

            MetaSaveData d = CurrentData;
            d.totalShards += amount;
            Save();
            OnMetaDataChanged?.Invoke(d);
        }

        /// <summary>
        /// 結算本局碎片：勝利 100% + 22 通關獎勵；失敗保留 50% (CeilToInt)。
        /// </summary>
        public static RunSettlementResult SettleRun(int collectedShards, bool isWin)
        {
            int safeCollected = Mathf.Max(0, collectedShards);
            int kept = isWin ? safeCollected : Mathf.CeilToInt(safeCollected * 0.5f);
            int bonus = isWin ? WinBonusShards : 0;
            int totalEarned = kept + bonus;

            MetaSaveData d = CurrentData;
            d.totalShards += totalEarned;
            Save();

            var result = new RunSettlementResult
            {
                isWin = isWin,
                collectedShards = safeCollected,
                keptShards = kept,
                winBonusShards = bonus,
                totalEarnedShards = totalEarned,
                newTotalShards = d.totalShards
            };

            Debug.Log(
                $"[MetaProgressionService] 結算 ({(isWin ? "WIN" : "GAME OVER")}) | " +
                $"拾取={safeCollected} 帶出={kept} 獎勵=+{bonus} 實得=+{totalEarned} | 總碎片={d.totalShards}");

            OnMetaDataChanged?.Invoke(d);
            return result;
        }
    }
}