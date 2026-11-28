using System;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class ImageMetrics
    {
        private const int GlcmLevels = 16;
        private const int EntropyBins = 256;
        private const int BlockVarianceBlockSize = 16;
        private const int DctBlockSize = 8;
        private const float EdgeDensityThreshold = 0.08f;

        private static readonly double[,] DctBasis = BuildDctBasis(DctBlockSize);

        public static float[] ToLuminance(Color[] pixels)
        {
            var luminance = new float[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                luminance[i] = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            }

            return luminance;
        }

        public static float SobelMeanMagnitude(float[] luminance, int w, int h)
        {
            if (w < 3 || h < 3)
            {
                return 0f;
            }

            double sum = 0;
            int count = 0;

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    float tl = luminance[(y - 1) * w + (x - 1)];
                    float tc = luminance[(y - 1) * w + x];
                    float tr = luminance[(y - 1) * w + (x + 1)];
                    float ml = luminance[y * w + (x - 1)];
                    float mr = luminance[y * w + (x + 1)];
                    float bl = luminance[(y + 1) * w + (x - 1)];
                    float bc = luminance[(y + 1) * w + x];
                    float br = luminance[(y + 1) * w + (x + 1)];

                    float gx = (tr + 2f * mr + br) - (tl + 2f * ml + bl);
                    float gy = (bl + 2f * bc + br) - (tl + 2f * tc + tr);

                    sum += Math.Sqrt(gx * gx + gy * gy);
                    count++;
                }
            }

            return count == 0 ? 0f : (float)(sum / count);
        }

        public static float FrequencyStepMeasure(float[] luminance, int w, int h, int step)
        {
            if (w <= step || h <= step)
            {
                return 0f;
            }

            double sum = 0;
            int count = 0;

            for (int y = 0; y < h - step; y++)
            {
                for (int x = 0; x < w - step; x++)
                {
                    float center = luminance[y * w + x];
                    float right = luminance[y * w + (x + step)];
                    float down = luminance[(y + step) * w + x];

                    sum += Math.Abs(right - center) + Math.Abs(down - center);
                    count++;
                }
            }

            return count == 0 ? 0f : (float)(sum / (count * 2));
        }

        public static float ColorVariance(Color[] pixels)
        {
            if (pixels.Length == 0)
            {
                return 0f;
            }

            double meanR = 0, meanG = 0, meanB = 0;
            foreach (var c in pixels)
            {
                meanR += c.r;
                meanG += c.g;
                meanB += c.b;
            }

            meanR /= pixels.Length;
            meanG /= pixels.Length;
            meanB /= pixels.Length;

            double variance = 0;
            foreach (var c in pixels)
            {
                double dr = c.r - meanR;
                double dg = c.g - meanG;
                double db = c.b - meanB;
                variance += dr * dr + dg * dg + db * db;
            }

            variance /= pixels.Length * 3;

            return (float)variance;
        }

        public static float DctHighFrequencyRatio(float[] luminance, int w, int h)
        {
            int blockSize = DctBlockSize;
            if (w < blockSize || h < blockSize)
            {
                return 0f;
            }

            int blocksX = w / blockSize;
            int blocksY = h / blockSize;

            double totalEnergy = 0;
            double highFreqEnergy = 0;
            var block = new double[blockSize, blockSize];

            for (int by = 0; by < blocksY; by++)
            {
                for (int bx = 0; bx < blocksX; bx++)
                {
                    int originX = bx * blockSize;
                    int originY = by * blockSize;

                    for (int y = 0; y < blockSize; y++)
                    {
                        for (int x = 0; x < blockSize; x++)
                        {
                            block[y, x] = luminance[(originY + y) * w + (originX + x)];
                        }
                    }

                    for (int u = 0; u < blockSize; u++)
                    {
                        for (int v = 0; v < blockSize; v++)
                        {
                            if (u == 0 && v == 0)
                            {
                                continue;
                            }

                            double sum = 0;
                            for (int y = 0; y < blockSize; y++)
                            {
                                for (int x = 0; x < blockSize; x++)
                                {
                                    sum += block[y, x] * DctBasis[u, x] * DctBasis[v, y];
                                }
                            }

                            double energy = sum * sum;
                            totalEnergy += energy;
                            if (u + v > 2)
                            {
                                highFreqEnergy += energy;
                            }
                        }
                    }
                }
            }

            return totalEnergy <= 0 ? 0f : (float)(highFreqEnergy / totalEnergy);
        }

        public static (float contrast, float homogeneity, float energy) GlcmFeatures(float[] luminance, int w, int h)
        {
            if (w < 2)
            {
                return (0f, 1f, 1f);
            }

            var matrix = new int[GlcmLevels, GlcmLevels];
            long pairCount = 0;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w - 1; x++)
                {
                    int a = QuantizeLevel(luminance[y * w + x]);
                    int b = QuantizeLevel(luminance[y * w + x + 1]);
                    matrix[a, b]++;
                    matrix[b, a]++;
                    pairCount += 2;
                }
            }

            if (pairCount == 0)
            {
                return (0f, 1f, 1f);
            }

            double contrast = 0, homogeneity = 0, energy = 0;
            for (int i = 0; i < GlcmLevels; i++)
            {
                for (int j = 0; j < GlcmLevels; j++)
                {
                    if (matrix[i, j] == 0)
                    {
                        continue;
                    }

                    double p = matrix[i, j] / (double)pairCount;
                    double diff = i - j;
                    contrast += diff * diff * p;
                    homogeneity += p / (1.0 + Math.Abs(diff));
                    energy += p * p;
                }
            }

            return ((float)contrast, (float)homogeneity, (float)energy);
        }

        public static float ShannonEntropy(float[] luminance)
        {
            var histogram = new int[EntropyBins];
            foreach (var l in luminance)
            {
                int bin = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(l) * EntropyBins), 0, EntropyBins - 1);
                histogram[bin]++;
            }

            int total = luminance.Length;
            if (total == 0)
            {
                return 0f;
            }

            double entropy = 0;
            for (int i = 0; i < EntropyBins; i++)
            {
                if (histogram[i] == 0)
                {
                    continue;
                }

                double p = histogram[i] / (double)total;
                entropy -= p * Math.Log(p, 2);
            }

            return (float)entropy;
        }

        public static float MeanBlockVariance(float[] luminance, int w, int h)
        {
            int blockSize = BlockVarianceBlockSize;
            if (w < 2 || h < 2)
            {
                return 0f;
            }

            int blocksX = Mathf.CeilToInt(w / (float)blockSize);
            int blocksY = Mathf.CeilToInt(h / (float)blockSize);

            double totalVariance = 0;
            int blockCount = 0;

            for (int by = 0; by < blocksY; by++)
            {
                int startY = by * blockSize;
                int endY = Mathf.Min(startY + blockSize, h);

                for (int bx = 0; bx < blocksX; bx++)
                {
                    int startX = bx * blockSize;
                    int endX = Mathf.Min(startX + blockSize, w);

                    double mean = 0;
                    double m2 = 0;
                    int n = 0;

                    for (int y = startY; y < endY; y++)
                    {
                        for (int x = startX; x < endX; x++)
                        {
                            n++;
                            double value = luminance[y * w + x];
                            double delta = value - mean;
                            mean += delta / n;
                            m2 += delta * (value - mean);
                        }
                    }

                    if (n > 1)
                    {
                        totalVariance += m2 / n;
                        blockCount++;
                    }
                }
            }

            return blockCount == 0 ? 0f : (float)(totalVariance / blockCount);
        }

        public static float EdgeDensity(float[] luminance, int w, int h)
        {
            if (w < 3 || h < 3)
            {
                return 0f;
            }

            int detailCount = 0;
            int total = 0;

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    float center = luminance[y * w + x];
                    float left = luminance[y * w + (x - 1)];
                    float right = luminance[y * w + (x + 1)];
                    float up = luminance[(y - 1) * w + x];
                    float down = luminance[(y + 1) * w + x];

                    float gradient = Math.Abs(right - left) + Math.Abs(down - up);
                    if (gradient > EdgeDensityThreshold)
                    {
                        detailCount++;
                    }

                    total++;
                }
            }

            return total == 0 ? 0f : detailCount / (float)total;
        }

        public static float NormalMapVariation(Color[] pixels, int w, int h)
        {
            if (w < 3 || h < 3)
            {
                return 0f;
            }

            double sum = 0;
            int count = 0;

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    Vector3 center = DecodeNormal(pixels[y * w + x]);
                    Vector3 left = DecodeNormal(pixels[y * w + (x - 1)]);
                    Vector3 right = DecodeNormal(pixels[y * w + (x + 1)]);
                    Vector3 up = DecodeNormal(pixels[(y - 1) * w + x]);
                    Vector3 down = DecodeNormal(pixels[(y + 1) * w + x]);

                    double variation =
                        (1.0 - Vector3.Dot(center, left))
                        + (1.0 - Vector3.Dot(center, right))
                        + (1.0 - Vector3.Dot(center, up))
                        + (1.0 - Vector3.Dot(center, down));

                    sum += variation / 4.0;
                    count++;
                }
            }

            return count == 0 ? 0f : (float)(sum / count);
        }

        private static Vector3 DecodeNormal(Color c)
        {
            var v = new Vector3(c.r * 2f - 1f, c.g * 2f - 1f, c.b * 2f - 1f);
            float sqrMag = v.sqrMagnitude;
            if (sqrMag < 1e-6f)
            {
                return Vector3.forward;
            }

            return v / Mathf.Sqrt(sqrMag);
        }

        private static int QuantizeLevel(float value)
        {
            int level = Mathf.FloorToInt(Mathf.Clamp01(value) * GlcmLevels);
            return Mathf.Clamp(level, 0, GlcmLevels - 1);
        }

        private static double[,] BuildDctBasis(int size)
        {
            var basis = new double[size, size];
            for (int u = 0; u < size; u++)
            {
                for (int x = 0; x < size; x++)
                {
                    basis[u, x] = Math.Cos((2 * x + 1) * u * Math.PI / (2 * size));
                }
            }

            return basis;
        }
    }
}
