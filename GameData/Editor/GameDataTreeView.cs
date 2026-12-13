using System;
using System.Collections.Generic;
using System.Linq;
using UltimateLazy.Tools.GameData;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
#if UNITY_6000_2_OR_NEWER
// Unity 6.2 made the IMGUI tree view classes generic and deprecated the old names. These
// aliases keep the code below the same for every Unity version.
using TreeView = UnityEditor.IMGUI.Controls.TreeView<int>;
using TreeViewItem = UnityEditor.IMGUI.Controls.TreeViewItem<int>;
using TreeViewState = UnityEditor.IMGUI.Controls.TreeViewState<int>;
#endif

namespace UltimateLazy.Tools.Editor
{
    /// <summary>The sheet of a Game Data table: a name column, then one editable cell per field.</summary>
    internal sealed class GameDataTreeView : TreeView
    {
        private const float RowHeight = 22f;
        private const float IconSize = 16f;
        private const float NameColumnWidth = 210f;

        private static readonly Color ErrorTint = new Color(0.9f, 0.25f, 0.2f, 0.28f);
        private static readonly Color WarningTint = new Color(0.95f, 0.7f, 0.1f, 0.25f);
        private static readonly Color ErrorFrame = new Color(0.95f, 0.3f, 0.25f, 1f);
        private static readonly Color WarningFrame = new Color(0.95f, 0.75f, 0.15f, 1f);
        private static readonly Color ActiveFrame = new Color(0.35f, 0.65f, 1f, 1f);
        private static readonly Color ScaleColor = new Color(0.2f, 0.6f, 1f, 1f);
        private const float MaxScaleAlpha = 0.42f;

        private readonly GameDataTable _table;
        private readonly Dictionary<GameDataColumn, Vector2> _spans =
            new Dictionary<GameDataColumn, Vector2>();
        private bool _isScaleDirty = true;
        private bool _showColorScale = true;

        /// <summary>The column of the cell that was clicked last, in the selected row; null when none.</summary>
        public GameDataColumn ActiveColumn { get; private set; }

        /// <summary>Tints each number by where it sits among its column's values.</summary>
        public bool ShowColorScale
        {
            get => _showColorScale;
            set
            {
                _showColorScale = value;
                _isScaleDirty = true;
            }
        }

        /// <summary>Raised after a cell was edited.</summary>
        public event Action DataChanged;

        /// <summary>Raised when the rows themselves changed (a rename), so the table must be read again.</summary>
        public event Action RowsChanged;

        /// <summary>Raised when the selection changes.</summary>
        public event Action SelectionChangedByUser;

        /// <summary>Raised on a right click, with the row under the pointer (null on empty space).</summary>
        public event Action<GameDataRow> ContextMenuRequested;

        private sealed class RowItem : TreeViewItem
        {
            public GameDataRow Row;
        }

        public GameDataTreeView(
            TreeViewState state,
            MultiColumnHeaderState headerState,
            GameDataTable table
        )
            : base(state, new GameDataHeader(headerState, table.Schema))
        {
            _table = table;
            rowHeight = RowHeight;
            showAlternatingRowBackgrounds = true;
            showBorder = true;
            columnIndexForTreeFoldouts = 0;
            multiColumnHeader.sortingChanged += _ => Reload();
            Reload();

            // Headings start open; after that, folding one stays folded across refreshes.
            if (state.expandedIDs.Count == 0)
            {
                ExpandAll();
            }
        }

        /// <summary>The columns of a table's sheet: the name, then one per field.</summary>
        public static MultiColumnHeaderState CreateHeaderState(GameDataSchema schema)
        {
            var columns = new List<MultiColumnHeaderState.Column>
            {
                new MultiColumnHeaderState.Column
                {
                    headerContent = new GUIContent("Name"),
                    width = NameColumnWidth,
                    minWidth = 120f,
                    canSort = true,
                    allowToggleVisibility = false,
                    autoResize = true,
                },
            };

            columns.AddRange(
                schema.Columns.Select(column => new MultiColumnHeaderState.Column
                {
                    headerContent = new GUIContent(column.Title, column.Tooltip),
                    width = column.Width,
                    minWidth = 36f,
                    canSort = true,
                    allowToggleVisibility = true,
                    autoResize = false,
                })
            );

            // Rows start in table order; a click on a heading sorts them.
            return new MultiColumnHeaderState(columns.ToArray()) { sortedColumnIndex = -1 };
        }

