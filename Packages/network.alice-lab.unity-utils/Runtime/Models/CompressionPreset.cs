namespace network.alicelab.unityutils
{
    public enum TextureResizeMode
    {
        MaxResolution,
        Percentage,
    }

    public enum CompressionPreset
    {
        HighQuality,
        Balanced,
        Aggressive,
    }

    public enum MaxTextureSize
    {
        Unlimited = 0,
        Size256 = 256,
        Size512 = 512,
        Size1024 = 1024,
        Size2048 = 2048,
        Size4096 = 4096,
    }
}
