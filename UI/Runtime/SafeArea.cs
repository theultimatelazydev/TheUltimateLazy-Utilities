using UnityEngine;

namespace UltimateLazy.Tools.UI
{
    /// <summary>
    /// Keeps this rect inside the part of the screen that notches, rounded corners and the home
    /// indicator leave free.
    /// <para>
    /// Put it on a child that fills a full-screen canvas and parent the controls to it. Leave
    /// full-screen backgrounds outside of it, so they still reach the edges of the screen.
    /// </para>
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("The Ultimate Lazy Dev/Safe Area")]
    public class SafeArea : MonoBehaviour
    {
        [Tooltip("Keep clear of what the left edge of the screen hides.")]
        [SerializeField]
        private bool _left = true;

        [Tooltip("Keep clear of what the right edge of the screen hides.")]
        [SerializeField]
        private bool _right = true;

        [Tooltip("Keep clear of what the top edge of the screen hides, such as a notch.")]
        [SerializeField]
        private bool _top = true;

        [Tooltip(
            "Keep clear of what the bottom edge of the screen hides, such as the home indicator."
        )]
        [SerializeField]
        private bool _bottom = true;

        private RectTransform _rect;
        private DrivenRectTransformTracker _tracker;
        private Rect _appliedSafeArea;
        private Vector2Int _appliedScreenSize;

        private void OnEnable()
        {
            _appliedScreenSize = Vector2Int.zero;
            Apply();
        }

        private void OnDisable()
        {
            _tracker.Clear();
        }

        private void OnValidate()
        {
            _appliedScreenSize = Vector2Int.zero;
        }

        private void Update()
        {
            var hasChanged =
                Screen.safeArea != _appliedSafeArea
                || Screen.width != _appliedScreenSize.x
                || Screen.height != _appliedScreenSize.y;

            if (hasChanged)
            {
                Apply();
            }
        }

        /// <summary>Fits the rect to the screen's safe area as it is now.</summary>
        public void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            _appliedSafeArea = Screen.safeArea;
            _appliedScreenSize = new Vector2Int(Screen.width, Screen.height);
            Apply(_appliedSafeArea, _appliedScreenSize);
        }

        /// <summary>
        /// Fits the rect to <paramref name="safeArea"/>, given in pixels of a screen of
        /// <paramref name="screenSize"/>.
        /// </summary>
        public void Apply(Rect safeArea, Vector2 screenSize)
        {
            if (_rect == null)
            {
                _rect = (RectTransform)transform;
            }

            GetAnchors(safeArea, screenSize, out var anchorMin, out var anchorMax);

            if (!_left)
            {
                anchorMin.x = 0f;
            }

            if (!_bottom)
            {
                anchorMin.y = 0f;
            }

            if (!_right)
            {
                anchorMax.x = 1f;
            }

            if (!_top)
            {
                anchorMax.y = 1f;
            }

            // Driven properties are not saved with the scene and show as read-only in the
            // Inspector, so previewing another device never leaves changes behind.
            _tracker.Clear();
            _tracker.Add(
                this,
                _rect,
                DrivenTransformProperties.Anchors
                    | DrivenTransformProperties.AnchoredPosition
                    | DrivenTransformProperties.SizeDelta
            );

            _rect.anchorMin = anchorMin;
            _rect.anchorMax = anchorMax;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// The anchors, from 0 to 1, of a safe area given in pixels of a screen of
        /// <paramref name="screenSize"/>. A screen without a size gives the whole rect.
        /// </summary>
        public static void GetAnchors(
            Rect safeArea,
            Vector2 screenSize,
            out Vector2 anchorMin,
            out Vector2 anchorMax
        )
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f)
            {
                anchorMin = Vector2.zero;
                anchorMax = Vector2.one;
                return;
            }

            anchorMin = new Vector2(
                Mathf.Clamp01(safeArea.xMin / screenSize.x),
                Mathf.Clamp01(safeArea.yMin / screenSize.y)
            );
            anchorMax = new Vector2(
                Mathf.Clamp01(safeArea.xMax / screenSize.x),
                Mathf.Clamp01(safeArea.yMax / screenSize.y)
            );
        }
    }
}
