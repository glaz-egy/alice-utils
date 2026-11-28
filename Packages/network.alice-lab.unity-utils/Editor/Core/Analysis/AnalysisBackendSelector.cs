namespace network.alicelab.unityutils.editor
{
    internal static class AnalysisBackendSelector
    {
        public static ITextureAnalysisBackend Resolve(AnalysisBackendPreference preference)
        {
            switch (preference)
            {
                case AnalysisBackendPreference.ForceCpu:
                    return CpuComplexityAnalyzer.Instance;
                case AnalysisBackendPreference.ForceGpu:
                    return GpuComplexityAnalyzer.Instance;
                default:
                    return GpuFeatureSupport.IsComputeAvailable() ? GpuComplexityAnalyzer.Instance : CpuComplexityAnalyzer.Instance;
            }
        }
    }
}
