using System.IO;

namespace network.alicelab.unityutils.workspace
{
    public static class UnityUtilsPaths
    {
        public static string ReadPath(string path)
        {
            if (File.Exists(path)) return path;
            string legacy = path.Replace("ProjectSettings/AliceUnityWorkspace", "ProjectSettings/AliceAvatarWorkspace")
                .Replace("UserSettings/AliceUnityWorkspace", "UserSettings/AliceAvatarWorkspace");
            return legacy != path && File.Exists(legacy) ? legacy : path;
        }
    }
}
