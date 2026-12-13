using UnityEditor;

namespace UltimateLazy.Tools.Editor
{
    public class MainWindow : UltimateLazyToolsWindowBase
    {
        protected override string WindowName => "The Ultimate Lazy Tools";
        protected override WindowLayout Layout => WindowLayout.Sidebar;

        protected override float MinHeight => 400f;

        protected override float MinWidth => 600f;

        protected override string DefaultTabName => AboutTab.Name;

        // Menu layout, top to bottom. Items more than 10 apart get a separator between them.
        public const string MenuRoot = "Tools/The Ultimate Lazy Dev/";
        public const int WindowMenuPriority = 0;
        public const int TabMenuPriority = 20;
        public const int ActionMenuPriority = 40;
        public const int AboutMenuPriority = 100;

        [MenuItem(MenuRoot + "Ultimate Lazy Tools", priority = WindowMenuPriority)]
        public static void ShowWindow()
        {
            Open();
        }

        /// <summary>
        /// Opens (or focuses) the tools window, on the given tab when one is named. Every
        /// menu item that leads to a tab goes through here.
        /// </summary>
        public static MainWindow Open(string tabName = null)
        {
            var window = GetWindow<MainWindow>("The Ultimate Lazy Tools");
            if (!string.IsNullOrEmpty(tabName))
                window.ChangeTab(tabName);

            return window;
        }
    }
}
