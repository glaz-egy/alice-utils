using System.Collections.Generic;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureUsageHeuristics
    {
        private static readonly string[] NormalMapPropertyHints = { "bump", "normal" };

        public static bool IsLikelyNormalMap(IEnumerable<TextureUsage> usages)
        {
            foreach (var usage in usages)
            {
                string lower = usage.PropertyName.ToLowerInvariant();
                foreach (var hint in NormalMapPropertyHints)
                {
                    if (lower.Contains(hint))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
