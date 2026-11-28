using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class TexturePreviewEntry
    {
        public Texture2D Source;
        public bool IsNormalMap;
        public bool IsFrozen;
        public float ComplexityScore;
        public int OriginalWidth;
        public int OriginalHeight;
        public int PredictedWidth;
        public int PredictedHeight;
        public TextureFormat PredictedFormat;
        public long OriginalBytes;
        public long PredictedBytes;
        public TextureExclusionResolver.ExclusionReason Reason;
    }
}
