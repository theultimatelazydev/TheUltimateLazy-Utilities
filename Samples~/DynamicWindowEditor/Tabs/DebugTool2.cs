using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor.Examples
{
    public class DebugTool2 : IUltimateLazyToolWindowTab
    {
        public string WindowName => "Debug Tools Example";
        public string TabName => "Advanced Debug";

        public void OnGUI()
        {
            GUILayout.Label("Advanced Debug Tool", EditorStyles.boldLabel);
            if (GUILayout.Button("Run Advanced Debug"))
            {
                Debug.Log("Advanced Debug Tool Action Executed!");
            }
        }
    }
}
