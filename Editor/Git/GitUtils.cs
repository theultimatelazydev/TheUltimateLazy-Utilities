using Logger = UnityEngine.Debug;

namespace UltimateLazy.Tools.Editor
{
    public static class GitUtils
    {
        public static bool IsGitRepository()
        {
            return TryRunGitCommand("rev-parse --is-inside-work-tree", out var output)
                && output == "true";
        }

        public static string GetCurrentGitBranch()
        {
            return RunGitCommand("rev-parse --abbrev-ref HEAD");
        }

        public static string GetGitCommitHash()
        {
            return RunGitCommand("rev-parse HEAD");
        }

        public static string GetGitCommitHashSimplified()
        {
            return RunGitCommand("rev-parse --short HEAD");
        }

        public static string GetGitRemoteUrl()
        {
            return RunGitCommand("config --get remote.origin.url");
        }

        /// <summary>
        /// True when tracked files have changes that are not committed yet, staged or not.
        /// Untracked files don't count. False outside a Git repository.
        /// </summary>
        public static bool HasUncommittedChanges()
        {
            return TryRunGitCommand("status --porcelain --untracked-files=no", out var output)
                && output.Length > 0;
        }

        /// <summary>
        /// Runs a Git command and returns what it printed, trimmed. Returns null (and logs an
        /// error) when Git could not be started. A command that fails returns whatever it
        /// printed to standard output, usually an empty string; use
        /// <see cref="TryRunGitCommand"/> to tell success from failure.
        /// </summary>
        public static string RunGitCommand(string arguments)
        {
            var result = CommandLineRunner.Run("git", arguments);
            if (!result.Started)
            {
                Logger.LogError($"Error executing Git command: {result.Error}");
                return null;
            }

            return result.Output;
        }

        /// <summary>
        /// Runs a Git command without logging anything. Returns true only when Git ran and
        /// exited with code 0; <paramref name="output"/> is never null.
        /// </summary>
        public static bool TryRunGitCommand(string arguments, out string output)
        {
            var result = CommandLineRunner.Run("git", arguments);
            output = result.Output ?? string.Empty;
            return result.Succeeded;
        }

        /// <summary>
        /// Best guess at the branch the given branch was created from: the other local branch
        /// whose common ancestor with it is the most recent. Returns null when there is no
        /// other local branch.
        /// </summary>
        public static string GetTrueBaseBranch(string currentBranch)
        {
            if (string.IsNullOrEmpty(currentBranch))
                return null;

            if (
                !TryRunGitCommand(
                    "for-each-ref --format=%(refname:short) refs/heads",
                    out var branchesOutput
                ) || string.IsNullOrEmpty(branchesOutput)
            )
            {
                return null;
            }

            string closestBranch = null;
            string closestMergeBase = null;

            foreach (var branch in branchesOutput.Split('\n'))
            {
                var branchName = branch.Trim();
                if (branchName.Length == 0 || branchName == currentBranch)
                    continue;

                if (
                    !TryRunGitCommand($"merge-base {currentBranch} {branchName}", out var mergeBase)
                    || string.IsNullOrEmpty(mergeBase)
                )
                {
                    continue; // No shared history with this branch
                }

                // Check if this is the closest branch (most recent common ancestor)
                if (
                    string.IsNullOrEmpty(closestMergeBase)
                    || IsMergeBaseCloser(mergeBase, closestMergeBase)
                )
                {
                    closestBranch = branchName;
                    closestMergeBase = mergeBase;
                }
            }

            return closestBranch;
        }

        private static bool IsMergeBaseCloser(string mergeBaseA, string mergeBaseB)
        {
            // Compare two merge bases: the closer one will have a more recent commit date
            TryRunGitCommand($"show -s --format=%ct {mergeBaseA}", out var commitDateA);
            TryRunGitCommand($"show -s --format=%ct {mergeBaseB}", out var commitDateB);

            if (
                long.TryParse(commitDateA, out var dateA)
                && long.TryParse(commitDateB, out var dateB)
            )
            {
                return dateA > dateB; // Return true if mergeBaseA is more recent
            }

            return false;
        }
    }
}
