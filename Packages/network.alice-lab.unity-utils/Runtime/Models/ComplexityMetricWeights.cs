using System;

namespace network.alicelab.unityutils
{
    [Serializable]
    public struct ComplexityMetricWeights
    {
        public float Edge;
        public float FrequencyStep;
        public float ColorVariance;
        public float DctHighFrequency;
        public float GlcmContrast;
        public float GlcmHomogeneity;
        public float GlcmEnergy;
        public float LuminanceEntropy;
        public float BlockVariance;
        public float EdgeDensity;
        public float NormalMapVariation;

        public static ComplexityMetricWeights Default(AnalysisStrategy strategy)
        {
            switch (strategy)
            {
                case AnalysisStrategy.Fast:
                    return new ComplexityMetricWeights
                    {
                        Edge = 1f,
                        FrequencyStep = 1f,
                        ColorVariance = 1f,
                        NormalMapVariation = 1f,
                    };
                case AnalysisStrategy.Accurate:
                    return new ComplexityMetricWeights
                    {
                        DctHighFrequency = 1f,
                        GlcmContrast = 1f,
                        GlcmHomogeneity = 1f,
                        GlcmEnergy = 1f,
                        LuminanceEntropy = 1f,
                        NormalMapVariation = 1f,
                    };
                case AnalysisStrategy.Perceptual:
                    return new ComplexityMetricWeights
                    {
                        Edge = 0.5f,
                        BlockVariance = 1f,
                        EdgeDensity = 1f,
                        NormalMapVariation = 1f,
                    };
                default:
                    return new ComplexityMetricWeights
                    {
                        Edge = 1f,
                        FrequencyStep = 1f,
                        ColorVariance = 1f,
                        DctHighFrequency = 1f,
                        GlcmContrast = 1f,
                        GlcmHomogeneity = 1f,
                        GlcmEnergy = 1f,
                        LuminanceEntropy = 1f,
                        BlockVariance = 1f,
                        EdgeDensity = 1f,
                        NormalMapVariation = 1f,
                    };
            }
        }
    }
}
