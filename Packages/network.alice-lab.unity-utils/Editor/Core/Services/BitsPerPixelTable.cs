using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class BitsPerPixelTable
    {
        public static float GetBitsPerPixel(CompressedFormat format)
        {
            switch (format)
            {
                case CompressedFormat.BC1:
                    return 4f;
                case CompressedFormat.Astc6x6:
                    return 3.56f;
                case CompressedFormat.Astc8x8:
                    return 2f;
                default:
                    // BC5, BC7, Astc4x4
                    return 8f;
            }
        }

        public static long EstimateBytes(CompressedFormat format, int width, int height, bool mipmaps)
        {
            float bpp = GetBitsPerPixel(format);

            if (!mipmaps)
            {
                return (long)(width * height * bpp / 8f);
            }

            long total = 0;
            int w = width, h = height;
            while (true)
            {
                total += (long)(w * h * bpp / 8f);
                if (w <= 1 && h <= 1)
                {
                    break;
                }

                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
            }

            return total;
        }
    }
}
