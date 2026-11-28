using System;
using System.Collections.Generic;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class TextureCompressionUnit
    {
        public Texture2D SourceTexture;
        public bool IsNormalMap;
        public bool HasAlpha;
        public CompressedFormat Format;
        public List<TextureUsage> Usages;

        public float ComplexityScore;
        public int TargetWidth;
        public int TargetHeight;
        public int? ForcedWidth;
        public int? ForcedHeight;
        public CompressedFormat? ForcedFormat;
        public string InputPngPath;
        public string OutputPath;
        public string CacheKey;
        public string CacheExtension;
        public bool FromCache;
        public Exception Error;
    }
}
