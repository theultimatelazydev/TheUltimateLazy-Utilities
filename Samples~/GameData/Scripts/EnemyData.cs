using System;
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
    /// A struct inside a row: its fields become columns under a shared "Resistances" heading.
    /// </summary>
    [Serializable]
    public struct Resistances
    {
        [Range(0f, 1f)]
        [Tooltip("Share of fire damage it ignores: 0 takes it all, 1 takes none.")]
        public float fire;

        [Range(0f, 1f)]
        [Tooltip("Share of ice damage it ignores: 0 takes it all, 1 takes none.")]
        public float ice;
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

        // A tooltip is shown on the column's heading and below the table when a cell is clicked.
        [Min(1)]
        [Tooltip("Hit points it starts a fight with.")]
        public int health = 10;

        [Min(0)]
        [Tooltip("How far it moves in a second, in meters.")]
        public float speed = 1f;

        [Tooltip("Hit points it takes from the player with each hit.")]
        public int damage = 1;

        public Resistances resistances;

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
