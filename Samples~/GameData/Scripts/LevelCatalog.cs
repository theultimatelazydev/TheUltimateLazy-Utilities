using System;
using System.Collections.Generic;
using System.Linq;
using UltimateLazy.Tools.GameData;
using UnityEngine;

namespace UltimateLazy.Tools.Samples.GameData
{
    /// <summary>A row of the "Levels" tab. It is not an asset: it lives in a list.</summary>
    [Serializable]
    public class LevelEntry : IGameDataValidated
    {
        public string title = "New level";

        [Range(1, 10)]
        public int difficulty = 1;

        [Min(0)]
        public float timeLimit = 60f;

        public EnemyData boss;

        public List<EnemyData> enemies = new List<EnemyData>();

        public void Validate(GameDataIssues issues)
        {
            if (enemies.Count == 0 && boss == null)
            {
                issues.Warning("Has no enemies and no boss");
            }
        }
    }

    /// <summary>
    /// A list table: every element of <see cref="levels"/> is a row of the "Levels" tab.
    /// </summary>
    [CreateAssetMenu(menuName = "Game Data Sample/Level Catalog")]
    public class LevelCatalog : ScriptableObject, IGameDataValidated
    {
        [GameDataTable("Levels", Order = 2, NameField = nameof(LevelEntry.title))]
        public List<LevelEntry> levels = new List<LevelEntry>();

        // Checks on the asset that holds the list are about the table as a whole.
        public void Validate(GameDataIssues issues)
        {
            var repeated = levels
                .GroupBy(level => level.title)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key);

            foreach (var title in repeated)
            {
                issues.Error($"More than one level is called \"{title}\"");
            }
        }
    }
}
