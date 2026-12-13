using UltimateLazy.Tools.GameData;
using UnityEngine;

namespace UltimateLazy.Tools.Samples.GameData
{
    /// <summary>A form: settings that exist once are shown as fields, not as rows.</summary>
    [CreateAssetMenu(menuName = "Game Data Sample/Global Settings")]
    [GameDataForm("Globals", Order = 3)]
    public class GlobalSettings : ScriptableObject
    {
        [Min(1)]
        public int startingLives = 3;

        [GameDataRequired]
        public ItemData startingItem;

        [Range(0f, 1f)]
        public float musicVolume = 0.8f;
    }
}
