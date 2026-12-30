using UnityEngine;

namespace NeonBreach.Inventory
{
    public enum ItemCategory
    {
        Key,
        Core,
        Consumable,
        Currency
    }

    /// <summary>
    /// 靜態道具資料定義（ScriptableObject）。
    /// 固定 ID："keycard" / "energy_core" / "medkit" / "meta_shard"。
    /// </summary>
    [CreateAssetMenu(fileName = "NewItemData", menuName = "NeonBreach/Item Data")]
    public class ItemData : ScriptableObject
    {
        public const string IdKeycard = "keycard";
        public const string IdEnergyCore = "energy_core";
        public const string IdMedkit = "medkit";
        public const string IdMetaShard = "meta_shard";

        [Header("基本資料")]
        public string itemId;
        public string displayName;
        public ItemCategory category;

        [Header("視覺")]
        public Sprite icon;
        public Color tint = Color.white;
    }
}