        /// <summary>The rows that are selected, in table order. Group headings are not rows.</summary>
        public List<GameDataRow> GetSelectedRows()
        {
            var selected = new HashSet<int>(GetSelection());
            return _table.Rows.Where(row => selected.Contains(row.Id)).ToList();
        }

        /// <summary>
        /// Selects a row and scrolls to it. With a field, that field's cell becomes the active
        /// one.
        /// </summary>
        public void SelectRow(GameDataRow row, string field = null)
        {
            SetSelection(new List<int> { row.Id }, TreeViewSelectionOptions.RevealAndFrame);
            ActiveColumn = string.IsNullOrEmpty(field)
                ? null
                : _table.Schema.Columns.FirstOrDefault(column => column.Field == field);
            SelectionChangedByUser?.Invoke();
        }

        /// <summary>The names of the rows as they are shown, top to bottom, without the headings.</summary>
        public List<string> GetShownRowNames()
        {
            return GetRows().OfType<RowItem>().Select(item => item.Row.Name).ToList();
        }

        /// <summary>Call after values changed, so the color scale is worked out again.</summary>
        public void InvalidateScale()
        {
            _isScaleDirty = true;
        }

        /// <summary>
        /// Where a row's number sits among its column's values: 0 for the lowest, 1 for the
        /// highest. False when the column has no numbers or they are all the same.
        /// </summary>
        public bool TryGetScale(GameDataRow row, GameDataColumn column, out float ratio)
        {
            ratio = 0f;
            UpdateSpans();

            if (
                !_spans.TryGetValue(column, out var span)
                || !TryGetNumber(row.Find(column.Field), out var value)
            )
            {
                return false;
            }

            ratio = Mathf.Clamp01((float)((value - span.x) / (span.y - span.x)));
            return true;
        }

        private void UpdateSpans()
        {
            if (!_isScaleDirty)
            {
                return;
            }

            _isScaleDirty = false;
            _spans.Clear();

            foreach (var column in _table.Schema.Columns.Where(column => column.IsNumber))
            {
                var min = double.MaxValue;
                var max = double.MinValue;

                foreach (var row in _table.Rows)
                {
                    if (TryGetNumber(row.Find(column.Field), out var value))
                    {
                        min = Math.Min(min, value);
                        max = Math.Max(max, value);
                    }
                }

                if (max > min)
                {
                    _spans[column] = new Vector2((float)min, (float)max);
                }
            }
        }

