using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureComplexityAnalysisService
    {
        public static Dictionary<Texture2D, ComplexityScore> AnalyzeBatch(IReadOnlyList<AnalysisTarget> targets, AnalysisSettings settings)
        {
            if (targets.Count == 0)
            {
                return new Dictionary<Texture2D, ComplexityScore>();
            }

            ITextureAnalysisBackend backend = AnalysisBackendSelector.Resolve(settings.Backend);
            var rawMetrics = backend.ComputeMetrics(targets);
            var isNormalMap = targets.ToDictionary(t => t.Texture, t => t.IsNormalMap);

            return ComplexityScoreCombiner.Combine(rawMetrics, isNormalMap, settings);
        }
    }
}
