namespace network.alicelab.unityutils.editor
{
    internal static class FormatFallbackMap
    {
        // BC5 (normal maps only) has no safe fallback within the package's current format vocabulary, so it
        // intentionally has none here and a failure there is not retried.
        public static bool TryGetDesktopFallback(CompressedFormat format, out CompressedFormat fallback)
        {
            if (format == CompressedFormat.BC7)
            {
                fallback = CompressedFormat.BC1;
                return true;
            }

            fallback = default;
            return false;
        }

        public static bool TryGetMobileFallback(CompressedFormat format, out CompressedFormat fallback)
        {
            if (format == CompressedFormat.Astc4x4 || format == CompressedFormat.Astc8x8)
            {
                fallback = CompressedFormat.Astc6x6;
                return true;
            }

            fallback = default;
            return false;
        }
    }
}
