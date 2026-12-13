using UnityEditor;
using UnityEngine;

namespace UltimateLazy.Tools.Editor.Examples
{
    public class UtilityTool : IUltimateLazyToolWindowTab
    {
        public string WindowName => "Utility Tools Example";
        public string TabName => "Utilities";

        public void OnGUI()
        {
            GUILayout.Label("Utility Tool", EditorStyles.boldLabel);
            if (GUILayout.Button("Perform Utility Action"))
            {
                Debug.Log("Utility Tool Action Executed!");
            }
        }
    }
}
