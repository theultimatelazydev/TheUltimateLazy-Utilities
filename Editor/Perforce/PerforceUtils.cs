using System.Text;
using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Thin wrapper around the Perforce <c>p4</c> command line client.
    /// </summary>
    public static class PerforceUtils
    {
        /// <summary>
        /// p4 talks to a server, so every call gets a timeout: an unreachable server must not
        /// freeze the Editor.
        /// </summary>
        public const int DefaultTimeoutMs = 5000;

        // Prints only the Stream field of the current workspace spec.
        private const string StreamQuery = "-ztag -F %Stream% client -o";

        private static readonly object ExecutableLock = new object();
        private static string _executable;
        private static bool _executableMissing;

        /// <summary>
        /// False once a p4 call found no <c>p4</c> executable. Stays true until then, and is
        /// checked again after the next script reload.
        /// </summary>
        public static bool IsP4Installed
        {
            get
            {
                lock (ExecutableLock)
                    return !_executableMissing;
            }
        }

        /// <summary>
        /// Stream of the current workspace, for example <c>//depot/main</c>. Empty when the
        /// workspace is not a stream workspace or p4 cannot answer. Blocks for up to
        /// <see cref="DefaultTimeoutMs"/>; <see cref="PerforceInfoEditor.Stream"/> is the
        /// cached, non-blocking version. Main thread only.
        /// </summary>
        public static string GetCurrentStream()
        {
            TryGetCurrentStream(GetConnectionArguments(), out var stream);
            return stream;
        }

        /// <summary>
        /// Runs a p4 command with the connection from <see cref="GetConnectionArguments"/> and
        /// returns what it printed, or null when it failed. Main thread only.
        /// </summary>
        public static string RunP4Command(string arguments)
        {
            string connection = GetConnectionArguments();
            string fullArguments = connection.Length > 0 ? connection + " " + arguments : arguments;
            return TryRunP4Command(fullArguments, out var output) ? output : null;
        }

        /// <summary>
        /// Runs a p4 command exactly as given. Returns true only when p4 ran and exited with
        /// code 0 inside the timeout. Touches no Unity API, so it can run on a background
        /// thread.
        /// </summary>
        public static bool TryRunP4Command(
            string arguments,
            out string output,
            int timeoutMs = DefaultTimeoutMs
        )
        {
            output = string.Empty;

            foreach (string candidate in GetExecutableCandidates())
            {
                var result = CommandLineRunner.Run(candidate, arguments, timeoutMs);
                if (!result.Started)
                    continue;

                lock (ExecutableLock)
                    _executable = candidate;

                output = result.Output ?? string.Empty;
                return result.Succeeded;
            }

            lock (ExecutableLock)
                _executableMissing = true;

            return false;
        }

        /// <summary>
        /// Global p4 options (<c>-p</c>, <c>-u</c>, <c>-c</c>) taken from Unity's own Perforce
        /// settings when the project uses Unity's Perforce integration. Empty otherwise, which
        /// leaves p4 to its usual configuration: P4CONFIG files, environment variables or
        /// <c>p4 set</c>. Main thread only.
        /// </summary>
        public static string GetConnectionArguments()
        {
            if (VersionControlSettings.mode != "Perforce")
                return string.Empty;

            var arguments = new StringBuilder();
            AppendOption(arguments, "-p", EditorUserSettings.GetConfigValue("vcPerforceServer"));
            AppendOption(arguments, "-u", EditorUserSettings.GetConfigValue("vcPerforceUsername"));
            AppendOption(arguments, "-c", EditorUserSettings.GetConfigValue("vcPerforceWorkspace"));
            return arguments.ToString();
        }

        /// <summary>Thread-safe stream lookup used by <see cref="PerforceInfoEditor"/>.</summary>
        internal static bool TryGetCurrentStream(string connectionArguments, out string stream)
        {
            string arguments = string.IsNullOrEmpty(connectionArguments)
                ? StreamQuery
                : connectionArguments + " " + StreamQuery;
            return TryRunP4Command(arguments, out stream);
        }

        private static string[] GetExecutableCandidates()
        {
            lock (ExecutableLock)
            {
                if (_executableMissing)
                    return new string[0];
                if (_executable != null)
                    return new[] { _executable };
            }

            if (Application.platform == RuntimePlatform.WindowsEditor)
                return new[] { "p4" };

            // An Editor started from the Hub or the Dock doesn't get the shell's PATH, so the
            // usual install folders are tried as well.
            return new[] { "p4", "/usr/local/bin/p4", "/opt/homebrew/bin/p4" };
        }

        private static void AppendOption(StringBuilder arguments, string option, string value)
        {
            if (string.IsNullOrEmpty(value))
                return;

            if (arguments.Length > 0)
                arguments.Append(' ');

            arguments.Append(option).Append(" \"").Append(value).Append('"');
        }
    }
}
