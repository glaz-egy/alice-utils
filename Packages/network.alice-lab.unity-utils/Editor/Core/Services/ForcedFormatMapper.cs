namespace network.alicelab.unityutils.editor
{
    internal static class ForcedFormatMapper
    {
        public static CompressedFormat? Map(ForcedTextureFormat forced)
        {
            switch (forced)
            {
                case ForcedTextureFormat.BC1:
                    return CompressedFormat.BC1;
                case ForcedTextureFormat.BC5:
                    return CompressedFormat.BC5;
                case ForcedTextureFormat.BC7:
                    return CompressedFormat.BC7;
                case ForcedTextureFormat.Astc4x4:
                    return CompressedFormat.Astc4x4;
                case ForcedTextureFormat.Astc6x6:
                    return CompressedFormat.Astc6x6;
                case ForcedTextureFormat.Astc8x8:
                    return CompressedFormat.Astc8x8;
                default:
                    return null;
            }
        }
    }
}
