using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class CpuComplexityAnalyzer : ITextureAnalysisBackend
    {
        public static readonly CpuComplexityAnalyzer Instance = new CpuComplexityAnalyzer();

        private readonly struct Sample
        {
            public readonly AnalysisTarget Target;
            public readonly Color[] Pixels;
            public readonly int Width;
            public readonly int Height;

            public Sample(AnalysisTarget target, Color[] pixels, int width, int height)
            {
                Target = target;
                Pixels = pixels;
                Width = width;
                Height = height;
            }
        }

        public Dictionary<Texture2D, ComplexityMetricSet> ComputeMetrics(IReadOnlyList<AnalysisTarget> targets)
        {
            var samples = new Sample[targets.Count];
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                Color[] pixels = AnalysisPixelSampler.SampleDownsampledPixels(target.Texture, target.IsNormalMap, out int width, out int height);
                samples[i] = new Sample(target, pixels, width, height);
            }

            var results = new Dictionary<Texture2D, ComplexityMetricSet>();
            var resultsLock = new object();

            Parallel.ForEach(
                samples,
                sample =>
                {
                    var metrics = ComputeMetricsForSample(sample);
                    lock (resultsLock)
                    {
                        results[sample.Target.Texture] = metrics;
                    }
                }
            );

            return results;
        }

        private static ComplexityMetricSet ComputeMetricsForSample(Sample sample)
        {
            if (sample.Target.IsNormalMap)
            {
                return new ComplexityMetricSet { NormalMapVariation = ImageMetrics.NormalMapVariation(sample.Pixels, sample.Width, sample.Height) };
            }

            float[] luminance = ImageMetrics.ToLuminance(sample.Pixels);
            var (contrast, homogeneity, energy) = ImageMetrics.GlcmFeatures(luminance, sample.Width, sample.Height);

            return new ComplexityMetricSet
            {
                Edge = ImageMetrics.SobelMeanMagnitude(luminance, sample.Width, sample.Height),
                FrequencyStep = ImageMetrics.FrequencyStepMeasure(luminance, sample.Width, sample.Height, 4),
                ColorVariance = ImageMetrics.ColorVariance(sample.Pixels),
                DctHighFrequency = ImageMetrics.DctHighFrequencyRatio(luminance, sample.Width, sample.Height),
                GlcmContrast = contrast,
                GlcmHomogeneity = homogeneity,
                GlcmEnergy = energy,
                LuminanceEntropy = ImageMetrics.ShannonEntropy(luminance),
                BlockVariance = ImageMetrics.MeanBlockVariance(luminance, sample.Width, sample.Height),
                EdgeDensity = ImageMetrics.EdgeDensity(luminance, sample.Width, sample.Height),
            };
        }
    }
}
