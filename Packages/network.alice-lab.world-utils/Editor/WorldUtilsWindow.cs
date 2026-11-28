using network.alicelab.unityutils.workspace;
using UnityEditor;

namespace network.alicelab.worldutils.editor
{
    public static class WorldUtilsWindow
    {
        [MenuItem("Tools/Alice World Utils/Open")]
        public static void Open() => WorkspaceWindow.Open();
    }
}
