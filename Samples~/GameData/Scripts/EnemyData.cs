using System.Collections.Generic;
using UltimateLazy.Tools.GameData;
using UnityEngine;

namespace UltimateLazy.Tools.Samples.GameData
{
    public enum EnemyKind
    {
        Ground,
        Flying,
    }

    /// <summary>
    /// An asset table: every EnemyData asset in the project is a row of the "Enemies" tab,
    /// grouped by kind.
    /// </summary>
    [CreateAssetMenu(menuName = "Game Data Sample/Enemy")]
    [GameDataTable("Enemies", Order = 0, GroupBy = nameof(kind))]
    public class EnemyData : ScriptableObject, IGameDataValidated
    {
        public EnemyKind kind;

        [Min(1)]
        public int health = 10;

        [Min(0)]
        public float speed = 1f;

        public int damage = 1;

        // An error is reported while this is empty.
        [GameDataRequired]
        public ItemData drop;

        [GameDataColumn(Title = "On", Width = 40)]
        public bool isEnabled = true;

        // Lists don't fit in a cell: they are edited below the table when the row is selected.
        public List<string> abilities = new List<string>();

        // Your own checks, on top of the ones the attributes give.
        public void Validate(GameDataIssues issues)
        {
            if (speed <= 0f)
            {
                issues.Warning("Speed is 0, so it never moves", nameof(speed));
            }
        }
    }
}
