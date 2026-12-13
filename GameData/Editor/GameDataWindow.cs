using System.Collections.Generic;
using System.Linq;
using UltimateLazy.Tools.GameData;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
#if UNITY_6000_2_OR_NEWER
using TreeViewState = UnityEditor.IMGUI.Controls.TreeViewState<int>;
#endif

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Every gameplay value of the project in one spreadsheet-like window: a tab per table,
    /// a row per entry, a cell per field, and a list of what is wrong with the data.
    /// <para>
    /// Tables come from the code: see <see cref="GameDataTableAttribute"/> and
    /// <see cref="GameDataFormAttribute"/>.
    /// </para>
    /// </summary>
    public class GameDataWindow : EditorWindow
    {
        private const string WindowTitle = "Game Data";
        private const string PackageName = "dev.theultimatelazy.utilities";
        private const float IssueLineHeight = 20f;
        private const int MaxVisibleIssues = 5;
        private const float MaxDetailsHeight = 220f;

        private const string GettingStartedCode =
            "using UltimateLazy.Tools.GameData;\n"
            + "using UnityEngine;\n\n"
            + "[CreateAssetMenu]\n"
            + "[GameDataTable(\"Enemies\")]\n"
            + "public class EnemyData : ScriptableObject\n"
            + "{\n"
            + "    [Min(1)] public int health = 10;\n"
            + "    public float speed = 1f;\n"
            + "}";

        [SerializeField]
        private string _selectedTable;

        [SerializeField]
        private TreeViewState _treeState = new TreeViewState();

        [SerializeField]
        private Vector2 _formScroll;

        [SerializeField]
        private Vector2 _issuesScroll;

        [SerializeField]
        private Vector2 _detailsScroll;

        // The row whose extra fields are shown. Picked at the start of a frame, because a click
        // changes the selection halfway through one.
        [System.NonSerialized]
        private GameDataRow _detailsRow;

        [System.NonSerialized]
        private int _detailsRowId;

        private readonly List<GameDataTable> _tables = new List<GameDataTable>();
        private readonly Dictionary<string, MultiColumnHeaderState> _headerStates =
            new Dictionary<string, MultiColumnHeaderState>();
        private readonly Dictionary<UnityEngine.Object, UnityEditor.Editor> _formEditors =
            new Dictionary<UnityEngine.Object, UnityEditor.Editor>();

        private GameDataTable _current;
        private GameDataTreeView _tree;
        private SearchField _searchField;
        private GUIStyle _issueStyle;
        private GUIStyle _codeStyle;
        private bool _needsRefresh;
        private string _pendingTable;

        [MenuItem(MainWindow.MenuRoot + "Game Data", priority = MainWindow.WindowMenuPriority + 1)]
        public static void ShowWindow()
        {
            Open();
        }

        /// <summary>Opens (or focuses) the Game Data window, on the given table when one is named.</summary>
        public static GameDataWindow Open(string tableName = null)
        {
            var window = GetWindow<GameDataWindow>(WindowTitle);
            if (!string.IsNullOrEmpty(tableName))
            {
                window.SelectTable(tableName);
            }

            return window;
        }

        /// <summary>Shows the table or form with this name, if there is one.</summary>
        public void SelectTable(string tableName)
        {
            var table = _tables.FirstOrDefault(candidate => candidate.Schema.Name == tableName);
            if (table == null || table == _current)
            {
                return;
            }

            _current = table;
            _selectedTable = tableName;
            _treeState = new TreeViewState();
            BuildTree();
            Repaint();
        }

        /// <summary>Reads the project's tables and assets again.</summary>
        public void Refresh()
        {
            _needsRefresh = false;

            foreach (var table in _tables)
            {
                table.Dispose();
            }

            _tables.Clear();

            foreach (var schema in GameDataSchema.FindAll())
            {
                var table = new GameDataTable(schema);
                table.Refresh();
                _tables.Add(table);
            }

            _current =
                _tables.FirstOrDefault(table => table.Schema.Name == _selectedTable)
                ?? _tables.FirstOrDefault();
            _selectedTable = _current?.Schema.Name;

            ClearFormEditors();
            BuildTree();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(WindowTitle);
            minSize = new Vector2(520f, 320f);
            _searchField = new SearchField();
            Undo.undoRedoPerformed += RequestRefresh;
            Refresh();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RequestRefresh;
            ClearFormEditors();

            foreach (var table in _tables)
            {
                table.Dispose();
            }

            _tables.Clear();
            _tree = null;
            _current = null;
        }

        private void OnProjectChange()
        {
            RequestRefresh();
        }

        private void OnFocus()
        {
            // Values may have been edited in the Inspector while this window was in the back.
            _current?.Validate();
        }

        private void RequestRefresh()
        {
            _needsRefresh = true;
            Repaint();
        }

        private void BuildTree()
        {
            _tree = null;

            if (_current == null || _current.Schema.Kind == GameDataTableKind.Form)
            {
                return;
            }

            var name = _current.Schema.Name;
            if (
                !_headerStates.TryGetValue(name, out var headerState)
                || headerState.columns.Length != _current.Schema.Columns.Count + 1
            )
            {
                headerState = GameDataTreeView.CreateHeaderState(_current.Schema);
                _headerStates[name] = headerState;
            }

            _tree = new GameDataTreeView(_treeState, headerState, _current);
            _tree.DataChanged += OnDataChanged;
            _tree.RowsChanged += RequestRefresh;
            _tree.SelectionChangedByUser += Repaint;
            _tree.ContextMenuRequested += ShowContextMenu;
        }

        private void OnDataChanged()
        {
            _current?.Validate();
            Repaint();
        }

        private void OnGUI()
        {
            // Content only changes between frames, never halfway through one, so the layout
            // and repaint passes of a frame always see the same controls.
            if (Event.current.type == EventType.Layout)
            {
                if (_needsRefresh)
                {
                    Refresh();
                }

                if (_pendingTable != null)
                {
                    SelectTable(_pendingTable);
                    _pendingTable = null;
                }

                _detailsRow = FindDetailsRow();
            }

            DrawToolbar();

            if (_current == null)
            {
                DrawGettingStarted();
                return;
            }

            if (_current.Schema.Kind == GameDataTableKind.Form)
            {
                DrawForm();
            }
            else
            {
                DrawSheet();
            }

            DrawIssues();
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                foreach (var table in _tables)
                {
                    var isCurrent = table == _current;
                    var icon =
                        table.ErrorCount > 0 ? GameDataStyles.ErrorIcon
                        : table.WarningCount > 0 ? GameDataStyles.WarningIcon
                        : null;
                    var content = new GUIContent(table.Schema.Name, icon, DescribeCounts(table));

                    if (
                        GUILayout.Toggle(isCurrent, content, EditorStyles.toolbarButton)
                        && !isCurrent
                    )
                    {
                        _pendingTable = table.Schema.Name;
                        Repaint();
                    }
                }

                GUILayout.FlexibleSpace();

                if (_tree != null)
                {
                    _tree.searchString = _searchField.OnToolbarGUI(
                        _tree.searchString,
                        GUILayout.MinWidth(80f),
                        GUILayout.MaxWidth(200f)
                    );

                    if (
                        GUILayout.Button(
                            new GUIContent("Add Row", "Adds an entry to this table"),
                            EditorStyles.toolbarButton
                        )
                    )
                    {
                        EditorApplication.delayCall += AddRow;
                    }
                }

                if (
                    GUILayout.Button(
                        new GUIContent("Refresh", "Reads the assets and checks them again"),
                        EditorStyles.toolbarButton
                    )
                )
                {
                    RequestRefresh();
                }

                var warnings = _tables.Sum(table => table.WarningCount);
                var errors = _tables.Sum(table => table.ErrorCount);
                GUILayout.Label(
                    new GUIContent(
                        warnings.ToString(),
                        GameDataStyles.WarningIcon,
                        "Warnings in every table"
                    ),
                    EditorStyles.toolbarButton
                );
                GUILayout.Label(
                    new GUIContent(
                        errors.ToString(),
                        GameDataStyles.ErrorIcon,
                        "Errors in every table"
                    ),
                    EditorStyles.toolbarButton
                );
            }
        }

        private static string DescribeCounts(GameDataTable table)
        {
            if (table.ErrorCount == 0 && table.WarningCount == 0)
            {
                return "No problems";
            }

            return $"{table.ErrorCount} errors, {table.WarningCount} warnings";
        }

        private void DrawGettingStarted()
        {
            if (_codeStyle == null)
            {
                _codeStyle = new GUIStyle(EditorStyles.textArea)
                {
                    wordWrap = false,
                    richText = false,
                };
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Nothing to show yet. Put [GameDataTable(\"Enemies\")] on a ScriptableObject class and "
                    + "every asset of that class becomes a row here, with a column for each field. "
                    + "The same attribute on a list field makes a row of each element, and "
                    + "[GameDataForm(\"Globals\")] shows an asset as a form.",
                MessageType.Info
            );
            EditorGUILayout.Space();
            EditorGUILayout.SelectableLabel(
                GettingStartedCode,
                _codeStyle,
                GUILayout.Height(EditorGUIUtility.singleLineHeight * 10.5f)
            );
            EditorGUILayout.Space();

            if (
                GUILayout.Button(
                    "Import the Game Data Sample from the Package Manager",
                    GUILayout.Height(24f)
                )
            )
            {
                UnityEditor.PackageManager.UI.Window.Open(PackageName);
            }
        }

        private void DrawSheet()
        {
            if (_current.Rows.Count == 0)
            {
                var typeName = ObjectNames.NicifyVariableName(_current.Schema.AssetType.Name);
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(
                    _current.Assets.Count == 0
                        ? $"There is no {typeName} asset in the project yet."
                        : $"\"{_current.Schema.Name}\" has no rows yet.",
                    MessageType.Info
                );

                if (GUILayout.Button("Add the First Row", GUILayout.Height(24f)))
                {
                    EditorApplication.delayCall += AddRow;
                }

                GUILayout.FlexibleSpace();
                return;
            }

            var rect = GUILayoutUtility.GetRect(0f, 100000f, 0f, 100000f);
            _tree.OnGUI(rect);
            DrawDetails();
        }

        private GameDataRow FindDetailsRow()
        {
            if (_current == null || _tree == null || _current.Schema.DetailFields.Count == 0)
            {
                return null;
            }

            var selected = _tree.GetSelectedRows();
            return selected.Count == 1 && selected[0].Asset != null ? selected[0] : null;
        }

        private void DrawDetails()
        {
            var row = _detailsRow;
            if (row == null || row.Asset == null || !_current.Rows.Contains(row))
            {
                return;
            }

            row.Serialized.UpdateIfRequiredOrScript();

            var properties = _current
                .Schema.DetailFields.Select(row.Find)
                .Where(property => property != null)
                .ToList();
            if (properties.Count == 0)
            {
                return;
            }

            // Open the lists of a row the first time it is selected, so they can be read at once.
            if (_detailsRowId != row.Id)
            {
                _detailsRowId = row.Id;
                _detailsScroll = Vector2.zero;
                properties.ForEach(property => property.isExpanded = true);
            }

            EditorGUILayout.LabelField(
                $"{row.Name}: fields that don't fit in a cell",
                EditorStyles.boldLabel
            );

            // As tall as its content, up to a limit, so the table keeps the rest of the window.
            var height =
                properties.Sum(property =>
                    EditorGUI.GetPropertyHeight(property, true)
                    + EditorGUIUtility.standardVerticalSpacing
                ) + 6f;

            using (
                var scroll = new EditorGUILayout.ScrollViewScope(
                    _detailsScroll,
                    GUILayout.Height(Mathf.Min(height, MaxDetailsHeight))
                )
            )
            {
                _detailsScroll = scroll.scrollPosition;
                EditorGUI.BeginChangeCheck();

                foreach (var property in properties)
                {
                    EditorGUILayout.PropertyField(property, true);
                }

                if (EditorGUI.EndChangeCheck())
                {
                    row.Serialized.ApplyModifiedProperties();
                    OnDataChanged();
                }
            }
        }

        private void DrawForm()
        {
            using (var scroll = new EditorGUILayout.ScrollViewScope(_formScroll))
            {
                _formScroll = scroll.scrollPosition;

                if (_current.Assets.Count == 0)
                {
                    var typeName = ObjectNames.NicifyVariableName(_current.Schema.AssetType.Name);
                    EditorGUILayout.Space();
                    EditorGUILayout.HelpBox(
                        $"There is no {typeName} asset in the project yet.",
                        MessageType.Info
                    );

                    if (GUILayout.Button($"Create {typeName}", GUILayout.Height(24f)))
                    {
                        EditorApplication.delayCall += AddRow;
                    }

                    return;
                }

                foreach (var asset in _current.Assets)
                {
                    if (asset == null)
                    {
                        continue;
                    }

                    EditorGUILayout.Space();

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(asset.name, EditorStyles.boldLabel);

                        if (
                            GUILayout.Button(
                                "Show in Project",
                                EditorStyles.miniButton,
                                GUILayout.Width(110f)
                            )
                        )
                        {
                            EditorGUIUtility.PingObject(asset);
                        }
                    }

                    _formEditors.TryGetValue(asset, out var editor);
                    UnityEditor.Editor.CreateCachedEditor(asset, null, ref editor);
                    _formEditors[asset] = editor;

                    EditorGUI.BeginChangeCheck();
                    DrawFormFields(editor);
                    if (EditorGUI.EndChangeCheck())
                    {
                        OnDataChanged();
                    }
                }
            }
        }

        /// <summary>
        /// A custom inspector is drawn as it is. Unity's default one starts with a "Script"
        /// line that says nothing here, so its fields are drawn without it.
        /// </summary>
        private static void DrawFormFields(UnityEditor.Editor editor)
        {
            if (editor.GetType().Name != "GenericInspector")
            {
                editor.OnInspectorGUI();
                return;
            }

            var serialized = editor.serializedObject;
            serialized.UpdateIfRequiredOrScript();

            var property = serialized.GetIterator();
            for (
                var enterChildren = true;
                property.NextVisible(enterChildren);
                enterChildren = false
            )
            {
                if (property.propertyPath != "m_Script")
                {
                    EditorGUILayout.PropertyField(property, true);
                }
            }

            serialized.ApplyModifiedProperties();
        }

        private void DrawIssues()
        {
            var count = _current.Rows.Sum(row => row.Issues.Count) + _current.TableIssues.Count;
            if (count == 0)
            {
                return;
            }

            if (_issueStyle == null)
            {
                _issueStyle = new GUIStyle(EditorStyles.label)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fixedHeight = IssueLineHeight,
                    // No space between the lines, so the list is exactly as tall as its lines
                    // and only scrolls when there are more than fit.
                    margin = new RectOffset(4, 4, 0, 0),
                    imagePosition = ImagePosition.ImageLeft,
                    clipping = TextClipping.Clip,
                };
            }

            EditorGUILayout.LabelField(
                count == 1 ? "1 problem" : $"{count} problems",
                EditorStyles.boldLabel
            );

            var height = Mathf.Min(count, MaxVisibleIssues) * IssueLineHeight + 4f;
            using (
                var scroll = new EditorGUILayout.ScrollViewScope(
                    _issuesScroll,
                    GUILayout.Height(height)
                )
            )
            {
                _issuesScroll = scroll.scrollPosition;

                // Errors first, then warnings, each in table order.
                foreach (
                    var severity in new[]
                    {
                        GameDataIssueSeverity.Error,
                        GameDataIssueSeverity.Warning,
                    }
                )
                {
                    foreach (
                        var issue in _current.TableIssues.Where(issue => issue.Severity == severity)
                    )
                    {
                        IssueLine(null, issue);
                    }

                    foreach (var row in _current.Rows)
                    {
                        foreach (var issue in row.Issues.Where(issue => issue.Severity == severity))
                        {
                            IssueLine(row, issue);
                        }
                    }
                }
            }
        }

        private void IssueLine(GameDataRow row, GameDataIssue issue)
        {
            var icon =
                issue.Severity == GameDataIssueSeverity.Error
                    ? GameDataStyles.ErrorIcon
                    : GameDataStyles.WarningIcon;
            var text = row != null ? $"{row.Name}: {issue.Message}" : issue.Message;

            if (!GUILayout.Button(new GUIContent(text, icon, text), _issueStyle))
            {
                return;
            }

            if (row == null)
            {
                return;
            }

            if (_tree != null)
            {
                _tree.SelectRow(row);
            }
            else if (row.Asset != null)
            {
                EditorGUIUtility.PingObject(row.Asset);
            }
        }

        private void ShowContextMenu(GameDataRow row)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Add Row"), false, AddRow);

            if (row != null)
            {
                var selected = _tree.GetSelectedRows();
                if (!selected.Contains(row))
                {
                    selected = new List<GameDataRow> { row };
                }

                menu.AddItem(new GUIContent("Duplicate"), false, () => DuplicateRow(row));

                if (!row.IsListRow)
                {
                    menu.AddItem(new GUIContent("Rename"), false, () => _tree?.Rename(row));
                }

                menu.AddItem(
                    new GUIContent("Show in Project"),
                    false,
                    () => EditorGUIUtility.PingObject(row.Asset)
                );
                menu.AddSeparator(string.Empty);
                menu.AddItem(
                    new GUIContent(
                        selected.Count == 1 ? "Delete" : $"Delete {selected.Count} Rows"
                    ),
                    false,
                    () => DeleteRows(selected)
                );
            }

            menu.ShowAsContext();
        }

        private void AddRow()
        {
            if (_current == null)
            {
                return;
            }

            var near = _tree?.GetSelectedRows().LastOrDefault();
            var asset = _current.AddRow(near);
            if (asset == null)
            {
                return;
            }

            Refresh();

            // The new entry: the asset itself, or the last element of the list it was added to.
            var added = _current
                ?.Rows.Where(row => row.Asset == asset)
                .OrderBy(row => row.Index)
                .LastOrDefault();
            if (added != null && _tree != null)
            {
                _tree.SelectRow(added);
            }

            Repaint();
        }

        private void DuplicateRow(GameDataRow row)
        {
            _current?.Duplicate(row);
            Refresh();
            Repaint();
        }

        private void DeleteRows(List<GameDataRow> rows)
        {
            if (_current == null || rows.Count == 0)
            {
                return;
            }

            var assets = rows.Count(row => !row.IsListRow);
            if (assets > 0)
            {
                var what =
                    assets == 1
                        ? $"\"{rows.First(row => !row.IsListRow).Name}\""
                        : $"{assets} assets";
                var isConfirmed = EditorUtility.DisplayDialog(
                    "Delete from Game Data",
                    $"Move {what} to the trash? You can get it back from the system trash.",
                    "Move to Trash",
                    "Cancel"
                );

                if (!isConfirmed)
                {
                    return;
                }
            }

            _current.Delete(rows);
            _tree?.SetSelection(new List<int>());
            Refresh();
            Repaint();
        }

        private void ClearFormEditors()
        {
            foreach (var editor in _formEditors.Values)
            {
                if (editor != null)
                {
                    DestroyImmediate(editor);
                }
            }

            _formEditors.Clear();
        }
    }
}
