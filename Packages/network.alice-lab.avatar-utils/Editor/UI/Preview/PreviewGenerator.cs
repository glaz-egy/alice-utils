using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class PreviewGenerator
    {
        public struct Summary
        {
            public long OriginalBytes;
            public long PredictedBytes;
            public int ToCompressCount;
            public int FrozenCount;
            public int SkippedCount;
        }

        public static (List<TexturePreviewEntry> entries, Summary summary) Generate(AliceTextureCompressor component)
        {
            var entries = new List<TexturePreviewEntry>();
            var summary = new Summary();
            var slots = MaterialCollector.CollectSlots(component.GetComponentsInChildren<Renderer>(true));
            var materials = slots.Select(s => s.Renderer.sharedMaterials[s.Index]).Where(m => m != null).Distinct();
            foreach (var pair in TextureCollector.Collect(materials))
            {
                var source = pair.Key;
                var reason = TextureExclusionResolver.Classify(source, UnityEditor.AssetDatabase.GetAssetPath(source), component);
                var frozen = TextureExclusionResolver.FindFrozenOverride(component, source);
                var (width, height) = ResolutionPlanner.PlanTargetSize(source, component, frozen);
                bool skipped = reason != TextureExclusionResolver.ExclusionReason.None;
                if (skipped)
                {
                    width = source.width;
                    height = source.height;
                }
                bool changed = width != source.width || height != source.height;
                var format = skipped ? source.format : TextureCompressionPolicy.GetFormat(source,
                    width, height, component.CompressUncompressedTextures);
                changed |= format != source.format;
                long originalBytes;
                try { originalBytes = TextureStorage.EstimateBytes(TextureStorage.GetOutputFormat(source.format),
                    source.width, source.height, source.mipmapCount); }
                catch { originalBytes = (long)source.width * source.height * 4; }
                var entry = new TexturePreviewEntry
                {
                    Source = source,
                    IsNormalMap = TextureUsageHeuristics.IsLikelyNormalMap(pair.Value),
                    IsFrozen = frozen != null && frozen.OverrideResolution,
                    OriginalWidth = source.width,
                    OriginalHeight = source.height,
                    PredictedWidth = width,
                    PredictedHeight = height,
                    PredictedFormat = format,
                    OriginalBytes = originalBytes,
                    PredictedBytes = changed ? TextureStorage.EstimateBytes(TextureStorage.GetOutputFormat(format),
                        width, height, TextureStorage.GetMipCount(source.mipmapCount, width, height)) : originalBytes,
                    Reason = reason,
                };
                entries.Add(entry);
                if (skipped)
                {
                    summary.SkippedCount++;
                    continue;
                }
                if (entry.IsFrozen) summary.FrozenCount++;
                else summary.ToCompressCount++;
                summary.OriginalBytes += entry.OriginalBytes;
                summary.PredictedBytes += entry.PredictedBytes;
            }
            return (entries, summary);
        }

        internal static long EstimateRgba32Bytes(int width, int height, bool mipmaps)
        {
            long total = 0;
            while (true)
            {
                total += (long)width * height * 4;
                if (!mipmaps || (width == 1 && height == 1)) return total;
                width = Mathf.Max(1, width / 2);
                height = Mathf.Max(1, height / 2);
            }
        }
    }
}
