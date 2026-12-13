using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor.Examples
{
    public class UltimateLazyToolsMainWindow : EditorWindow
    {
        private Dictionary<string, List<IUltimateLazyToolWindowTab>> toolsByTab;
        private string[] tabNames;
        private int selectedTabIndex = 0;

        [MenuItem("Tools/The Ultimate Lazy Dev/Examples/Dynamic Window Editor/All Tabs Example")]
        public static void ShowWindow()
        {
            var window = GetWindow<UltimateLazyToolsMainWindow>(
                "Ultimate Lazy Tools: All Tabs Example"
            );
            window.RefreshTools(); // Ensure tools are loaded when the window opens
        }

        private void RefreshTools()
        {
            // Find all classes implementing IUltimateLazyToolWindow
            var toolTypes = AppDomain
                .CurrentDomain.GetAssemblies()
                .SelectMany(assembly => assembly.GetTypes())
                .Where(type =>
                    typeof(IUltimateLazyToolWindowTab).IsAssignableFrom(type)
                    && !type.IsInterface
                    && !type.IsAbstract
                );

            // Group tools by their TabName
            toolsByTab = new Dictionary<string, List<IUltimateLazyToolWindowTab>>();
            foreach (var type in toolTypes)
            {
                var toolInstance = (IUltimateLazyToolWindowTab)Activator.CreateInstance(type);
                if (!toolsByTab.ContainsKey(toolInstance.TabName))
                {
                    toolsByTab[toolInstance.TabName] = new List<IUltimateLazyToolWindowTab>();
                }
                toolsByTab[toolInstance.TabName].Add(toolInstance);
            }

            // Cache tab names for use in GUI
            tabNames = toolsByTab.Keys.ToArray();
        }

        private void OnGUI()
        {
            if (toolsByTab == null || tabNames == null)
            {
                RefreshTools(); // Refresh if not initialized
            }

            // Draw Tabs
            if (tabNames.Length > 0)
            {
                selectedTabIndex = GUILayout.Toolbar(
                    selectedTabIndex,
                    tabNames,
                    GUILayout.Height(25)
                );

                // Draw the content of the selected tab
                GUILayout.Space(10);
                if (toolsByTab.TryGetValue(tabNames[selectedTabIndex], out var toolsInTab))
                {
                    foreach (var tool in toolsInTab)
                    {
                        tool.OnGUI();
                    }
                }
            }
            else
            {
                EditorGUILayout.LabelField("No tools found!", EditorStyles.boldLabel);
            }
        }
    }
}
