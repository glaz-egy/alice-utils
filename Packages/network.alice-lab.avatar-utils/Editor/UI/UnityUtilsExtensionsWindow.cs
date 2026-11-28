using UnityEditor;
using UnityEngine;
using network.alicelab.unityutils.editor.window;

namespace network.alicelab.unityutils.editor
{
    /// <summary>Legacy window type. Use Alice Unity Utils Open; retained for source compatibility.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils.editor", "network.alice-lab.avatar-utils.editor", "AvatarUtilsExtensionsWindow")]
    internal sealed class UnityUtilsExtensionsWindow : EditorWindow
    {
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Extensionsは Alice Unity Utils のメインWindowへ統合されました。", MessageType.Info);
            if (GUILayout.Button("Alice Unity Utilsを開く")) UnityUtilsWindow.Open();
        }
    }
}
