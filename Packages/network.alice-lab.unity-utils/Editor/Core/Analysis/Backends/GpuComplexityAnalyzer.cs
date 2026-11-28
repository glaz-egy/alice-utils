using System;
using System.Collections.Generic;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class GpuComplexityAnalyzer : ITextureAnalysisBackend
    {
        public static readonly GpuComplexityAnalyzer Instance = new GpuComplexityAnalyzer();

        private const float FixedScale = 256f;
        private const int GlcmLevels = 16;
        private const int HistBins = 256;
        private const int BlockSize = 16;
        private const int DctBlockSize = 8;
        private const int ScalarCount = 17;

        private static readonly float[] DctBasisFlat = BuildDctBasisFlat(DctBlockSize);

        private ComputeShader _shader;

        private ComputeShader Shader
        {
            get
            {
                if (_shader == null)
                {
                    _shader = Resources.Load<ComputeShader>("ATC/Shaders/TextureComplexity");
                }

                return _shader;
            }
        }

        public Dictionary<Texture2D, ComplexityMetricSet> ComputeMetrics(IReadOnlyList<AnalysisTarget> targets)
        {
            var results = new Dictionary<Texture2D, ComplexityMetricSet>();

            if (Shader == null)
            {
                return CpuComplexityAnalyzer.Instance.ComputeMetrics(targets);
            }

            foreach (var target in targets)
            {
                results[target.Texture] = AnalyzeOne(target);
            }

            return results;
        }

        private ComplexityMetricSet AnalyzeOne(AnalysisTarget target)
        {
            RenderTexture rt = AnalysisPixelSampler.SampleDownsampledRenderTexture(target.Texture, target.IsNormalMap, out int width, out int height);

            try
            {
                return target.IsNormalMap ? AnalyzeNormalMap(rt, width, height) : AnalyzeColor(rt, width, height);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private ComplexityMetricSet AnalyzeColor(RenderTexture rt, int width, int height)
        {
            int blocksX = Mathf.Max(1, Mathf.CeilToInt(width / (float)BlockSize));
            int blocksY = Mathf.Max(1, Mathf.CeilToInt(height / (float)BlockSize));
            int blockCount = blocksX * blocksY;

            int dctBlocksX = Mathf.Max(1, width / DctBlockSize);
            int dctBlocksY = Mathf.Max(1, height / DctBlockSize);
            int dctBlockCount = dctBlocksX * dctBlocksY;

            var scalarAccum = new ComputeBuffer(ScalarCount, sizeof(int));
            var glcmMatrix = new ComputeBuffer(GlcmLevels * GlcmLevels, sizeof(int));
            var histogram = new ComputeBuffer(HistBins, sizeof(int));
            var blockSum = new ComputeBuffer(blockCount, sizeof(int));
            var blockSumSq = new ComputeBuffer(blockCount, sizeof(int));
            var blockCountBuf = new ComputeBuffer(blockCount, sizeof(int));
            var dctBasis = new ComputeBuffer(DctBasisFlat.Length, sizeof(float));

            try
            {
                ClearInt(scalarAccum, ScalarCount);
                ClearInt(glcmMatrix, GlcmLevels * GlcmLevels);
                ClearInt(histogram, HistBins);
                ClearInt(blockSum, blockCount);
                ClearInt(blockSumSq, blockCount);
                ClearInt(blockCountBuf, blockCount);
                dctBasis.SetData(DctBasisFlat);

                int accKernel = Shader.FindKernel("CSAccumulate");
                Shader.SetInt("_Width", width);
                Shader.SetInt("_Height", height);
                Shader.SetInt("_BlocksX", blocksX);
                Shader.SetInt("_IsNormalMap", 0);
                Shader.SetTexture(accKernel, "_Source", rt);
                Shader.SetBuffer(accKernel, "_ScalarAccum", scalarAccum);
                Shader.SetBuffer(accKernel, "_GlcmMatrix", glcmMatrix);
                Shader.SetBuffer(accKernel, "_Histogram", histogram);
                Shader.SetBuffer(accKernel, "_BlockSum", blockSum);
                Shader.SetBuffer(accKernel, "_BlockSumSq", blockSumSq);
                Shader.SetBuffer(accKernel, "_BlockCount", blockCountBuf);
                Dispatch(accKernel, width, height);

                int dctKernel = Shader.FindKernel("CSDct");
                Shader.SetFloat("_DctNormalizer", 1f / dctBlockCount);
                Shader.SetTexture(dctKernel, "_Source", rt);
                Shader.SetBuffer(dctKernel, "_ScalarAccum", scalarAccum);
                Shader.SetBuffer(dctKernel, "_DctBasis", dctBasis);
                Shader.Dispatch(dctKernel, dctBlocksX, dctBlocksY, 1);

                var scalars = new int[ScalarCount];
                scalarAccum.GetData(scalars);
                var glcm = new int[GlcmLevels * GlcmLevels];
                glcmMatrix.GetData(glcm);
                var hist = new int[HistBins];
                histogram.GetData(hist);
                var bSum = new int[blockCount];
                blockSum.GetData(bSum);
                var bSumSq = new int[blockCount];
                blockSumSq.GetData(bSumSq);
                var bCount = new int[blockCount];
                blockCountBuf.GetData(bCount);

                return BuildColorMetricSet(scalars, glcm, hist, bSum, bSumSq, bCount);
            }
            finally
            {
                scalarAccum.Release();
                glcmMatrix.Release();
                histogram.Release();
                blockSum.Release();
                blockSumSq.Release();
                blockCountBuf.Release();
                dctBasis.Release();
            }
        }

        private ComplexityMetricSet AnalyzeNormalMap(RenderTexture rt, int width, int height)
        {
            var scalarAccum = new ComputeBuffer(ScalarCount, sizeof(int));
            var glcmMatrix = new ComputeBuffer(1, sizeof(int));
            var histogram = new ComputeBuffer(1, sizeof(int));
            var blockSum = new ComputeBuffer(1, sizeof(int));
            var blockSumSq = new ComputeBuffer(1, sizeof(int));
            var blockCountBuf = new ComputeBuffer(1, sizeof(int));

            try
            {
                ClearInt(scalarAccum, ScalarCount);

                int accKernel = Shader.FindKernel("CSAccumulate");
                Shader.SetInt("_Width", width);
                Shader.SetInt("_Height", height);
                Shader.SetInt("_BlocksX", 1);
                Shader.SetInt("_IsNormalMap", 1);
                Shader.SetTexture(accKernel, "_Source", rt);
                Shader.SetBuffer(accKernel, "_ScalarAccum", scalarAccum);
                Shader.SetBuffer(accKernel, "_GlcmMatrix", glcmMatrix);
                Shader.SetBuffer(accKernel, "_Histogram", histogram);
                Shader.SetBuffer(accKernel, "_BlockSum", blockSum);
                Shader.SetBuffer(accKernel, "_BlockSumSq", blockSumSq);
                Shader.SetBuffer(accKernel, "_BlockCount", blockCountBuf);
                Dispatch(accKernel, width, height);

                var scalars = new int[ScalarCount];
                scalarAccum.GetData(scalars);

                float variation = scalars[16] > 0 ? (scalars[15] / (float)scalars[16]) / FixedScale : 0f;
                return new ComplexityMetricSet { NormalMapVariation = variation };
            }
            finally
            {
                scalarAccum.Release();
                glcmMatrix.Release();
                histogram.Release();
                blockSum.Release();
                blockSumSq.Release();
                blockCountBuf.Release();
            }
        }

        private static ComplexityMetricSet BuildColorMetricSet(int[] scalars, int[] glcm, int[] hist, int[] blockSum, int[] blockSumSq, int[] blockCount)
        {
            float sobelMean = SafeDivide(scalars[0], scalars[1]) / FixedScale;
            float freqMean = SafeDivide(scalars[2], scalars[3]) / FixedScale;

            float colorCount = scalars[10];
            float meanR = SafeDivide(scalars[4], colorCount) / FixedScale;
            float meanG = SafeDivide(scalars[5], colorCount) / FixedScale;
            float meanB = SafeDivide(scalars[6], colorCount) / FixedScale;
            float meanSqR = SafeDivide(scalars[7], colorCount) / FixedScale;
            float meanSqG = SafeDivide(scalars[8], colorCount) / FixedScale;
            float meanSqB = SafeDivide(scalars[9], colorCount) / FixedScale;
            float varR = Mathf.Max(0, meanSqR - meanR * meanR);
            float varG = Mathf.Max(0, meanSqG - meanG * meanG);
            float varB = Mathf.Max(0, meanSqB - meanB * meanB);
            float colorVariance = (varR + varG + varB) / 3f;

            float edgeDensity = SafeDivide(scalars[11], scalars[12]);

            float dctTotal = scalars[13];
            float dctHigh = scalars[14];
            float dctRatio = dctTotal > 0 ? dctHigh / dctTotal : 0f;

            long pairCount = 0;
            foreach (var v in glcm)
            {
                pairCount += v;
            }

            double contrast = 0, homogeneity = 1, energy = 1;
            if (pairCount > 0)
            {
                contrast = 0;
                homogeneity = 0;
                energy = 0;
                for (int i = 0; i < GlcmLevels; i++)
                {
                    for (int j = 0; j < GlcmLevels; j++)
                    {
                        int count = glcm[i * GlcmLevels + j];
                        if (count == 0)
                        {
                            continue;
                        }

                        double p = count / (double)pairCount;
                        double diff = i - j;
                        contrast += diff * diff * p;
                        homogeneity += p / (1.0 + Math.Abs(diff));
                        energy += p * p;
                    }
                }
            }

            long totalPixels = 0;
            foreach (var v in hist)
            {
                totalPixels += v;
            }

            double entropy = 0;
            if (totalPixels > 0)
            {
                for (int i = 0; i < hist.Length; i++)
                {
                    if (hist[i] == 0)
                    {
                        continue;
                    }

                    double p = hist[i] / (double)totalPixels;
                    entropy -= p * Math.Log(p, 2);
                }
            }

            double totalBlockVariance = 0;
            int validBlocks = 0;
            for (int i = 0; i < blockCount.Length; i++)
            {
                int n = blockCount[i];
                if (n <= 1)
                {
                    continue;
                }

                float mean = (blockSum[i] / FixedScale) / n;
                float meanSq = (blockSumSq[i] / FixedScale) / n;
                float variance = Mathf.Max(0, meanSq - mean * mean);
                totalBlockVariance += variance;
                validBlocks++;
            }

            float meanBlockVariance = validBlocks > 0 ? (float)(totalBlockVariance / validBlocks) : 0f;

            return new ComplexityMetricSet
            {
                Edge = sobelMean,
                FrequencyStep = freqMean,
                ColorVariance = colorVariance,
                DctHighFrequency = dctRatio,
                GlcmContrast = (float)contrast,
                GlcmHomogeneity = (float)homogeneity,
                GlcmEnergy = (float)energy,
                LuminanceEntropy = (float)entropy,
                BlockVariance = meanBlockVariance,
                EdgeDensity = edgeDensity,
            };
        }

        private static float SafeDivide(float numerator, float denominator)
        {
            return denominator > 0 ? numerator / denominator : 0f;
        }

        private void Dispatch(int kernel, int width, int height)
        {
            Shader.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint _);
            int groupsX = Mathf.CeilToInt(width / (float)x);
            int groupsY = Mathf.CeilToInt(height / (float)y);
            Shader.Dispatch(kernel, groupsX, groupsY, 1);
        }

        private static void ClearInt(ComputeBuffer buffer, int count)
        {
            buffer.SetData(new int[count]);
        }

        private static float[] BuildDctBasisFlat(int size)
        {
            var basis = new float[size * size];
            for (int u = 0; u < size; u++)
            {
                for (int x = 0; x < size; x++)
                {
                    basis[u * size + x] = (float)Math.Cos((2 * x + 1) * u * Math.PI / (2 * size));
                }
            }

            return basis;
        }
    }
}