        private static bool TryGetNumber(SerializedProperty property, out double value)
        {
            value = 0d;

            if (property == null)
            {
                return false;
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    value = property.longValue;
                    return true;
                case SerializedPropertyType.Float:
                    value = property.doubleValue;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Starts renaming an asset row in place.</summary>
        public void Rename(GameDataRow row)
        {
            var item = FindItem(row.Id, rootItem);
            if (item != null && CanRename(item))
            {
                BeginRename(item);
            }
        }

        protected override TreeViewItem BuildRoot()
        {
            var root = new TreeViewItem
            {
                id = 0,
                depth = -1,
                displayName = "Root",
            };
            var items = new List<TreeViewItem>();
            var isGrouped = _table.Rows.Any(row => row.Group != null);
            string currentGroup = null;
            var groupIndex = 0;
            _isScaleDirty = true;

            foreach (var row in GetSortedRows())
            {
                if (isGrouped && (items.Count == 0 || row.Group != currentGroup))
                {
                    currentGroup = row.Group;
                    groupIndex++;
                    var count = _table.Rows.Count(other => other.Group == currentGroup);
                    items.Add(
                        new TreeViewItem
                        {
                            // Negative ids, so a heading never clashes with a row.
                            id = -groupIndex,
                            depth = 0,
                            displayName = $"{currentGroup ?? "(none)"} ({count})",
                        }
                    );
                }

                items.Add(
                    new RowItem
                    {
                        id = row.Id,
                        depth = isGrouped ? 1 : 0,
                        displayName = row.Name,
                        Row = row,
                    }
                );
            }

            SetupParentsAndChildrenFromDepths(root, items);
            if (root.children == null)
            {
                root.children = new List<TreeViewItem>();
            }

            return root;
        }

        /// <summary>
        /// The table's rows, sorted by the column whose heading was clicked. Groups stay
        /// together and in their order; only the rows inside each one move.
        /// </summary>
        private List<GameDataRow> GetSortedRows()
        {
            var state = multiColumnHeader.state;
            var sorted = state.sortedColumnIndex;
            if (sorted < 0 || sorted >= state.columns.Length)
            {
                return _table.Rows.ToList();
            }

            var column = sorted == 0 ? null : _table.Schema.Columns[sorted - 1];
            var direction = state.columns[sorted].sortedAscending ? 1 : -1;

            var groups = new Dictionary<string, int>();
            foreach (var row in _table.Rows)
            {
                var key = row.Group ?? string.Empty;
                if (!groups.ContainsKey(key))
                {
                    groups[key] = groups.Count;
                }
            }

            var comparer = Comparer<GameDataRow>.Create(
                (a, b) => direction * Compare(a, b, column)
            );

            // OrderBy is stable, so rows with the same value keep their table order.
            return _table
                .Rows.OrderBy(row => groups[row.Group ?? string.Empty])
                .ThenBy(row => row, comparer)
                .ToList();
        }

        private static int Compare(GameDataRow a, GameDataRow b, GameDataColumn column)
        {
            if (column == null)
            {
                return EditorUtility.NaturalCompare(a.Name, b.Name);
            }

            var first = a.Find(column.Field);
            var second = b.Find(column.Field);
            if (first == null || second == null)
            {
                return (first == null ? 1 : 0).CompareTo(second == null ? 1 : 0);
            }

            switch (first.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return first.longValue.CompareTo(second.longValue);
                case SerializedPropertyType.Float:
                    return first.doubleValue.CompareTo(second.doubleValue);
                case SerializedPropertyType.Boolean:
                    return first.boolValue.CompareTo(second.boolValue);
                case SerializedPropertyType.Enum:
                    return first.enumValueIndex.CompareTo(second.enumValueIndex);
                case SerializedPropertyType.String:
                    return EditorUtility.NaturalCompare(first.stringValue, second.stringValue);
                case SerializedPropertyType.ObjectReference:
                    return EditorUtility.NaturalCompare(
                        GetName(first.objectReferenceValue),
                        GetName(second.objectReferenceValue)
                    );
                case SerializedPropertyType.Color:
                    return first.colorValue.grayscale.CompareTo(second.colorValue.grayscale);
                case SerializedPropertyType.Vector2:
                    return first.vector2Value.sqrMagnitude.CompareTo(
                        second.vector2Value.sqrMagnitude
                    );
                case SerializedPropertyType.Vector3:
                    return first.vector3Value.sqrMagnitude.CompareTo(
                        second.vector3Value.sqrMagnitude
                    );
                default:
                    return 0;
            }
        }

        private static string GetName(UnityEngine.Object value)
        {
            return value != null ? value.name : string.Empty;
        }

        protected override bool DoesItemMatchSearch(TreeViewItem item, string search)
        {
            return item is RowItem row
                && row.Row.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        protected override void RowGUI(RowGUIArgs args)
        {
            if (!(args.item is RowItem item))
            {
                var heading = args.rowRect;
                heading.xMin += GetContentIndent(args.item);
                GUI.Label(heading, args.item.displayName, EditorStyles.boldLabel);
                return;
            }

            var row = item.Row;
            if (row.Asset == null || row.Serialized == null || row.Serialized.targetObject == null)
            {
                return;
            }

            row.Serialized.UpdateIfRequiredOrScript();
            EditorGUI.BeginChangeCheck();

            for (var i = 0; i < args.GetNumVisibleColumns(); i++)
            {
                var cell = args.GetCellRect(i);
                var column = args.GetColumn(i);

                if (column == 0)
                {
                    NameCell(cell, item, ref args);
                }
                else
                {
                    ValueCell(cell, row, _table.Schema.Columns[column - 1], args.selected);
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                row.Serialized.ApplyModifiedProperties();
                DataChanged?.Invoke();
            }
        }

        private void NameCell(Rect cell, RowItem item, ref RowGUIArgs args)
        {
            var row = item.Row;
            cell.xMin += GetContentIndent(item);

            var iconRect = new Rect(
                cell.x,
                cell.y + (cell.height - IconSize) * 0.5f,
                IconSize,
                IconSize
            );
            var icon =
                row.HasErrors ? GameDataStyles.ErrorIcon
                : row.HasWarnings ? GameDataStyles.WarningIcon
                : GameDataStyles.OkIcon;

            if (icon != null)
            {
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
            }

            if (row.Issues.Count > 0)
            {
                var tooltip = string.Join("\n", row.Issues.Select(issue => issue.Message));
                GUI.Label(iconRect, new GUIContent(string.Empty, tooltip));
            }

            var textRect = cell;
            textRect.xMin += IconSize + 4f;
            CenterRectUsingSingleLineHeight(ref textRect);

            var nameProperty = row.IsListRow ? row.Find(_table.Schema.NameField) : null;
            if (nameProperty != null)
            {
                Tint(cell, row, _table.Schema.NameField);
                textRect.xMax -= 2f;
                EditorGUI.PropertyField(textRect, nameProperty, GUIContent.none, false);
                return;
            }

            if (!args.isRenaming)
            {
                DefaultGUI.Label(textRect, row.Name, args.selected, args.focused);
            }
        }

        private void ValueCell(Rect cell, GameDataRow row, GameDataColumn column, bool isSelected)
        {
            var property = row.Find(column.Field);
            if (property == null)
            {
                return;
            }

            // The click goes on to the field below; it only says which cell is the active one.
            var current = Event.current;
            if (
                current.type == EventType.MouseDown
                && current.button == 0
                && cell.Contains(current.mousePosition)
            )
            {
                Activate(row, column);
            }

            var hasIssue = Tint(cell, row, column.Field);

            var field = cell;
            field.xMin += 2f;
            field.xMax -= 2f;
            field.y += (field.height - EditorGUIUtility.singleLineHeight) * 0.5f;
            field.height = EditorGUIUtility.singleLineHeight;

            // A nested label width of zero keeps number fields from reserving room for a label.
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 1f;

            if (!RangeCell(field, property, column))
            {
                EditorGUI.PropertyField(field, property, GUIContent.none, false);
            }

            EditorGUIUtility.labelWidth = labelWidth;

            if (current.type == EventType.Repaint)
            {
                if (!hasIssue && _showColorScale && TryGetScale(row, column, out var ratio))
                {
                    var tint = ScaleColor;
                    tint.a = ratio * MaxScaleAlpha;
                    EditorGUI.DrawRect(field, tint);
                }

                if (isSelected && column == ActiveColumn && GetSelection().Count == 1)
                {
                    var frame = cell;
                    frame.yMin += 1f;
                    frame.yMax -= 1f;
                    Frame(frame, ActiveFrame);
                }
            }

            if (hasIssue && row.TryGetIssue(column.Field, out var issue))
            {
                // The field covers most of the tint, so the problem also gets a frame around it.
                if (current.type == EventType.Repaint)
                {
                    Frame(
                        field,
                        issue.Severity == GameDataIssueSeverity.Error ? ErrorFrame : WarningFrame
                    );
                }

                GUI.Label(cell, new GUIContent(string.Empty, issue.Message));
            }
        }

        /// <summary>
        /// Unity draws a [Range] field as a slider, which has no room in a cell. Here it is a
        /// plain number that stays inside the range; the slider is below the table.
        /// </summary>
        private static bool RangeCell(
            Rect field,
            SerializedProperty property,
            GameDataColumn column
        )
        {
            if (!column.HasRange)
            {
                return false;
            }

            if (property.propertyType == SerializedPropertyType.Integer)
            {
                EditorGUI.BeginChangeCheck();
                var value = EditorGUI.IntField(field, property.intValue);
                if (EditorGUI.EndChangeCheck())
                {
                    property.intValue = Mathf.Clamp(
                        value,
                        Mathf.CeilToInt(column.RangeMin),
                        Mathf.FloorToInt(column.RangeMax)
                    );
                }

                return true;
            }

            if (property.propertyType == SerializedPropertyType.Float)
            {
                EditorGUI.BeginChangeCheck();
                var value = EditorGUI.FloatField(field, property.floatValue);
                if (EditorGUI.EndChangeCheck())
                {
                    property.floatValue = Mathf.Clamp(value, column.RangeMin, column.RangeMax);
                }

                return true;
            }

            return false;
        }

        private void Activate(GameDataRow row, GameDataColumn column)
        {
            // Editing a cell of another row moves the selection there, so the panel below the
            // table always talks about the row being edited.
            if (!IsSelected(row.Id))
            {
                SetSelection(new List<int> { row.Id });
            }

            ActiveColumn = column;
            SelectionChangedByUser?.Invoke();
        }

        private static void Frame(Rect rect, Color color)
        {
            const float Thickness = 1f;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, Thickness), color);
            EditorGUI.DrawRect(
                new Rect(rect.x, rect.yMax - Thickness, rect.width, Thickness),
                color
            );
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, Thickness, rect.height), color);
            EditorGUI.DrawRect(
                new Rect(rect.xMax - Thickness, rect.y, Thickness, rect.height),
                color
            );
        }

