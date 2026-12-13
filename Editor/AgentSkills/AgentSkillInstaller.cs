using System.IO;
using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Copies the Claude skill shipped in the package's <c>Skills~</c> folder into the
    /// project, so coding agents working there know what this package already offers.
    /// </summary>
    public static class AgentSkillInstaller
    {
        public const string SkillName = "ultimate-lazy-utilities";

        [MenuItem(
            MainWindow.MenuRoot + "Install Claude Skill",
            priority = MainWindow.ActionMenuPriority + 1
        )]
        public static void InstallClaudeSkill()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(
                typeof(AgentSkillInstaller).Assembly
            );
            if (package == null)
            {
                Debug.LogError("Could not find the package folder to copy the skill from.");
                return;
            }

            string source = Path.Combine(package.resolvedPath, "Skills~", SkillName);
            if (!Directory.Exists(source))
            {
                Debug.LogError($"The skill folder is missing from the package: {source}");
                return;
            }

            string destination = Path.Combine(GetSkillsRoot(), SkillName);
            CopyDirectory(source, destination);
            Debug.Log(
                $"Installed the Claude skill '{SkillName}' (version {package.version}) at {destination}"
            );
        }

        /// <summary>
        /// <c>.claude/skills</c> at the top of the Git repository, since the Unity project
        /// can sit in a subfolder of it; next to the project's Assets folder without Git.
        /// </summary>
        private static string GetSkillsRoot()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            if (
                GitUtils.TryRunGitCommand("rev-parse --show-toplevel", out var topLevel)
                && !string.IsNullOrEmpty(topLevel)
            )
            {
                root = topLevel;
            }

            return Path.Combine(root, ".claude", "skills");
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);

            foreach (string file in Directory.GetFiles(source))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith(".") || name.EndsWith(".meta"))
                    continue;

                File.Copy(file, Path.Combine(destination, name), true);
            }

            foreach (string directory in Directory.GetDirectories(source))
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }
}
