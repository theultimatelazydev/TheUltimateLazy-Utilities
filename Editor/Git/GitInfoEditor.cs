using System;
using UnityEditor;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Cached Git state of the project. Read on editor load and again every time the Editor
    /// regains focus, so a branch switch or a new commit made in a terminal shows up without
    /// a script reload.
    /// </summary>
    [InitializeOnLoad]
    public static class GitInfoEditor
    {
        private static bool _baseBranchResolved;
        private static string _baseBranch;

        /// <summary>True when the project folder is inside a Git work tree.</summary>
        public static bool IsGitRepository { get; private set; }

        /// <summary>Current branch ("HEAD" when detached); empty outside a Git repository.</summary>
        public static string GitBranch { get; private set; } = string.Empty;

        /// <summary>Short hash of the current commit; empty outside a Git repository.</summary>
        public static string GitCommitHash { get; private set; } = string.Empty;

        /// <summary>
        /// Best-guess parent branch. Worked out the first time it is read (it costs a few Git
        /// calls per local branch) and again after a branch switch.
        /// </summary>
        public static string GitBaseBranch
        {
            get
            {
                if (!_baseBranchResolved)
                {
                    _baseBranch = IsGitRepository ? GitUtils.GetTrueBaseBranch(GitBranch) : null;
                    _baseBranchResolved = true;
                }

                return _baseBranch;
            }
        }

        /// <summary>Raised on the main thread when the branch or the commit changed.</summary>
        public static event Action Changed;

        static GitInfoEditor()
        {
            Refresh();
            EditorFocusWatcher.FocusRegained += Refresh;
        }

        /// <summary>Reads the Git state again and raises <see cref="Changed"/> if it moved.</summary>
        public static void Refresh()
        {
            bool isRepository;
            string branch;
            string hash;

            if (GitUtils.TryRunGitCommand("rev-parse --short HEAD", out hash))
            {
                isRepository = true;
                GitUtils.TryRunGitCommand("rev-parse --abbrev-ref HEAD", out branch);
            }
            else
            {
                // Not a repository, Git not installed, or a repository with no commits yet.
                hash = string.Empty;
                isRepository = GitUtils.IsGitRepository();
                branch = string.Empty;
                if (isRepository)
                    GitUtils.TryRunGitCommand("symbolic-ref --short -q HEAD", out branch);
            }

            if (isRepository == IsGitRepository && branch == GitBranch && hash == GitCommitHash)
                return;

            if (branch != GitBranch)
                _baseBranchResolved = false;

            IsGitRepository = isRepository;
            GitBranch = branch;
            GitCommitHash = hash;
            Changed?.Invoke();
        }
    }
}
