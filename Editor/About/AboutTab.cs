using System;
using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// First tab of the tools window: what the package is, which version is installed and
    /// what it includes, with a button to open each tool.
    /// </summary>
    public class AboutTab : IUltimateLazyToolWindowTab
    {
        public const string Name = "About";

        private const float kActionButtonWidth = 130f;
        private const string DefaultAuthorName = "The Ultimate Lazy Dev";
        private const string TitleModifierCreditUrl =
            "https://github.com/mob-sakai/MainWindowTitleModifierForUnity";

        private sealed class Feature
        {
            public readonly string Name;
            public readonly string Where;
            public readonly string Description;
            public readonly string ActionLabel;
            public readonly Action Action;

            public Feature(
                string name,
                string where,
                string description,
                string actionLabel = null,
                Action action = null
            )
            {
                Name = name;
                Where = where;
                Description = description;
                ActionLabel = actionLabel;
                Action = action;
            }
        }

        // Add a line here when the package gains a tool, so it shows up in the About tab.
        private static readonly Feature[] Features =
        {
            new Feature(
                "Ultimate Lazy Tools window",
                "Tools > The Ultimate Lazy Dev > Ultimate Lazy Tools",
                "This window. Every class that implements IUltimateLazyToolWindowTab shows up "
                    + "here as a tab, so your own editor tools can live in it too."
            ),
            new Feature(
                "Editor Window Title Modifier",
                "Tools > The Ultimate Lazy Dev > Editor Window Title Modifier",
                "Sets the Unity window title from a template: scene, project, platform, Git "
                    + "branch and commit, Perforce stream. One title for the computer, or one "
                    + "per project.",
                "Open",
                () => MainWindow.Open("Editor Window Title Modifier")
            ),
            new Feature(
                "Link XML Editor",
                "Tools > The Ultimate Lazy Dev > Link XML Editor",
                "Keeps Assets/link.xml in sync with a list of assembly-name prefixes, so "
                    + "IL2CPP code stripping doesn't remove types you only reach by reflection.",
                "Open",
                () => MainWindow.Open("Link XML Editor")
            ),
            new Feature(
                "Log Git Commits",
                "Tools > The Ultimate Lazy Dev > Log Git Commits",
                "Prints to the Console every commit on the current branch since it left its "
                    + "base branch.",
                "Log Commits",
                GitLogFetcherEditor.LogGitCommitsSinceBranch
            ),
            new Feature(
                "Git and Perforce helpers for editor scripts",
                "UltimateLazy.Tools.Editor namespace",
                "GitUtils and GitInfoEditor give the branch, commit hash and remote URL and run "
                    + "any Git command. PerforceUtils and PerforceInfoEditor give the stream "
                    + "and run any p4 command with a timeout. CommandLineRunner runs any other "
                    + "command line tool."
            ),
            new Feature(
                "Game Data window",
                "Tools > The Ultimate Lazy Dev > Game Data",
                "Edits game data like a spreadsheet: a tab per table, a row per asset or list "
                    + "element, a cell per field, and a list of what is wrong with the data. "
                    + "Tables come from [GameDataTable] in your code.",
                "Open",
                () => EditorApplication.ExecuteMenuItem(MainWindow.MenuRoot + "Game Data")
            ),
            new Feature(
                "Build stamp",
                "UltimateLazy.Tools.BuildStamp, in builds and in the Editor",
                "Tells the running game which Git commit and branch it was built from, whether "
                    + "there were uncommitted changes and when it was built. Filled in on every "
                    + "build, with nothing left behind in the project."
            ),
            new Feature(
                "Build script helpers",
                "UltimateLazy.Tools.Editor.BuildUtils",
                "For builds started from the command line: read arguments, close the Editor "
                    + "with the right exit code, zip the result and write its SHA-256 checksum."
            ),
            new Feature(
                "Safe Area component",
                "Add Component > The Ultimate Lazy Dev > Safe Area",
                "Keeps a UI rect clear of notches, rounded corners and the home indicator, on "
                    + "the edges you choose. It also follows the Device Simulator in the Editor."
            ),
            new Feature(
                "Grayscale shaders",
                "Shaders under UltimateLazyDev/2D and UltimateLazyDev/UI",
                "Grayscale with an adjustable blend for sprites (Built-in and URP) and for "
                    + "uGUI graphics, with ready-made materials.",
                "Show Materials",
                () => ShowAsset("2D/Runtime/Materials")
            ),
            new Feature(
                "Claude skill",
                "Tools > The Ultimate Lazy Dev > Install Claude Skill",
                "Copies a skill into the project's .claude/skills folder so coding agents use "
                    + "what this package offers instead of writing it again.",
                "Install",
                AgentSkillInstaller.InstallClaudeSkill
            ),
            new Feature(
                "Samples",
                "Window > Package Manager > The Ultimate Lazy Utilities > Samples",
                "Example tabs and windows that show how to add your own tools to this window "
                    + "or build a separate one.",
                "Package Manager",
                () =>
                {
                    if (Package != null)
                        UnityEditor.PackageManager.UI.Window.Open(Package.name);
                }
            ),
        };

        private static UnityEditor.PackageManager.PackageInfo _package;
        private static GUIStyle _titleStyle;

        private static UnityEditor.PackageManager.PackageInfo Package
        {
            get
            {
                if (_package == null)
                {
                    _package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(
                        typeof(AboutTab).Assembly
                    );
                }

                return _package;
            }
        }

        public string WindowName => "The Ultimate Lazy Tools";
        public string TabName => Name;

        [MenuItem(MainWindow.MenuRoot + "About", priority = MainWindow.AboutMenuPriority)]
        private static void ShowWindow()
        {
            MainWindow.Open(Name);
        }

        public void OnGUI()
        {
            if (_titleStyle == null)
                _titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18 };

            var package = Package;

            GUILayout.Label(
                package != null ? package.displayName : "The Ultimate Lazy Utilities",
                _titleStyle
            );
            if (package != null)
            {
                EditorGUILayout.LabelField(
                    $"Version {package.version}, made by {GetAuthorName()}",
                    EditorStyles.miniLabel
                );
                EditorGUILayout.LabelField(package.description, EditorStyles.wordWrappedLabel);
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Readme"))
                ShowAsset("readme.md");
            if (GUILayout.Button("Changelog"))
                ShowAsset("CHANGELOG.md");
            if (GUILayout.Button("License"))
                ShowAsset("LICENSE.md");

            string repositoryUrl = GetRepositoryUrl();
            if (!string.IsNullOrEmpty(repositoryUrl) && GUILayout.Button("GitHub"))
                Application.OpenURL(repositoryUrl);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("What's included", EditorStyles.boldLabel);

            foreach (Feature feature in Features)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(feature.Name, EditorStyles.boldLabel);
                if (
                    feature.Action != null
                    && GUILayout.Button(feature.ActionLabel, GUILayout.Width(kActionButtonWidth))
                )
                {
                    // Run after this GUI pass: the action may switch tabs or open a window.
                    Action action = feature.Action;
                    EditorApplication.delayCall += () => action();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField(feature.Where, EditorStyles.miniLabel);
                EditorGUILayout.LabelField(feature.Description, EditorStyles.wordWrappedLabel);

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Credits", EditorStyles.boldLabel);
            DrawCredit($"Made by {GetAuthorName()}.", "GitHub Profile", GetAuthorUrl());
            DrawCredit(
                "The window title tooling is adapted from MainWindowTitleModifierForUnity by "
                    + "mob-sakai.",
                "View Project",
                TitleModifierCreditUrl
            );
            DrawCredit("Released under the MIT License.", "License", null, "LICENSE.md");
        }

        /// <summary>One credit line with an optional button to a web page or a package file.</summary>
        private static void DrawCredit(
            string text,
            string buttonLabel,
            string url,
            string pathInPackage = null
        )
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(text, EditorStyles.wordWrappedLabel);

            bool hasTarget = !string.IsNullOrEmpty(url) || !string.IsNullOrEmpty(pathInPackage);
            if (hasTarget && GUILayout.Button(buttonLabel, GUILayout.Width(kActionButtonWidth)))
            {
                if (!string.IsNullOrEmpty(url))
                    Application.OpenURL(url);
                else
                    ShowAsset(pathInPackage);
            }

            EditorGUILayout.EndHorizontal();
        }

        private static string GetAuthorName()
        {
            string name = Package != null && Package.author != null ? Package.author.name : null;
            return string.IsNullOrEmpty(name) ? DefaultAuthorName : name;
        }

        /// <summary>The author's page from package.json, or null.</summary>
        private static string GetAuthorUrl()
        {
            string url = Package != null && Package.author != null ? Package.author.url : null;
            return !string.IsNullOrEmpty(url) && url.StartsWith("https://") ? url : null;
        }

        /// <summary>Selects and highlights a file or folder of the package in the Project window.</summary>
        private static void ShowAsset(string pathInPackage)
        {
            if (Package == null)
                return;

            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                Package.assetPath + "/" + pathInPackage
            );
            if (asset == null)
                return;

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        /// <summary>The repository from package.json as a web address, or null.</summary>
        private static string GetRepositoryUrl()
        {
            string url =
                Package != null && Package.repository != null ? Package.repository.url : null;
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://"))
                return null;

            return url.EndsWith(".git") ? url.Substring(0, url.Length - ".git".Length) : url;
        }
    }
}
