using UnityEngine;
namespace network.alicelab.unityutils.editor
{
    internal static class ResolutionPlanner
    {
        public static (int width, int height) PlanTargetSize(Texture2D source, AliceTextureCompressor component,
            FrozenTextureOverride frozen = null, Texture2D formatSource = null)
        {
            var size = PlanTargetSize(source.width, source.height, component, frozen);
            var format = TextureCompressionPolicy.GetFormat(formatSource != null ? formatSource : source,
                size.width, size.height, component.CompressUncompressedTextures);
            if (size.width == source.width && size.height == source.height && format == source.format) return size;
            // Newly compressed RGB/RGBA and baked textures also need block-aligned sizes,
            // even at 100% or Unlimited. The resulting resize is done by PowerShell.
            return TextureStorage.AlignTargetSize(size.width, size.height, format);
        }

        public static (int width, int height) PlanTargetSize(int sourceWidth, int sourceHeight, AliceTextureCompressor component, FrozenTextureOverride frozen = null)
        {
            float scale = component.ResizeMode == TextureResizeMode.Percentage
                ? Mathf.Clamp(component.ResizePercentage, 1f, 100f) / 100f
                : component.MaxSize == MaxTextureSize.Unlimited
                    ? 1f
                    : Mathf.Min(1f, (int)component.MaxSize / (float)Mathf.Max(sourceWidth, sourceHeight));
            if (frozen != null && frozen.OverrideResolution && frozen.ForcedSize != MaxTextureSize.Unlimited)
                scale = Mathf.Min(1f, (int)frozen.ForcedSize / (float)Mathf.Max(sourceWidth, sourceHeight));
            // Round down so neither edge exceeds the selected limit.
            return (Mathf.Max(1, Mathf.FloorToInt(sourceWidth * scale)), Mathf.Max(1, Mathf.FloorToInt(sourceHeight * scale)));
        }
    }
}
