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

        private readonly GameDataTable _table;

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
            : base(state, new MultiColumnHeader(headerState))
        {
            _table = table;
            rowHeight = RowHeight;
            showAlternatingRowBackgrounds = true;
            showBorder = true;
            columnIndexForTreeFoldouts = 0;
            multiColumnHeader.canSort = false;
            multiColumnHeader.height = MultiColumnHeader.DefaultGUI.defaultHeight;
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
                    canSort = false,
                    allowToggleVisibility = false,
                    autoResize = true,
                },
            };

            columns.AddRange(
                schema.Columns.Select(column => new MultiColumnHeaderState.Column
                {
                    headerContent = new GUIContent(column.Title),
                    width = column.Width,
                    minWidth = 36f,
                    canSort = false,
                    allowToggleVisibility = true,
                    autoResize = false,
                })
            );

            return new MultiColumnHeaderState(columns.ToArray());
        }

        /// <summary>The rows that are selected, in table order. Group headings are not rows.</summary>
        public List<GameDataRow> GetSelectedRows()
        {
            var selected = new HashSet<int>(GetSelection());
            return _table.Rows.Where(row => selected.Contains(row.Id)).ToList();
        }

        /// <summary>Selects a row and scrolls to it.</summary>
        public void SelectRow(GameDataRow row)
        {
            SetSelection(new List<int> { row.Id }, TreeViewSelectionOptions.RevealAndFrame);
            SelectionChangedByUser?.Invoke();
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

            foreach (var row in _table.Rows)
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
                    ValueCell(cell, row, _table.Schema.Columns[column - 1]);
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

        private static void ValueCell(Rect cell, GameDataRow row, GameDataColumn column)
        {
            var property = row.Find(column.Field);
            if (property == null)
            {
                return;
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
            EditorGUI.PropertyField(field, property, GUIContent.none, false);
            EditorGUIUtility.labelWidth = labelWidth;

            if (hasIssue && row.TryGetIssue(column.Field, out var issue))
            {
                // The field covers most of the tint, so the problem also gets a frame around it.
                if (Event.current.type == EventType.Repaint)
                {
                    Frame(
                        field,
                        issue.Severity == GameDataIssueSeverity.Error ? ErrorFrame : WarningFrame
                    );
                }

                GUI.Label(cell, new GUIContent(string.Empty, issue.Message));
            }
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
