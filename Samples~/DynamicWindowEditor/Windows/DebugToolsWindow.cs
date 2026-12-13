using UnityEditor;

namespace UltimateLazy.Tools.Editor.Examples
{
    public class DebugToolsWindow : UltimateLazyToolsWindowBase
    {
        protected override string WindowName => "Debug Tools Example";
        protected override WindowLayout Layout => WindowLayout.Sidebar;

        [MenuItem("Tools/The Ultimate Lazy Dev/Examples/Debug Tools Example")]
        public static void ShowWindow()
        {
            GetWindow<DebugToolsWindow>("Debug Tools Example");
        }
    }
}
