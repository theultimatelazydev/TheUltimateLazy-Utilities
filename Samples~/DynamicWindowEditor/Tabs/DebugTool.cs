using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor.Examples
{
    public class DebugTool : IUltimateLazyToolWindowTab
    {
        public string WindowName => "Debug Tools Example";
        public string TabName => "Debug";

        public void OnGUI()
        {
            GUILayout.Label("Debug Tool", EditorStyles.boldLabel);
            if (GUILayout.Button("Log Debug Message"))
            {
                Debug.Log("Debug Tool Button Clicked!");
            }
        }
    }
}
