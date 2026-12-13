using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UltimateLazy.Tools.GameData;
using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>One entry of a table: an asset, or an element of a list inside an asset.</summary>
    internal sealed class GameDataRow
    {
        public int Id;
        public UnityEngine.Object Asset;
        public SerializedObject Serialized;

        /// <summary>Path of the list property for a list row; null for an asset row.</summary>
        public string ListPath;

        /// <summary>Index in the list for a list row; -1 for an asset row.</summary>
        public int Index = -1;

        /// <summary>Position in the table before any grouping: by asset name, then list order.</summary>
        public int Order;
        public string Name = string.Empty;
        public string Group;
        public int GroupOrder;
        public readonly List<GameDataIssue> Issues = new List<GameDataIssue>();

        public bool IsListRow => Index >= 0;

        /// <summary>The serialized property of one of the row's fields, or null when it is gone.</summary>
        public SerializedProperty Find(string field)
        {
            if (Asset == null || Serialized == null || string.IsNullOrEmpty(field))
            {
                return null;
            }

            if (!IsListRow)
            {
                return Serialized.FindProperty(field);
            }

            var list = Serialized.FindProperty(ListPath);
            if (list == null || !list.isArray || Index >= list.arraySize)
            {
                return null;
            }

            return list.GetArrayElementAtIndex(Index).FindPropertyRelative(field);
        }

        public bool HasErrors => Issues.Any(issue => issue.Severity == GameDataIssueSeverity.Error);

        public bool HasWarnings =>
            Issues.Any(issue => issue.Severity == GameDataIssueSeverity.Warning);

        /// <summary>The worst issue reported for a field, if any.</summary>
        public bool TryGetIssue(string field, out GameDataIssue worst)
        {
            worst = default;
            var isFound = false;

            foreach (var issue in Issues)
            {
                if (issue.Field != field)
                {
                    continue;
                }

                if (!isFound || issue.Severity > worst.Severity)
                {
                    worst = issue;
                    isFound = true;
                }
            }

            return isFound;
        }
    }

    /// <summary>A tab's data: the assets found in the project, their rows and what is wrong with them.</summary>
    internal sealed class GameDataTable : IDisposable
    {
        public readonly GameDataSchema Schema;
        public readonly List<UnityEngine.Object> Assets = new List<UnityEngine.Object>();
        public readonly List<GameDataRow> Rows = new List<GameDataRow>();

        /// <summary>Problems that belong to the table as a whole, not to one row.</summary>
        public readonly List<GameDataIssue> TableIssues = new List<GameDataIssue>();

        private readonly List<SerializedObject> _serialized = new List<SerializedObject>();

        public int ErrorCount { get; private set; }
        public int WarningCount { get; private set; }

        /// <summary>
        /// Path of the field rows are grouped by. Starts as the one set in the code; empty for
        /// no groups. Call <see cref="Regroup"/> after changing it.
        /// </summary>
        public string GroupBy;

        public GameDataTable(GameDataSchema schema)
        {
            Schema = schema;
            GroupBy = schema.GroupBy;
        }

        /// <summary>Puts the rows in groups again, after <see cref="GroupBy"/> changed.</summary>
        public void Regroup()
        {
            UpdateNamesAndGroups();
            SortByGroup();
        }

        private void SortByGroup()
        {
            var sorted = Rows.OrderBy(row => row.GroupOrder)
                .ThenBy(row => row.Group ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(row => row.Order)
                .ToList();
            Rows.Clear();
            Rows.AddRange(sorted);
        }

        public void Dispose()
        {
            foreach (var serialized in _serialized)
            {
                serialized.Dispose();
            }

            _serialized.Clear();
        }

        /// <summary>Reads the assets again, rebuilds the rows and checks them.</summary>
        public void Refresh()
        {
            Dispose();
            Assets.Clear();
            Rows.Clear();
            Assets.AddRange(FindAssets(Schema.AssetType));

            var usedIds = new HashSet<int>();

            foreach (var asset in Assets)
            {
                var serialized = new SerializedObject(asset);
                _serialized.Add(serialized);

                if (Schema.Kind != GameDataTableKind.List)
                {
                    Rows.Add(
                        new GameDataRow
                        {
                            Id = MakeId(asset, -1, usedIds),
                            Asset = asset,
                            Serialized = serialized,
                            Order = Rows.Count,
                        }
                    );
                    continue;
                }

                var list = serialized.FindProperty(Schema.ListField.Name);
                if (list == null || !list.isArray)
                {
                    continue;
                }

                for (var i = 0; i < list.arraySize; i++)
                {
                    Rows.Add(
                        new GameDataRow
                        {
                            Id = MakeId(asset, i, usedIds),
                            Asset = asset,
                            Serialized = serialized,
                            Order = Rows.Count,
                            ListPath = list.propertyPath,
                            Index = i,
                        }
                    );
                }
            }

            UpdateNamesAndGroups();
            SortByGroup();
            Validate();
        }

        /// <summary>Checks every row again, after an edit.</summary>
        public void Validate()
        {
            TableIssues.Clear();
            ErrorCount = 0;
            WarningCount = 0;

            foreach (var serialized in _serialized)
            {
                if (serialized.targetObject != null)
                {
                    serialized.UpdateIfRequiredOrScript();
                }
            }

            UpdateNamesAndGroups();

            foreach (var row in Rows)
            {
                row.Issues.Clear();

                if (row.Asset == null)
                {
                    continue;
                }

                foreach (var column in Schema.Columns)
                {
                    CheckColumn(row, column);
                }

                if (!string.IsNullOrEmpty(Schema.NameField) && row.IsListRow)
                {
                    var name = row.Find(Schema.NameField);
                    if (name != null && string.IsNullOrWhiteSpace(name.stringValue))
                    {
                        row.Issues.Add(
                            new GameDataIssue(
                                GameDataIssueSeverity.Warning,
                                "Has no name",
                                Schema.NameField
                            )
                        );
                    }
                }

                RunCustomChecks(GetRowObject(row), row.Issues);
            }

            if (Schema.Kind == GameDataTableKind.List)
            {
                foreach (var asset in Assets)
                {
                    RunCustomChecks(asset, TableIssues);
                }
            }

            foreach (var issue in Rows.SelectMany(row => row.Issues).Concat(TableIssues))
            {
                if (issue.Severity == GameDataIssueSeverity.Error)
                {
                    ErrorCount++;
                }
                else
                {
                    WarningCount++;
                }
            }
        }

        /// <summary>
        /// Adds a row and returns its asset: a new asset next to <paramref name="near"/> for an
        /// asset table, or a new element at the end of the list. Returns null when nothing was
        /// added.
        /// </summary>
        public UnityEngine.Object AddRow(GameDataRow near)
        {
            if (Schema.Kind != GameDataTableKind.List)
            {
                return CreateAsset(near != null ? near.Asset : Assets.FirstOrDefault());
            }

            var asset = near != null ? near.Asset : Assets.FirstOrDefault();
            if (asset == null)
            {
                asset = CreateAsset(null);
                if (asset == null)
                {
                    return null;
                }
            }

            object element;
            try
            {
                element = Activator.CreateInstance(Schema.RowType);
            }
            catch (Exception)
            {
                element = null;
            }

            if (element == null || !(Schema.ListField.GetValue(asset) is IList current))
            {
                // No way to make a fresh element: grow the list, which copies the last one.
                using (var serialized = new SerializedObject(asset))
                {
                    serialized.FindProperty(Schema.ListField.Name).arraySize++;
                    serialized.ApplyModifiedProperties();
                }

                return asset;
            }

            Undo.RecordObject(asset, $"Add {Schema.Name} Row");

            if (Schema.ListField.FieldType.IsArray)
            {
                var grown = Array.CreateInstance(Schema.RowType, current.Count + 1);
                current.CopyTo(grown, 0);
                grown.SetValue(element, current.Count);
                Schema.ListField.SetValue(asset, grown);
            }
            else
            {
                current.Add(element);
            }

            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>Copies a row: the asset file, or the list element right below itself.</summary>
        public void Duplicate(GameDataRow row)
        {
            if (row == null || row.Asset == null)
            {
                return;
            }

            if (!row.IsListRow)
            {
                var path = AssetDatabase.GetAssetPath(row.Asset);
                AssetDatabase.CopyAsset(path, AssetDatabase.GenerateUniqueAssetPath(path));
                return;
            }

            row.Serialized.Update();
            var list = row.Serialized.FindProperty(row.ListPath);
            if (list != null && row.Index < list.arraySize)
            {
                list.InsertArrayElementAtIndex(row.Index);
                row.Serialized.ApplyModifiedProperties();
            }
        }

        /// <summary>Removes rows: asset files go to the system trash, list elements are deleted (with undo).</summary>
        public void Delete(IReadOnlyList<GameDataRow> rows)
        {
            foreach (var row in rows.Where(row => !row.IsListRow && row.Asset != null))
            {
                AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(row.Asset));
            }

            // Highest index first, so deleting one element doesn't shift the ones still to go.
            foreach (
                var group in rows.Where(row => row.IsListRow && row.Asset != null)
                    .GroupBy(row => row.Asset)
            )
            {
                var serialized = group.First().Serialized;
                serialized.Update();
                var list = serialized.FindProperty(group.First().ListPath);
                if (list == null)
                {
                    continue;
                }

                foreach (
                    var index in group
                        .Select(row => row.Index)
                        .Distinct()
                        .OrderByDescending(index => index)
                )
                {
                    if (index < list.arraySize)
                    {
                        list.DeleteArrayElementAtIndex(index);
                    }
                }

                serialized.ApplyModifiedProperties();
            }
        }

        /// <summary>Text shown for a row in issue lists: "Slime", or "Levels 3" for an unnamed list row.</summary>
        public string Describe(GameDataRow row)
        {
            return string.IsNullOrEmpty(row.Name) ? Schema.Name : row.Name;
        }

        private UnityEngine.Object CreateAsset(UnityEngine.Object near)
        {
            var typeName = ObjectNames.NicifyVariableName(Schema.AssetType.Name);
            string path;

            if (near != null)
            {
                var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(near))
                    ?.Replace('\\', '/');
                path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/New {typeName}.asset");
            }
            else
            {
                path = EditorUtility.SaveFilePanelInProject(
                    $"Create {typeName}",
                    $"New {typeName}",
                    "asset",
                    $"Choose where to save the first {typeName} asset."
                );
            }

            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            var asset = ScriptableObject.CreateInstance(Schema.AssetType);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private void UpdateNamesAndGroups()
        {
            var isSplitByAsset = Schema.Kind == GameDataTableKind.List && Assets.Count > 1;

            foreach (var row in Rows)
            {
                if (row.Asset == null)
                {
                    continue;
                }

                if (!row.IsListRow)
                {
                    row.Name = row.Asset.name;
                }
                else
                {
                    var name = row.Find(Schema.NameField);
                    row.Name =
                        name != null && !string.IsNullOrWhiteSpace(name.stringValue)
                            ? name.stringValue
                            : $"{Schema.Name} {row.Index + 1}";
                }

                row.Group = null;
                row.GroupOrder = 0;

                var group = row.Find(GroupBy);
                if (group != null)
                {
                    var column = Schema.Columns.FirstOrDefault(candidate =>
                        candidate.Field == GroupBy
                    );
                    row.Group = GetDisplayValue(
                        group,
                        column?.Title ?? group.displayName,
                        out row.GroupOrder
                    );
                }
                else if (isSplitByAsset)
                {
                    row.Group = row.Asset.name;
                }
            }
        }

        private static string GetDisplayValue(
            SerializedProperty property,
            string title,
            out int order
        )
        {
            order = 0;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Enum:
                    order = property.enumValueIndex;
                    var names = property.enumDisplayNames;
                    return order >= 0 && order < names.Length ? names[order] : "(none)";
                case SerializedPropertyType.String:
                    return string.IsNullOrEmpty(property.stringValue)
                        ? "(empty)"
                        : property.stringValue;
                case SerializedPropertyType.Boolean:
                    order = property.boolValue ? 0 : 1;
                    return property.boolValue ? title : $"Not {title}";
                case SerializedPropertyType.ObjectReference:
                    return property.objectReferenceValue != null
                        ? property.objectReferenceValue.name
                        : "(none)";
                case SerializedPropertyType.Integer:
                    order = property.intValue;
                    return property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Float:
                    return property.floatValue.ToString(CultureInfo.InvariantCulture);
                default:
                    return "(other)";
            }
        }

        private static void CheckColumn(GameDataRow row, GameDataColumn column)
        {
            var property = row.Find(column.Field);
            if (property == null)
            {
                return;
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    if (column.IsRequired && property.objectReferenceValue == null)
                    {
                        Error(
                            row,
                            column,
                            $"{column.FullTitle} is required and has nothing assigned"
                        );
                    }
                    break;
                case SerializedPropertyType.String:
                    if (column.IsRequired && string.IsNullOrWhiteSpace(property.stringValue))
                    {
                        Error(row, column, $"{column.FullTitle} is required and is empty");
                    }
                    break;
                case SerializedPropertyType.Integer:
                    CheckNumber(row, column, property.longValue);
                    break;
                case SerializedPropertyType.Float:
                    CheckNumber(row, column, property.doubleValue);
                    break;
            }
        }

        private static void CheckNumber(GameDataRow row, GameDataColumn column, double value)
        {
            var text = value.ToString("0.###", CultureInfo.InvariantCulture);

            if (column.HasMin && value < column.Min)
            {
                Error(
                    row,
                    column,
                    $"{column.FullTitle} is {text}, below the minimum of {Format(column.Min)}"
                );
            }

            if (column.HasRange && (value < column.RangeMin || value > column.RangeMax))
            {
                Error(
                    row,
                    column,
                    $"{column.FullTitle} is {text}, outside {Format(column.RangeMin)} to {Format(column.RangeMax)}"
                );
            }
        }

        private static string Format(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void Error(GameDataRow row, GameDataColumn column, string message)
        {
            row.Issues.Add(new GameDataIssue(GameDataIssueSeverity.Error, message, column.Field));
        }

        private object GetRowObject(GameDataRow row)
        {
            if (!row.IsListRow)
            {
                return row.Asset;
            }

            return Schema.ListField.GetValue(row.Asset) is IList list && row.Index < list.Count
                ? list[row.Index]
                : null;
        }

        private static void RunCustomChecks(object target, List<GameDataIssue> into)
        {
            if (!(target is IGameDataValidated validated))
            {
                return;
            }

            var issues = new GameDataIssues();

            try
            {
                validated.Validate(issues);
            }
            catch (Exception exception)
            {
                issues.Error($"Its Validate method failed: {exception.Message}");
            }

            into.AddRange(issues.All);
        }

        private static IEnumerable<UnityEngine.Object> FindAssets(Type type)
        {
            return AssetDatabase
                .FindAssets("t:" + type.Name)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .Select(path => AssetDatabase.LoadAssetAtPath(path, type))
                .Where(asset => asset != null && type.IsInstanceOfType(asset))
                .OrderBy(asset => asset.name, Comparer<string>.Create(EditorUtility.NaturalCompare))
                .ToList();
        }

        /// <summary>An id that stays the same across refreshes, so selection and folding survive them.</summary>
        private static int MakeId(UnityEngine.Object asset, int index, HashSet<int> used)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out var guid, out long _);
            var key = $"{guid}:{index}";
            unchecked
            {
                var hash = 2166136261;
                foreach (var character in key)
                {
                    hash = (hash ^ character) * 16777619;
                }

                var id = (int)(hash & 0x7FFFFFFF);
                while (id == 0 || !used.Add(id))
                {
                    id = id == int.MaxValue ? 1 : id + 1;
                }

                return id;
            }
        }
    }
}