        private static bool Tint(Rect cell, GameDataRow row, string field)
        {
            if (string.IsNullOrEmpty(field) || !row.TryGetIssue(field, out var issue))
            {
                return false;
            }

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(
                    cell,
                    issue.Severity == GameDataIssueSeverity.Error ? ErrorTint : WarningTint
                );
            }

            return true;
        }

        protected override void SelectionChanged(IList<int> selectedIds)
        {
            // A click on a row's name selects the row, not one of its values.
            ActiveColumn = null;
            SelectionChangedByUser?.Invoke();
        }

        protected override void DoubleClickedItem(int id)
        {
            var row = _table.Rows.FirstOrDefault(candidate => candidate.Id == id);
            if (row != null && row.Asset != null)
            {
                EditorGUIUtility.PingObject(row.Asset);
                Selection.activeObject = row.Asset;
            }
        }

        protected override void ContextClickedItem(int id)
        {
            ContextMenuRequested?.Invoke(
                _table.Rows.FirstOrDefault(candidate => candidate.Id == id)
            );
        }

        protected override void ContextClicked()
        {
            ContextMenuRequested?.Invoke(null);
        }

        protected override bool CanRename(TreeViewItem item)
        {
            // List rows are renamed by typing in their name cell; asset rows rename the file.
            return item is RowItem row && !row.Row.IsListRow;
        }

