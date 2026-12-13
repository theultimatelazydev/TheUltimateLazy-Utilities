using System;
using System.Collections.Generic;
using System.Globalization;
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

        private static readonly double[] Steps = { 0.01, 0.1, 1, 10 };
        private static readonly string[] StepLabels = { "0.01", "0.1", "1", "10" };
        private static readonly double[] WholeSteps = { 1, 10, 100 };
        private static readonly string[] WholeStepLabels = { "1", "10", "100" };

        /// <summary>What the user chose for a table, kept while the window is open.</summary>
        [Serializable]
        private class TableSettings
        {
            public string Table;
            public string GroupBy;
        }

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

        [SerializeField]
        private bool _isColorScale = true;

        [SerializeField]
        private int _stepIndex = 1;

        [SerializeField]
        private int _wholeStepIndex;

        [SerializeField]
        private List<TableSettings> _tableSettings = new List<TableSettings>();

        [SerializeField]
        private string _search = string.Empty;

        // The columns that were shown before a search narrowed them down, and the header they
        // belong to, so they can be put back.
        [NonSerialized]
        private MultiColumnHeaderState _searchHeader;

        [NonSerialized]
        private int[] _columnsBeforeSearch;

        // The column whose value is shown below the table, picked together with the row.
        [NonSerialized]
        private GameDataColumn _detailsColumn;

        // The row whose extra fields are shown. Picked at the start of a frame, because a click
        // changes the selection halfway through one.
        [NonSerialized]
        private GameDataRow _detailsRow;

        [NonSerialized]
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
            _search = string.Empty;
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
                var settings = _tableSettings.Find(candidate => candidate.Table == schema.Name);
                if (settings != null)
                {
                    table.GroupBy = settings.GroupBy;
                }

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
            RestoreColumns();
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
            _tree.ShowColorScale = _isColorScale;
            ApplySearch();
        }

        private void OnDataChanged()
        {
            _current?.Validate();
            _tree?.InvalidateScale();
            Repaint();
        }

        /// <summary>
        /// Groups the rows of the table on screen by a column, or by nothing with an empty
        /// name. The choice is kept for the table while the window is open.
        /// </summary>
        internal void SetGroupBy(string field)
        {
            if (_current == null || _tree == null)
            {
                return;
            }

            var settings = _tableSettings.Find(candidate =>
                candidate.Table == _current.Schema.Name
            );
            if (settings == null)
            {
                settings = new TableSettings { Table = _current.Schema.Name };
                _tableSettings.Add(settings);
            }

            settings.GroupBy = field ?? string.Empty;
            _current.GroupBy = settings.GroupBy;
            _current.Regroup();
            _tree.Reload();
            _tree.ExpandAll();
            Repaint();
        }

        /// <summary>
        /// Filters the sheet. Text found in a row's name keeps those rows, with every column.
        /// Otherwise text found in a column's heading, path or tooltip keeps those columns,
        /// with every row.
        /// </summary>
        internal void SetSearch(string search)
        {
            _search = search ?? string.Empty;
            ApplySearch();
            Repaint();
        }

        private void ApplySearch()
        {
            RestoreColumns();

            if (_tree == null)
            {
                return;
            }

            var search = (_search ?? string.Empty).Trim();
            _tree.searchString = search;

            if (
                search.Length == 0
                || _current.Rows.Any(row =>
                    row.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                )
            )
            {
                return;
            }

            var columns = _current
                .Schema.Columns.Select((column, index) => column.Matches(search) ? index + 1 : 0)
                .Where(index => index > 0)
                .ToList();
            if (columns.Count == 0)
            {
                return;
            }

            // No row has that name but columns do: keep every row and show only those columns.
            var header = _tree.multiColumnHeader.state;
            _searchHeader = header;
            _columnsBeforeSearch = header.visibleColumns;
            header.visibleColumns = new[] { 0 }.Concat(columns).ToArray();
            _tree.searchString = string.Empty;
        }

        private void RestoreColumns()
        {
            if (_searchHeader != null && _columnsBeforeSearch != null)
            {
                _searchHeader.visibleColumns = _columnsBeforeSearch;
            }

            _searchHeader = null;
            _columnsBeforeSearch = null;
        }

        /// <summary>
        /// Moves a number one step up or down, staying inside the limits set by [Min] and
        /// [Range]. Whole numbers have their own step, so they never move by a fraction.
        /// </summary>
        internal void NudgeValue(GameDataRow row, GameDataColumn column, int direction)
        {
            var property = row.Find(column.Field);
            if (property == null)
            {
                return;
            }

            if (property.propertyType == SerializedPropertyType.Integer)
            {
                var step = WholeSteps[Mathf.Clamp(_wholeStepIndex, 0, WholeSteps.Length - 1)];
                property.longValue = (long)Clamp(column, property.longValue + step * direction);
            }
            else if (property.propertyType == SerializedPropertyType.Float)
            {
                // Rounded, so ten steps of 0.1 give 1 and not 0.99999994.
                var step = Steps[Mathf.Clamp(_stepIndex, 0, Steps.Length - 1)];
                property.doubleValue = Clamp(
                    column,
                    Math.Round(property.doubleValue + step * direction, 4)
                );
            }
            else
            {
                return;
            }

            row.Serialized.ApplyModifiedProperties();
            OnDataChanged();
        }

        private static double Clamp(GameDataColumn column, double value)
        {
            if (column.HasRange)
            {
                value = Math.Min(Math.Max(value, column.RangeMin), column.RangeMax);
            }

            if (column.HasMin)
            {
                value = Math.Max(value, column.Min);
            }

            return value;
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
                _detailsColumn = _detailsRow != null ? _tree.ActiveColumn : null;

                if (_detailsColumn == null && _current?.Schema.DetailFields.Count == 0)
                {
                    _detailsRow = null;
                }
            }

            DrawToolbar();

            if (_tree != null)
            {
                DrawSheetToolbar();
            }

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

        /// <summary>The second row of the toolbar, with what only a sheet has.</summary>
        private void DrawSheetToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var grouped = _current.Schema.Columns.FirstOrDefault(column =>
                    column.Field == _current.GroupBy
                );
                var content = new GUIContent(
                    $"Group: {grouped?.FullTitle ?? "None"}",
                    "Puts rows with the same value in this column together under a heading"
                );
                var rect = GUILayoutUtility.GetRect(
                    content,
                    EditorStyles.toolbarDropDown,
                    GUILayout.MinWidth(90f)
                );

                if (
                    EditorGUI.DropdownButton(
                        rect,
                        content,
                        FocusType.Passive,
                        EditorStyles.toolbarDropDown
                    )
                )
                {
                    ShowGroupMenu(rect);
                }

                var isColorScale = GUILayout.Toggle(
                    _isColorScale,
                    new GUIContent(
                        "Color Scale",
                        "Tints each number by where it sits among its column's values"
                    ),
                    EditorStyles.toolbarButton
                );
                if (isColorScale != _isColorScale)
                {
                    _isColorScale = isColorScale;
                    _tree.ShowColorScale = isColorScale;
                }

                GUILayout.FlexibleSpace();

                var search = _searchField.OnToolbarGUI(
                    _search,
                    GUILayout.MinWidth(80f),
                    GUILayout.MaxWidth(220f)
                );
                if (search != _search)
                {
                    SetSearch(search);
                }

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
        }

        private void ShowGroupMenu(Rect rect)
        {
            var menu = new GenericMenu();
            menu.AddItem(
                new GUIContent("None"),
                string.IsNullOrEmpty(_current.GroupBy),
                () => SetGroupBy(string.Empty)
            );
            menu.AddSeparator(string.Empty);

            foreach (var column in _current.Schema.Columns.Where(column => column.CanGroupBy))
            {
                var field = column.Field;
                menu.AddItem(
                    // A slash would open a submenu.
                    new GUIContent(column.FullTitle.Replace('/', '-')),
                    field == _current.GroupBy,
                    () => SetGroupBy(field)
                );
            }

            menu.DropDown(rect);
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
            if (_current == null || _tree == null)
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

            if (_detailsColumn != null)
            {
                DrawValueDetails(row, _detailsColumn);
            }

            DrawExtraFields(row);
        }

        /// <summary>
        /// The value of the active cell with room to work on it: what the field is for, its
        /// limits, a slider when it has a range, and buttons that move it a step at a time.
        /// </summary>
        private void DrawValueDetails(GameDataRow row, GameDataColumn column)
        {
            var property = row.Find(column.Field);
            if (property == null)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{row.Name} › {column.FullTitle}", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(DescribeLimits(column), EditorStyles.miniLabel);
            }

            if (!string.IsNullOrEmpty(column.Tooltip))
            {
                EditorGUILayout.LabelField(column.Tooltip, EditorStyles.wordWrappedMiniLabel);
            }

            var isNumber =
                property.propertyType == SerializedPropertyType.Integer
                || property.propertyType == SerializedPropertyType.Float;

            EditorGUI.BeginChangeCheck();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (!isNumber)
                {
                    EditorGUILayout.PropertyField(property, GUIContent.none, false);
                }
                else
                {
                    if (GUILayout.Button("-", EditorStyles.miniButtonLeft, GUILayout.Width(24f)))
                    {
                        NudgeValue(row, column, -1);
                    }

                    if (GUILayout.Button("+", EditorStyles.miniButtonRight, GUILayout.Width(24f)))
                    {
                        NudgeValue(row, column, 1);
                    }

                    GUILayout.Space(4f);

                    if (!column.HasRange)
                    {
                        EditorGUILayout.PropertyField(property, GUIContent.none, false);
                    }
                    else if (property.propertyType == SerializedPropertyType.Integer)
                    {
                        EditorGUILayout.IntSlider(
                            property,
                            Mathf.CeilToInt(column.RangeMin),
                            Mathf.FloorToInt(column.RangeMax),
                            GUIContent.none
                        );
                    }
                    else
                    {
                        EditorGUILayout.Slider(
                            property,
                            column.RangeMin,
                            column.RangeMax,
                            GUIContent.none
                        );
                    }

                    GUILayout.Space(8f);
                    GUILayout.Label(
                        new GUIContent("Step", "How much the - and + buttons change the value"),
                        EditorStyles.miniLabel,
                        GUILayout.Width(28f)
                    );

                    if (property.propertyType == SerializedPropertyType.Integer)
                    {
                        _wholeStepIndex = EditorGUILayout.Popup(
                            Mathf.Clamp(_wholeStepIndex, 0, WholeSteps.Length - 1),
                            WholeStepLabels,
                            GUILayout.Width(56f)
                        );
                    }
                    else
                    {
                        _stepIndex = EditorGUILayout.Popup(
                            Mathf.Clamp(_stepIndex, 0, Steps.Length - 1),
                            StepLabels,
                            GUILayout.Width(56f)
                        );
                    }
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                row.Serialized.ApplyModifiedProperties();
                OnDataChanged();
            }

            EditorGUILayout.Space(4f);
        }

        private static string DescribeLimits(GameDataColumn column)
        {
            if (column.HasRange)
            {
                return $"Range {Format(column.RangeMin)} to {Format(column.RangeMax)}";
            }

            if (column.HasMin)
            {
                return $"Minimum {Format(column.Min)}";
            }

            return column.IsRequired ? "Required" : string.Empty;
        }

        private static string Format(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private void DrawExtraFields(GameDataRow row)
        {
            var paths = _current.Schema.DetailFields.Where(path => row.Find(path) != null).ToList();
            var properties = paths.Select(row.Find).ToList();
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

                for (var i = 0; i < properties.Count; i++)
                {
                    // A field of a nested struct says which struct it is in.
                    var label = paths[i].Contains(".")
                        ? new GUIContent(
                            string.Join(
                                " › ",
                                paths[i].Split('.').Select(ObjectNames.NicifyVariableName)
                            )
                        )
                        : null;
                    EditorGUILayout.PropertyField(properties[i], label, true);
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
                // The cell the problem is about becomes the active one.
                _tree.SelectRow(row, issue.Field);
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
