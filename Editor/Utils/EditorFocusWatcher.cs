using System;
using UnityEditor;
using UnityEditorInternal;

namespace UltimateLazy.Tools.Editor
{
    /// <summary>
    /// Tells when the user comes back to the Unity Editor from another app, which is when
    /// things changed outside Unity (a branch switch, a new commit) should be picked up.
    /// </summary>
    public static class EditorFocusWatcher
    {
        // A long pause between editor updates also counts as "was away": it covers setups
        // where the Editor stops updating while it is in the background.
        private const double AwayGapSeconds = 2.0;

        private static bool _wasActive;
        private static double _lastUpdateTime;

        /// <summary>Raised on the main thread when the Editor becomes the active app again.</summary>
        public static event Action FocusRegained;

        static EditorFocusWatcher()
        {
            _wasActive = InternalEditorUtility.isApplicationActive;
            _lastUpdateTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            bool isActive = InternalEditorUtility.isApplicationActive;
            double now = EditorApplication.timeSinceStartup;
            bool wasAway = !_wasActive || now - _lastUpdateTime > AwayGapSeconds;

            _wasActive = isActive;
            _lastUpdateTime = now;

            if (isActive && wasAway)
                FocusRegained?.Invoke();
        }
    }
}