        protected override Rect GetRenameRect(Rect rowRect, int row, TreeViewItem item)
        {
            var cell = GetCellRectForTreeFoldouts(rowRect);
            cell.xMin += GetContentIndent(item) + IconSize + 4f;
            CenterRectUsingSingleLineHeight(ref cell);
            return cell;
        }

        protected override void RenameEnded(RenameEndedArgs args)
        {
            if (
                !args.acceptedRename
                || string.IsNullOrWhiteSpace(args.newName)
                || args.newName == args.originalName
            )
            {
                return;
            }

            var row = _table.Rows.FirstOrDefault(candidate => candidate.Id == args.itemID);
            if (row == null || row.Asset == null)
            {
                return;
            }

            var error = AssetDatabase.RenameAsset(
                AssetDatabase.GetAssetPath(row.Asset),
                args.newName.Trim()
            );
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogWarning($"[GameData] Could not rename {args.originalName}: {error}");
                return;
            }

            RowsChanged?.Invoke();
        }
    }

    /// <summary>
    /// The sheet's header. Columns that come from one nested struct share a heading above
    /// their own, and a click on a column sorts the rows by it.
    /// </summary>
    internal sealed class GameDataHeader : MultiColumnHeader
    {
        private const float GroupBandHeight = 16f;
        private static readonly Color GroupLine = new Color(0.5f, 0.5f, 0.5f, 0.6f);

        private readonly GameDataSchema _schema;
        private readonly bool _hasGroups;
        private GUIStyle _groupStyle;

        public GameDataHeader(MultiColumnHeaderState state, GameDataSchema schema)
            : base(state)
        {
            _schema = schema;
            _hasGroups = schema.Columns.Any(column => column.Group != null);
            canSort = true;
            height = DefaultGUI.defaultHeight + (_hasGroups ? GroupBandHeight : 0f);
        }

        protected override void ColumnHeaderGUI(
            MultiColumnHeaderState.Column column,
            Rect headerRect,
            int columnIndex
        )
        {
            if (!_hasGroups)
            {
                base.ColumnHeaderGUI(column, headerRect, columnIndex);
                return;
            }

            var band = headerRect;
            band.height = GroupBandHeight;
            var own = headerRect;
            own.yMin += GroupBandHeight;

            var group = GetGroup(columnIndex);
            if (group != null && Event.current.type == EventType.Repaint)
            {
                DrawGroup(band, group, columnIndex);
            }

            base.ColumnHeaderGUI(column, own, columnIndex);
        }

        protected override void AddColumnHeaderContextMenuItems(GenericMenu menu)
        {
            if (state.sortedColumnIndex >= 0)
            {
                menu.AddItem(new GUIContent("Clear Sorting"), false, () => sortedColumnIndex = -1);
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Clear Sorting"));
            }

            menu.AddSeparator(string.Empty);
            base.AddColumnHeaderContextMenuItems(menu);
        }

        private string GetGroup(int columnIndex)
        {
            return columnIndex > 0 && columnIndex <= _schema.Columns.Count
                ? _schema.Columns[columnIndex - 1].Group
                : null;
        }

        private void DrawGroup(Rect band, string group, int columnIndex)
        {
            if (_groupStyle == null)
            {
                _groupStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleLeft,
                    clipping = TextClipping.Clip,
                };
            }

            var visible = state.visibleColumns;
            var position = Array.IndexOf(visible, columnIndex);
            var isFirst = position <= 0 || GetGroup(visible[position - 1]) != group;
            var isLast = position == visible.Length - 1 || GetGroup(visible[position + 1]) != group;

            // A line under the heading, as wide as the columns it covers.
            var line = new Rect(band.x, band.yMax - 1f, band.width, 1f);
            line.xMin += isFirst ? 4f : 0f;
            line.xMax -= isLast ? 4f : 0f;
            EditorGUI.DrawRect(line, GroupLine);

            if (!isFirst)
            {
                return;
            }

            // The name is written once, across every column of the group.
            var label = band;
            label.xMin += 4f;
            for (var next = position + 1; next < visible.Length; next++)
            {
                if (GetGroup(visible[next]) != group)
                {
                    break;
                }

                label.xMax += state.columns[visible[next]].width;
            }

            GUI.Label(label, group, _groupStyle);
        }
    }

    /// <summary>Icons shared by the Game Data window and its sheet.</summary>
    internal static class GameDataStyles
    {
        private static Texture _errorIcon;
        private static Texture _warningIcon;
        private static Texture _okIcon;

        public static Texture ErrorIcon =>
            _errorIcon != null ? _errorIcon : _errorIcon = Load("console.erroricon.sml");

        public static Texture WarningIcon =>
            _warningIcon != null ? _warningIcon : _warningIcon = Load("console.warnicon.sml");

        public static Texture OkIcon => _okIcon != null ? _okIcon : _okIcon = Load("TestPassed");

        private static Texture Load(string name)
        {
            return EditorGUIUtility.IconContent(name)?.image;
        }
    }
}
