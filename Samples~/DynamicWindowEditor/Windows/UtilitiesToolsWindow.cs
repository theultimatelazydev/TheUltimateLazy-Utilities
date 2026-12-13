using UnityEditor;

namespace UltimateLazy.Tools.Editor.Examples
{
    public class UtilityToolsWindow : UltimateLazyToolsWindowBase
    {
        protected override string WindowName => "Utility Tools Example";
        protected override WindowLayout Layout => WindowLayout.Tabs;

        [MenuItem(
            "Tools/The Ultimate Lazy Dev/Examples/Dynamic Window Editor/Utility Tools Example"
        )]
        public static void ShowWindow()
        {
            GetWindow<UtilityToolsWindow>("Utility Tools Example");
        }
    }
}
