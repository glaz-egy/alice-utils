using UnityEditor;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureFormatSelector
    {
        public static bool IsMobileTarget(BuildTarget target) =>
            target == BuildTarget.Android || target == BuildTarget.iOS;

        public static CompressedFormat SelectFormat(BuildTarget target, bool isNormalMap, bool hasAlpha, CompressionPreset preset)
        {
            if (IsMobileTarget(target))
            {
                if (isNormalMap)
                {
                    return CompressedFormat.Astc6x6;
                }

                switch (preset)
                {
                    case CompressionPreset.HighQuality:
                        return CompressedFormat.Astc4x4;
                    case CompressionPreset.Aggressive:
                        return CompressedFormat.Astc8x8;
                    default:
                        return CompressedFormat.Astc6x6;
                }
            }

            if (isNormalMap)
            {
                return CompressedFormat.BC5;
            }

            if (hasAlpha)
            {
                return CompressedFormat.BC7;
            }

            return preset == CompressionPreset.Aggressive ? CompressedFormat.BC1 : CompressedFormat.BC7;
        }

        public static float PresetToQuality(CompressionPreset preset)
        {
            switch (preset)
            {
                case CompressionPreset.HighQuality:
                    return 1.0f;
                case CompressionPreset.Aggressive:
                    return 0.5f;
                default:
                    return 0.8f;
            }
        }

        public static bool IsAstcFormat(CompressedFormat format) =>
            format == CompressedFormat.Astc4x4 || format == CompressedFormat.Astc6x6 || format == CompressedFormat.Astc8x8;
    }
}
