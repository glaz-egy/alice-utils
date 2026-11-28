using System.Collections.Generic;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class ComplexityScoreCombiner
    {
        public static Dictionary<Texture2D, ComplexityScore> Combine(
            Dictionary<Texture2D, ComplexityMetricSet> rawMetrics,
            IReadOnlyDictionary<Texture2D, bool> isNormalMap,
            AnalysisSettings settings
        )
        {
            var result = new Dictionary<Texture2D, ComplexityScore>();

            foreach (var kvp in rawMetrics)
            {
                var texture = kvp.Key;
                var normalized = NormalizeToComplexity(kvp.Value);
                bool normalMap = isNormalMap.TryGetValue(texture, out var flag) && flag;

                float score = normalMap ? normalized.NormalMapVariation : ScoreForStrategy(normalized, settings);

                result[texture] = new ComplexityScore { Value = Mathf.Clamp01(score), StrategyUsed = settings.Strategy };
            }

            return result;
        }

        private static float ScoreForStrategy(ComplexityMetricSet normalized, AnalysisSettings settings)
        {
            switch (settings.Strategy)
            {
                case AnalysisStrategy.Fast:
                    return WeightedScore(normalized, settings.FastWeights);
                case AnalysisStrategy.Accurate:
                    return WeightedScore(normalized, settings.AccurateWeights);
                case AnalysisStrategy.Perceptual:
                    return WeightedScore(normalized, settings.PerceptualWeights);
                default:
                    float fast = WeightedScore(normalized, settings.FastWeights);
                    float accurate = WeightedScore(normalized, settings.AccurateWeights);
                    float perceptual = WeightedScore(normalized, settings.PerceptualWeights);
                    return (fast + accurate + perceptual) / 3f;
            }
        }

        private static ComplexityMetricSet NormalizeToComplexity(ComplexityMetricSet raw)
        {
            return new ComplexityMetricSet
            {
                Edge = MetricBounds.Normalize01(raw.Edge, MetricBounds.EdgeMin, MetricBounds.EdgeMax),
                FrequencyStep = MetricBounds.Normalize01(raw.FrequencyStep, MetricBounds.FrequencyStepMin, MetricBounds.FrequencyStepMax),
                ColorVariance = MetricBounds.Normalize01(raw.ColorVariance, MetricBounds.ColorVarianceMin, MetricBounds.ColorVarianceMax),
                DctHighFrequency = MetricBounds.Normalize01(raw.DctHighFrequency, MetricBounds.DctHighFrequencyMin, MetricBounds.DctHighFrequencyMax),
                GlcmContrast = MetricBounds.Normalize01(raw.GlcmContrast, MetricBounds.GlcmContrastMin, MetricBounds.GlcmContrastMax),
                // Homogeneity/Energy are inverted: a highly uniform/simple texture has HIGH homogeneity and energy,
                // so their contribution to the *complexity* score is (1 - normalized).
                GlcmHomogeneity = 1f - MetricBounds.Normalize01(raw.GlcmHomogeneity, MetricBounds.GlcmHomogeneityMin, MetricBounds.GlcmHomogeneityMax),
                GlcmEnergy = 1f - MetricBounds.Normalize01(raw.GlcmEnergy, MetricBounds.GlcmEnergyMin, MetricBounds.GlcmEnergyMax),
                LuminanceEntropy = MetricBounds.Normalize01(raw.LuminanceEntropy, MetricBounds.LuminanceEntropyMin, MetricBounds.LuminanceEntropyMax),
                BlockVariance = MetricBounds.Normalize01(raw.BlockVariance, MetricBounds.BlockVarianceMin, MetricBounds.BlockVarianceMax),
                EdgeDensity = MetricBounds.Normalize01(raw.EdgeDensity, MetricBounds.EdgeDensityMin, MetricBounds.EdgeDensityMax),
                NormalMapVariation = MetricBounds.Normalize01(raw.NormalMapVariation, MetricBounds.NormalMapVariationMin, MetricBounds.NormalMapVariationMax),
            };
        }

        private static float WeightedScore(ComplexityMetricSet normalized, ComplexityMetricWeights weights)
        {
            float weightSum =
                weights.Edge
                + weights.FrequencyStep
                + weights.ColorVariance
                + weights.DctHighFrequency
                + weights.GlcmContrast
                + weights.GlcmHomogeneity
                + weights.GlcmEnergy
                + weights.LuminanceEntropy
                + weights.BlockVariance
                + weights.EdgeDensity
                + weights.NormalMapVariation;

            if (weightSum <= 0f)
            {
                return 0.5f;
            }

            float weighted =
                normalized.Edge * weights.Edge
                + normalized.FrequencyStep * weights.FrequencyStep
                + normalized.ColorVariance * weights.ColorVariance
                + normalized.DctHighFrequency * weights.DctHighFrequency
                + normalized.GlcmContrast * weights.GlcmContrast
                + normalized.GlcmHomogeneity * weights.GlcmHomogeneity
                + normalized.GlcmEnergy * weights.GlcmEnergy
                + normalized.LuminanceEntropy * weights.LuminanceEntropy
                + normalized.BlockVariance * weights.BlockVariance
                + normalized.EdgeDensity * weights.EdgeDensity
                + normalized.NormalMapVariation * weights.NormalMapVariation;

            return Mathf.Clamp01(weighted / weightSum);
        }
    }
}
