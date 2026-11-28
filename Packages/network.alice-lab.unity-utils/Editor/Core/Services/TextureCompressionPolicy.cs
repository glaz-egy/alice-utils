using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureCompressionPolicy
    {
        internal static bool IsColorFormat(TextureFormat format) => format == TextureFormat.RGB24
            || format == TextureFormat.RGBA32 || format == TextureFormat.ARGB32 || format == TextureFormat.BGRA32;

        internal static TextureFormat GetFormat(Texture2D source, int width, int height,
            bool compressUncompressed)
        {
            return GetFormat(EditorUserBuildSettings.activeBuildTarget, source.format, width, height, compressUncompressed);
        }

        internal static TextureFormat GetFormat(BuildTarget target, TextureFormat source, int width, int height,
            bool compressUncompressed)
        {
            var format = TextureStorage.GetOutputFormat(source, width, height);
            if (width < 4 || height < 4) return format;
            if (TextureFormatSelector.IsMobileTarget(target))
            {
                // Generated textures may still carry a desktop format on a mobile build.
                switch (source)
                {
                    case TextureFormat.DXT1Crunched:
                    case TextureFormat.ETC_RGB4Crunched:
                        return TextureFormat.ETC_RGB4Crunched;
                    case TextureFormat.DXT5Crunched:
                    case TextureFormat.ETC2_RGBA8Crunched:
                        return TextureFormat.ETC2_RGBA8Crunched;
                    case TextureFormat.BC4:
                        return TextureFormat.EAC_R;
                    case TextureFormat.BC5:
                        return TextureFormat.EAC_RG;
                    case TextureFormat.DXT1:
                    case TextureFormat.DXT5:
                    case TextureFormat.BC7:
                        return TextureFormat.ASTC_6x6;
                }
                return compressUncompressed && IsColorFormat(format) ? TextureFormat.ASTC_6x6 : format;
            }
            return compressUncompressed && IsColorFormat(format) ? TextureFormat.BC7 : format;
        }
    }
}
