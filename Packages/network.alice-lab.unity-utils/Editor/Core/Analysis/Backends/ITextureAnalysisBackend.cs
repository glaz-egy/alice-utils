using System.Collections.Generic;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal interface ITextureAnalysisBackend
    {
        Dictionary<Texture2D, ComplexityMetricSet> ComputeMetrics(IReadOnlyList<AnalysisTarget> targets);
    }
}
