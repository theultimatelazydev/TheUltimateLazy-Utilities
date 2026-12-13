using System;
using System.Threading.Tasks;
using UnityEditor;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Cached Perforce state of the project. Nothing runs until <see cref="Stream"/> is read
    /// for the first time, so projects that don't use Perforce never start p4. From then on
    /// the stream is looked up in the background, and again when the Editor regains focus.
    /// </summary>
    public static class PerforceInfoEditor
    {
        // After p4 fails (server down, VPN off) automatic lookups wait this long.
        private const double RetryDelaySeconds = 60.0;

        private static readonly object PendingLock = new object();
        private static bool _watching;
        private static bool _running;
        private static bool _hasPending;
        private static bool _pendingSucceeded;
        private static string _pendingStream;
        private static double _nextAutomaticRefreshTime;
        private static string _stream = string.Empty;

        /// <summary>
        /// Stream of the current workspace, for example <c>//depot/main</c>. Empty until the
        /// first lookup finishes, and when the workspace has no stream or p4 cannot answer.
        /// Never blocks. Main thread only.
        /// </summary>
        public static string Stream
        {
            get
            {
                if (!_watching)
                    Refresh();

                return _stream;
            }
        }

        /// <summary>Raised on the main thread when <see cref="Stream"/> changed.</summary>
        public static event Action Changed;

        /// <summary>Starts a background lookup of the stream. Main thread only.</summary>
        public static void Refresh()
        {
            if (!_watching)
            {
                _watching = true;
                EditorApplication.update += ApplyPending;
                EditorFocusWatcher.FocusRegained += RefreshAutomatically;
            }

            if (_running || !PerforceUtils.IsP4Installed)
                return;

            _running = true;

            // Unity's settings can only be read here, on the main thread.
            string connectionArguments = PerforceUtils.GetConnectionArguments();

            Task.Run(() =>
            {
                string stream = string.Empty;
                bool succeeded = false;
                try
                {
                    succeeded = PerforceUtils.TryGetCurrentStream(connectionArguments, out stream);
                }
                finally
                {
                    lock (PendingLock)
                    {
                        _pendingStream = stream ?? string.Empty;
                        _pendingSucceeded = succeeded;
                        _hasPending = true;
                    }
                }
            });
        }

        private static void RefreshAutomatically()
        {
            if (EditorApplication.timeSinceStartup >= _nextAutomaticRefreshTime)
                Refresh();
        }

        private static void ApplyPending()
        {
            string stream;
            bool succeeded;

            lock (PendingLock)
            {
                if (!_hasPending)
                    return;

                _hasPending = false;
                stream = _pendingStream;
                succeeded = _pendingSucceeded;
            }

            _running = false;
            _nextAutomaticRefreshTime = succeeded
                ? 0.0
                : EditorApplication.timeSinceStartup + RetryDelaySeconds;

            // A failed lookup keeps the last known stream rather than blanking the title.
            if (!succeeded || stream == _stream)
                return;

            _stream = stream;
            Changed?.Invoke();
        }
    }
}
