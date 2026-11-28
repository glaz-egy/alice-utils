using System.IO;
using UnityEditor.PackageManager;

namespace network.alicelab.unityutils.editor
{
    internal static class ToolLocator
    {
        private static string _packageRoot;

        private static string PackageRoot
        {
            get
            {
                if (_packageRoot == null)
                {
                    var info = PackageInfo.FindForAssembly(typeof(ToolLocator).Assembly);
                    _packageRoot = info != null ? info.resolvedPath : null;
                }

                return _packageRoot;
            }
        }

        public static string ResizeScriptPath => Path.Combine(PackageRoot, "Editor", "Core", "Resize", "ResizeTexture.ps1");

    }
}
