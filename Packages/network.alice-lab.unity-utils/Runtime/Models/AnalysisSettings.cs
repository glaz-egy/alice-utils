using System;
using UnityEngine;

namespace network.alicelab.unityutils
{
    public enum AnalysisBackendPreference
    {
        Auto,
        ForceCpu,
        ForceGpu,
    }

    [Serializable]
    public sealed class AnalysisSettings
    {
        public AnalysisStrategy Strategy = AnalysisStrategy.Combined;

        public ComplexityMetricWeights FastWeights = ComplexityMetricWeights.Default(AnalysisStrategy.Fast);
        public ComplexityMetricWeights AccurateWeights = ComplexityMetricWeights.Default(AnalysisStrategy.Accurate);
        public ComplexityMetricWeights PerceptualWeights = ComplexityMetricWeights.Default(AnalysisStrategy.Perceptual);

        [Range(0f, 1f)]
        public float LowComplexityThreshold = 0.25f;

        [Range(0f, 1f)]
        public float HighComplexityThreshold = 0.75f;

        [Tooltip("最も強く縮小する場合の除数(2の冪)。")]
        public int MinDivisor = 1;

        [Tooltip("最も弱く縮小する場合の除数(2の冪)。")]
        public int MaxDivisor = 8;

        [Tooltip("解析結果に関わらずこれより小さくは縮小しません(過度な縮小を防ぐための下限)。Unlimited の場合は下限を設けません。")]
        public MaxTextureSize MinResolutionClamp = MaxTextureSize.Unlimited;

        public bool SnapToPowerOfTwo;

        public AnalysisBackendPreference Backend = AnalysisBackendPreference.Auto;
    }
}
