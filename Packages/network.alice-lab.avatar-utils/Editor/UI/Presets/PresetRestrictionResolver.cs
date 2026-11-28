using UnityEditor;

namespace network.alicelab.unityutils.editor
{
    internal static class PresetRestrictionResolver
    {
        private const string BuiltInPathPrefix = "Packages/network.alice-lab.avatar-utils/";
        private const string AnyPackagePathPrefix = "Packages/";

        public static PresetRestrictionLevel Classify(TextureCompressorPreset preset)
        {
            if (preset == null)
            {
                return PresetRestrictionLevel.FreelyEditable;
            }

            string path = AssetDatabase.GetAssetPath(preset);
            if (!string.IsNullOrEmpty(path))
            {
                if (path.StartsWith(BuiltInPathPrefix))
                {
                    return PresetRestrictionLevel.BuiltIn;
                }

                if (path.StartsWith(AnyPackagePathPrefix))
                {
                    return PresetRestrictionLevel.FromPackage;
                }
            }

            return preset.Lock ? PresetRestrictionLevel.Locked : PresetRestrictionLevel.FreelyEditable;
        }

        public static bool IsEditable(PresetRestrictionLevel level)
        {
            return level == PresetRestrictionLevel.FreelyEditable;
        }
    }
}
