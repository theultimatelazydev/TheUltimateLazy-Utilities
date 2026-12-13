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
            "{activeScene} - {applicationTitle} - {platform} - {unityVersion} - {gitBranch}";

        private const string kEditorPrefsKey = "tuld_WindowTitle";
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

        private static string _title = string.Empty;

        // The text being edited in the window; it becomes the title when applied.
        private string _draft;

        public string WindowName => "The Ultimate Lazy Tools";
        public string TabName => "Editor Window Title Modifier";

        [MenuItem(
            "Tools/The Ultimate Lazy Dev/Unity Editor/Editor Window Title Modifier",
            priority = 2
        )]
        public static void ShowWindow()
        {
            var window = EditorWindow.GetWindow<MainWindow>();
            window.ChangeTab("Editor Window Title Modifier");
        }

        static EditorWindowTitleModifier()
        {
            _title = EditorPrefs.GetString(kEditorPrefsKey, DefaultTitle);

            // Unity raises this every time it rebuilds the title (scene change, play mode,
            // platform switch), so staying subscribed keeps the custom title in place.
            EditorApplication.updateMainWindowTitle += UpdateMainWindowTitle;

            GitInfoEditor.Changed += UpdateWindowTitle;
            PerforceInfoEditor.Changed += UpdateWindowTitle;
            EditorApplication.delayCall += UpdateWindowTitle;
        }

        public EditorWindowTitleModifier()
        {
            _draft = _title;
        }

        public void OnGUI()
        {
            EditorGUILayout.LabelField("Window Title", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Type the title you want and put a token in { } wherever a live value should "
                    + "go. Click a token below to add it to the end of the template.\n\n"
                    + "A token with no value (for example {p4Stream} in a Git project) is left "
                    + "out together with the separator before it, so one template works for "
                    + "every project. The template is saved for this computer, not per project.",
                MessageType.Info
            );

            _draft = EditorGUILayout.TextField("Template", _draft);
            EditorGUILayout.LabelField(
                "Preview",
                ParseTitle(_draft),
                EditorStyles.wordWrappedLabel
            );

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(_draft == _title))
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
            _draft = title;
            _title = title;
            EditorPrefs.SetString(kEditorPrefsKey, _title);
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

            string title = ParseTitle(_title);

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
