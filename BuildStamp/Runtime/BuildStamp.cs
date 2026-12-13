using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace UltimateLazy.Tools
{
    /// <summary>
    /// Tells which commit the running game was made from, so a bug report, a debug overlay or a
    /// log line can say exactly what was being played.
    /// <para>
    /// In a build the values come from a small text file the package writes into the build (and
    /// removes from the project again). In the Editor they are read from Git the first time one
    /// of them is asked for. Outside a Git repository every value is empty.
    /// </para>
    /// </summary>
    public static class BuildStamp
    {
        /// <summary>Name of the Resources text file a build carries its stamp in.</summary>
        public const string ResourceName = "UltimateLazyBuildStamp";

        /// <summary>What <see cref="Label"/> adds to a commit that had uncommitted changes on top.</summary>
        public const string ChangesSuffix = "+changes";

        private const string CommitKey = "commit";
        private const string BranchKey = "branch";
        private const string ChangesKey = "changes";
        private const string BuildTimeKey = "buildTimeUtc";
        private const string BuildTimeFormat = "yyyy-MM-ddTHH:mm:ssZ";

        private static bool _isLoaded;
        private static string _commit = string.Empty;
        private static string _branch = string.Empty;
        private static bool _hasUncommittedChanges;
        private static DateTime? _buildTimeUtc;

        /// <summary>
        /// Where the stamp comes from while running in the Editor: a function that returns the
        /// text <see cref="Serialize"/> makes. The package's editor code sets it; builds ignore it.
        /// </summary>
        public static Func<string> EditorSource { get; set; }

        /// <summary>Short hash of the commit, or an empty string when it is unknown.</summary>
        public static string Commit
        {
            get
            {
                Load();
                return _commit;
            }
        }

        /// <summary>Branch the commit was on, or an empty string when it is unknown.</summary>
        public static string Branch
        {
            get
            {
                Load();
                return _branch;
            }
        }

        /// <summary>True when tracked files had changes that were not committed.</summary>
        public static bool HasUncommittedChanges
        {
            get
            {
                Load();
                return _hasUncommittedChanges;
            }
        }

        /// <summary>When the build was made, in UTC. Null in the Editor and when unknown.</summary>
        public static DateTime? BuildTimeUtc
        {
            get
            {
                Load();
                return _buildTimeUtc;
            }
        }

        /// <summary>True when the commit is known.</summary>
        public static bool IsKnown => !string.IsNullOrEmpty(Commit);

        /// <summary>
        /// The commit ready to show: "1a2b3c4d", or "1a2b3c4d+changes" when there were
        /// uncommitted changes. Empty when the commit is unknown.
        /// </summary>
        public static string Label
        {
            get
            {
                if (!IsKnown)
                {
                    return string.Empty;
                }

                return HasUncommittedChanges ? Commit + ChangesSuffix : Commit;
            }
        }

        /// <summary>Forgets the values, so the next read fetches them again.</summary>
        public static void Reload()
        {
            _isLoaded = false;
        }

        /// <summary>Uses the values in <paramref name="text"/>, as written by <see cref="Serialize"/>.</summary>
        public static void Apply(string text)
        {
            _commit = string.Empty;
            _branch = string.Empty;
            _hasUncommittedChanges = false;
            _buildTimeUtc = null;
            _isLoaded = true;

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            foreach (var line in text.Split('\n'))
            {
                var separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                var key = line.Substring(0, separator).Trim();
                var value = line.Substring(separator + 1).Trim();

                switch (key)
                {
                    case CommitKey:
                        _commit = value;
                        break;
                    case BranchKey:
                        _branch = value;
                        break;
                    case ChangesKey:
                        _hasUncommittedChanges = value == "1";
                        break;
                    case BuildTimeKey:
                        if (
                            DateTime.TryParseExact(
                                value,
                                BuildTimeFormat,
                                CultureInfo.InvariantCulture,
                                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                                out var buildTime
                            )
                        )
                        {
                            _buildTimeUtc = buildTime;
                        }
                        break;
                }
            }
        }

        /// <summary>The text form of a stamp: one "key=value" line per value.</summary>
        public static string Serialize(
            string commit,
            string branch,
            bool hasUncommittedChanges,
            DateTime? buildTimeUtc
        )
        {
            var text = new StringBuilder();
            text.Append(CommitKey).Append('=').Append(OneLine(commit)).Append('\n');
            text.Append(BranchKey).Append('=').Append(OneLine(branch)).Append('\n');
            text.Append(ChangesKey)
                .Append('=')
                .Append(hasUncommittedChanges ? '1' : '0')
                .Append('\n');

            if (buildTimeUtc.HasValue)
            {
                var time = buildTimeUtc.Value.ToUniversalTime();
                text.Append(BuildTimeKey)
                    .Append('=')
                    .Append(time.ToString(BuildTimeFormat, CultureInfo.InvariantCulture))
                    .Append('\n');
            }

            return text.ToString();
        }

        private static void Load()
        {
            if (_isLoaded)
            {
                return;
            }

            if (Application.isEditor && EditorSource != null)
            {
                Apply(EditorSource());
                return;
            }

            var asset = Resources.Load<TextAsset>(ResourceName);
            Apply(asset != null ? asset.text : null);
        }

        private static string OneLine(string value)
        {
            return string.IsNullOrEmpty(value)
                ? string.Empty
                : value.Replace("\r", string.Empty).Replace("\n", " ").Trim();
        }
    }
}
