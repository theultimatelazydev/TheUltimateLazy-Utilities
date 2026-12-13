using UltimateLazy.Tools.GameData;
using UnityEngine;

namespace UltimateLazy.Tools.Samples.GameData
{
    public enum ItemRarity
    {
        Common,
        Rare,
        Epic,
    }

    /// <summary>An asset table without groups: one row per ItemData asset.</summary>
    [CreateAssetMenu(menuName = "Game Data Sample/Item")]
    [GameDataTable("Items", Order = 1)]
    public class ItemData : ScriptableObject
    {
        [GameDataRequired]
        public string displayName;

        public ItemRarity rarity;

        [Min(0)]
        public int price;

        public Color tint = Color.white;

        [GameDataColumn(Width = 120)]
        public Sprite icon;

        // Left out of the window.
        [GameDataHide]
        public string designNotes;
    }
}
