using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Logger = UnityEngine.Debug;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Fills <see cref="BuildStamp"/>. In the Editor it reads Git when a value is first asked
    /// for. For a build it writes the stamp to a Resources text file right before the build and
    /// removes it right after, so the project folder stays as it was.
    /// </summary>
    [InitializeOnLoad]
    public class BuildStampBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string ResourcesFolder = "Assets/Resources";
        private const string CreatedFolderKey = "UltimateLazy.BuildStamp.CreatedResourcesFolder";

        /// <summary>Project path of the file a build carries its stamp in.</summary>
        public static string AssetPath => $"{ResourcesFolder}/{BuildStamp.ResourceName}.txt";

        public int callbackOrder => 0;

        static BuildStampBuildStep()
        {
            BuildStamp.EditorSource = () => ReadFromGit(null);
            GitInfoEditor.Changed += BuildStamp.Reload;

            // A build that failed never reaches OnPostprocessBuild and leaves the file behind.
            EditorApplication.delayCall += () =>
            {
                if (!BuildPipeline.isBuildingPlayer)
                {
                    RemoveStampFile();
                }
            };
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var text = ReadFromGit(DateTime.UtcNow);

            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
                SessionState.SetBool(CreatedFolderKey, true);
            }

            File.WriteAllText(AssetPath, text);
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceSynchronousImport);

            BuildStamp.Apply(text);
            var label = BuildStamp.IsKnown
                ? BuildStamp.Label
                : "an unknown commit (no Git repository)";
            Logger.Log($"[BuildStamp] Building from {label}.");
            BuildStamp.Reload();
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            RemoveStampFile();
        }

        /// <summary>
        /// The stamp of the project's Git checkout as it is now, in the text form
        /// <see cref="BuildStamp.Apply"/> reads. Every value is empty outside a Git repository.
        /// </summary>
        public static string ReadFromGit(DateTime? buildTimeUtc)
        {
            var commit = string.Empty;
            var branch = string.Empty;
            var hasChanges = false;

            if (GitUtils.TryRunGitCommand("rev-parse --short=8 HEAD", out var hash))
            {
                commit = hash;
                hasChanges = GitUtils.HasUncommittedChanges();

                if (GitUtils.TryRunGitCommand("rev-parse --abbrev-ref HEAD", out var name))
                {
                    branch = name;
                }
            }

            return BuildStamp.Serialize(commit, branch, hasChanges, buildTimeUtc);
        }

        private static void RemoveStampFile()
        {
            if (File.Exists(AssetPath))
            {
                AssetDatabase.DeleteAsset(AssetPath);
            }

            if (!SessionState.GetBool(CreatedFolderKey, false))
            {
                return;
            }

            SessionState.EraseBool(CreatedFolderKey);

            var isEmpty =
                Directory.Exists(ResourcesFolder)
                && Directory.GetFileSystemEntries(ResourcesFolder).Length == 0;
            if (isEmpty)
            {
                AssetDatabase.DeleteAsset(ResourcesFolder);
            }
        }
    }
}
