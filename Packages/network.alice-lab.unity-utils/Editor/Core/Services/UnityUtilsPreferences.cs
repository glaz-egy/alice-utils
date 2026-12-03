using System;
using System.IO;

namespace network.alicelab.unityutils.editor.services
{
    internal static class UnityUtilsPreferences
    {
        internal static readonly string DirectoryPath = GetDirectoryPath();

        internal static string PathFor(string fileName) => DirectoryPath == null ? null : Path.Combine(DirectoryPath, fileName);

        private static string GetDirectoryPath()
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
            return Path.IsPathRooted(root) ? Path.Combine(root, "AliceLab", "AliceUnityUtils") : null;
        }

        internal static void WriteFile(string path, Action<string> write, bool replace = true)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                write(temp);
                if (replace && File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
