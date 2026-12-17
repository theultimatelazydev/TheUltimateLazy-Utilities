/**
 * Thanks to https://github.com/mob-sakai/MainWindowTitleModifierForUnity
 */

using System;
using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor
{
    [InitializeOnLoad]
    public class EditorWindowTitleModifier : IUltimateLazyToolWindowTab
    {
        public const string DefaultTitle =
            "{activeScene} - {applicationTitle} - {platform} - {unityVersion}"
            + " - {gitBranch} ({gitCommit})";

        // EditorPrefs: one template for every project on this computer.
        private const string kEditorPrefsKey = "tuld_WindowTitle";

        // EditorUserSettings (the project's UserSettings folder): this project's own template.
        private const string kProjectSettingKey = "tuld_WindowTitle";
        private const float kTokenButtonWidth = 150f;

        private sealed class Token
        {
            public readonly string Name;
            public readonly string Description;
            public readonly Func<string> Resolve;

            public Token(string name, string description, Func<string> resolve)
            {
                Name = name;
                Description = description;
                Resolve = resolve;
            }

            public string Text => "{" + Name + "}";
        }

        // Add a line here to add a token: it shows up in the window and works in the template.
        private static readonly Token[] Tokens =
        {
            new Token("activeScene", "Name of the open scene", () => _activeScene),
            new Token("applicationTitle", "Project folder name", () => _projectName),
            new Token(
                "productName",
                "Product Name from Player Settings",
                () => PlayerSettings.productName
            ),
            new Token("platform", "Active build target", () => _platform),
            new Token("unityVersion", "Editor version", () => _unityVersion),
            new Token("gitBranch", "Current Git branch", () => GitInfoEditor.GitBranch),
            new Token(
                "gitCommit",
                "Short hash of the current Git commit",
                () => GitInfoEditor.GitCommitHash
            ),
            new Token(
                "p4Stream",
                "Perforce stream of the workspace, such as //depot/main",
                () => PerforceInfoEditor.Stream
            ),
        };

        // What Unity last put in its own title, kept so the window can show a preview.
        private static string _activeScene = string.Empty;
        private static string _projectName = string.Empty;
        private static string _platform = string.Empty;
        private static string _unityVersion = string.Empty;

        private static string _computerTitle = string.Empty;

        // Empty when this project has no template of its own.
        private static string _projectTitle = string.Empty;

        // The text being edited in the window, and which of the two templates it is for. It
        // becomes the title when applied.
        private string _draft;
        private bool _draftIsForProject;

        private static bool HasProjectTitle => !string.IsNullOrEmpty(_projectTitle);

        /// <summary>The template in use: this project's own if it has one.</summary>
        private static string ActiveTitle => HasProjectTitle ? _projectTitle : _computerTitle;

        public string WindowName => "The Ultimate Lazy Tools";
        public string TabName => "Editor Window Title Modifier";

        [MenuItem(
            MainWindow.MenuRoot + "Editor Window Title Modifier",
            priority = MainWindow.TabMenuPriority
        )]
        public static void ShowWindow()
        {
            MainWindow.Open("Editor Window Title Modifier");
        }

        static EditorWindowTitleModifier()
        {
            _computerTitle = EditorPrefs.GetString(kEditorPrefsKey, DefaultTitle);
            _projectTitle = EditorUserSettings.GetConfigValue(kProjectSettingKey) ?? string.Empty;

            // Unity raises this every time it rebuilds the title (scene change, play mode,
            // platform switch), so staying subscribed keeps the custom title in place.
            EditorApplication.updateMainWindowTitle += UpdateMainWindowTitle;

            GitInfoEditor.Changed += UpdateWindowTitle;
            PerforceInfoEditor.Changed += UpdateWindowTitle;
            EditorApplication.delayCall += UpdateWindowTitle;
        }

        public EditorWindowTitleModifier()
        {
            _draft = ActiveTitle;
            _draftIsForProject = HasProjectTitle;
        }

        public void OnGUI()
        {
            EditorGUILayout.LabelField("Window Title", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Type the title you want and put a token in { } wherever a live value should "
                    + "go. Click a token below to add it to the end of the template.\n\n"
                    + "A token with no value (for example {p4Stream} in a Git project) is left "
                    + "out together with the separator before it and the brackets around it.\n\n"
                    + "The title is saved for this computer and used by every project. Check the "
                    + "box below to give this project its own title instead; that one is saved "
                    + "in the project's UserSettings folder, which is normally not committed.",
                MessageType.Info
            );

            EditorGUI.BeginChangeCheck();
            bool isForProject = EditorGUILayout.ToggleLeft(
                "Use a different title for this project only",
                _draftIsForProject
            );
            if (EditorGUI.EndChangeCheck())
            {
                GUI.FocusControl(null);
                _draftIsForProject = isForProject;

                // Start from what this project shows now; unchecking goes back to the title
                // for every project.
                _draft = isForProject ? ActiveTitle : _computerTitle;
            }

            _draft = EditorGUILayout.TextField("Template", _draft);
            EditorGUILayout.LabelField(
                "Preview",
                ParseTitle(_draft),
                EditorStyles.wordWrappedLabel
            );

            EditorGUILayout.BeginHorizontal();
            string saved = _draftIsForProject ? _projectTitle : _computerTitle;
            bool hasChanges = _draft != saved || _draftIsForProject != HasProjectTitle;
            using (new EditorGUI.DisabledScope(!hasChanges))
            {
                if (GUILayout.Button("Update Window Title"))
                    Apply(_draft);
            }

            if (GUILayout.Button("Reset to Default"))
                Apply(DefaultTitle);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Tokens", EditorStyles.boldLabel);

            foreach (Token token in Tokens)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(token.Text, GUILayout.Width(kTokenButtonWidth)))
                {
                    // Unfocus first: a focused text field keeps showing its own copy.
                    GUI.FocusControl(null);
                    _draft += token.Text;
                }

                EditorGUILayout.LabelField(token.Description);
                EditorGUILayout.EndHorizontal();
            }
        }

        private void Apply(string title)
        {
            GUI.FocusControl(null);
            SaveTitle(title, _draftIsForProject);

            _draft = title;
            _draftIsForProject = HasProjectTitle;
        }

        private static void SaveTitle(string title, bool forProject)
        {
            if (forProject)
            {
                _projectTitle = title ?? string.Empty;
            }
            else
            {
                // The project gives up its own title and follows the computer's.
                _projectTitle = string.Empty;
                _computerTitle = title ?? string.Empty;
                EditorPrefs.SetString(kEditorPrefsKey, _computerTitle);
            }

            EditorUserSettings.SetConfigValue(kProjectSettingKey, _projectTitle);
            UpdateWindowTitle();
        }

        /// <summary>Asks Unity to rebuild the main window title now.</summary>
        public static void UpdateWindowTitle()
        {
            EditorApplication.UpdateMainWindowTitle();
        }

        private static void UpdateMainWindowTitle(
            ApplicationTitleDescriptor applicationTitleDescriptor
        )
        {
            _activeScene = applicationTitleDescriptor.activeSceneName ?? string.Empty;
            _projectName = applicationTitleDescriptor.projectName ?? string.Empty;
            _platform = applicationTitleDescriptor.targetName ?? string.Empty;
            _unityVersion = applicationTitleDescriptor.unityVersion ?? string.Empty;

            string title = ParseTitle(ActiveTitle);

            // An empty result (blank template, or nothing but empty tokens) keeps Unity's title.
            if (!string.IsNullOrEmpty(title))
                applicationTitleDescriptor.title = title;
        }

        private static string ParseTitle(string title)
        {
            return WindowTitleTemplate.Format(title, ResolveToken);
        }

        private static string ResolveToken(string name)
        {
            foreach (Token token in Tokens)
            {
                if (token.Name == name)
                    return token.Resolve() ?? string.Empty;
            }

            return null;
        }
    }
}
