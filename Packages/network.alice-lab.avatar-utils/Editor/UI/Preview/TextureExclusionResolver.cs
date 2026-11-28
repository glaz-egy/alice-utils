using System.Linq;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureExclusionResolver
    {
        internal enum ExclusionReason
        {
            None,
            ExcludedTexture,
            ExcludedPath,
            Frozen,
        }

        public static ExclusionReason Classify(Texture2D texture, string assetPath, AliceTextureCompressor component)
        {
            if (component.ExcludedTextures.Contains(texture))
            {
                return ExclusionReason.ExcludedTexture;
            }

            if (!string.IsNullOrEmpty(assetPath) && component.ExcludedPaths.Any(p => !string.IsNullOrEmpty(p) && assetPath.Contains(p)))
            {
                return ExclusionReason.ExcludedPath;
            }

            var frozen = FindFrozenOverride(component, texture);
            if (frozen != null && frozen.Skip)
            {
                return ExclusionReason.Frozen;
            }

            return ExclusionReason.None;
        }

        public static FrozenTextureOverride FindFrozenOverride(AliceTextureCompressor component, Texture2D texture)
        {
            return component.FrozenOverrides.FirstOrDefault(f => f.Texture == texture);
        }
    }
}
