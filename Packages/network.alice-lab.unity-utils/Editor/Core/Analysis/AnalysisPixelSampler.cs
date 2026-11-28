using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class AnalysisPixelSampler
    {
        public const int MaxAnalysisDimension = 512;

        public static Color[] SampleDownsampledPixels(Texture2D source, bool isNormalMap, out int width, out int height)
        {
            ComputeDownsampledSize(source.width, source.height, out width, out height);

            var readWrite = isNormalMap ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, readWrite);
            RenderTexture previous = RenderTexture.active;

            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;

                var readable = new Texture2D(width, height, TextureFormat.RGBA32, false, isNormalMap);
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readable.Apply(false);

                Color[] pixels = readable.GetPixels();
                Object.DestroyImmediate(readable);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        public static RenderTexture SampleDownsampledRenderTexture(Texture2D source, bool isNormalMap, out int width, out int height)
        {
            ComputeDownsampledSize(source.width, source.height, out width, out height);

            var readWrite = isNormalMap ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, readWrite);
            Graphics.Blit(source, rt);
            return rt;
        }

        public static void ComputeDownsampledSize(int sourceWidth, int sourceHeight, out int width, out int height)
        {
            int longestSide = Mathf.Max(sourceWidth, sourceHeight);
            if (longestSide <= MaxAnalysisDimension)
            {
                width = sourceWidth;
                height = sourceHeight;
                return;
            }

            float scale = MaxAnalysisDimension / (float)longestSide;
            width = Mathf.Max(1, Mathf.RoundToInt(sourceWidth * scale));
            height = Mathf.Max(1, Mathf.RoundToInt(sourceHeight * scale));
        }
    }
}
