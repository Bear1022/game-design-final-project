using UnityEngine;

namespace NeonBreach.Upgrade
{
    public enum UpgradeType
    {
        ProjectileCount,
        FireRate,
        Damage,
        MoveSpeed,
        PierceCount,
        BounceCount
    }

    /// <summary>
    /// 局內肉鴿三選一強化卡靜態資料（全採加法疊加）。
    /// </summary>
    [CreateAssetMenu(fileName = "NewUpgradeData", menuName = "NeonBreach/Upgrade Data")]
    public class UpgradeData : ScriptableObject
    {
        [Header("識別與文案")]
        public string upgradeId;
        public string title;
        [TextArea(2, 3)] public string description;

        [Header("強化效果")]
        public UpgradeType upgradeType;
        public float value;

        [Header("視覺")]
        public Sprite icon;
        public Color accentColor = new Color(0.00f, 0.96f, 0.83f, 1f);
    }
}