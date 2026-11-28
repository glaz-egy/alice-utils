using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal readonly struct AnalysisTarget
    {
        public readonly Texture2D Texture;
        public readonly bool IsNormalMap;

        public AnalysisTarget(Texture2D texture, bool isNormalMap)
        {
            Texture = texture;
            IsNormalMap = isNormalMap;
        }
    }
}
