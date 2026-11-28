using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace network.alicelab.unityutils.editor
{
    internal sealed class AliceTextureCompressorPass : Pass<AliceTextureCompressorPass>
    {
        public override string DisplayName => "ATC: Resize Avatar Textures";

        private sealed class CompressionStats
        {
            public int CompressedCount;
            public long OriginalBytes;
            public long CompressedBytes;
            public int UpdatedMaterialSlots;
            public int BakedSlots;
            public int RemovedSlots;
            public readonly HashSet<Texture2D> CountedSources = new HashSet<Texture2D>();
        }

        protected override void Execute(BuildContext ctx)
        {
            var components = ctx.AvatarRootObject.GetComponentsInChildren<AliceTextureCompressor>(true);
            var report = ctx.GetState<OptimizationReport>();
            if (components.Length == 0)
            {
                if (ctx.Successful) report.Publish(ctx.AvatarRootObject);
                return;
            }
            report.HasAtc = true;

            var claimedRenderers = new HashSet<Renderer>();
            var stats = new CompressionStats();
            var animatorServices = ctx.Extension<AnimatorServicesContext>();
            var animationUsage = AnimationUsageMap.Build(ctx);

            string tempDirectory = Path.Combine(Path.GetTempPath(), "ATC_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);

            try
            {
                foreach (var component in components)
                {
                    var renderers = component
                        .GetComponentsInChildren<Renderer>(true)
                        .Where(r => !claimedRenderers.Contains(r))
                        .ToList();

                    if (renderers.Count == 0)
                    {
                        continue;
                    }

                    foreach (var renderer in renderers)
                    {
                        claimedRenderers.Add(renderer);
                    }

                    using (AliceCompressorLog.WithContext(component.gameObject))
                    {
                        try
                        {
                            var paths = new HashSet<string>(renderers.Select(r =>
                                AnimationUtility.CalculateTransformPath(r.transform, ctx.AvatarRootObject.transform)));
                            bool InScope(EditorCurveBinding binding) =>
                                typeof(Renderer).IsAssignableFrom(binding.type) && paths.Contains(binding.path);
                            var animatedObjects = animatorServices.AnimationIndex.GetPPtrReferencedObjectsWithBinding
                                .Where(pair => InScope(pair.binding)).Select(pair => pair.obj).Distinct().ToList();
                            var cloneMap = new Dictionary<Material, Material>();
                            var replacements = new Dictionary<Texture2D, Texture2D>();
                            ProcessComponent(component, renderers, cloneMap, replacements, stats, tempDirectory,
                                report, OptimizationReport.PathOf(component.transform, ctx.AvatarRootTransform),
                                animatedObjects.OfType<Material>(), animatedObjects.OfType<Texture2D>(), animationUsage);
                            animatorServices.AnimationIndex.RewriteObjectCurves((binding, obj) =>
                            {
                                if (!InScope(binding)) return obj;
                                if (obj is Material material && cloneMap.TryGetValue(material, out var clone)) return clone;
                                if (obj is Texture2D texture && replacements.TryGetValue(texture, out var resized)) return resized;
                                return obj;
                            });
                        }
                        catch (Exception e)
                        {
                            AliceCompressorLog.Exception(e);
                            throw;
                        }
                    }
                }

                if (stats.CompressedCount > 0 || stats.BakedSlots > 0 || stats.RemovedSlots > 0)
                {
                    Debug.Log($"[ATC] Processed {stats.CompressedCount} textures; updated {stats.UpdatedMaterialSlots} material texture slots; baked {stats.BakedSlots} slots; cleared {stats.RemovedSlots} unused slots. Processed texture data: {stats.OriginalBytes} -> {stats.CompressedBytes} bytes (excludes removed textures).");
                }
                if (ctx.Successful) report.Publish(ctx.AvatarRootObject);
            }
            finally
            {
                try
                {
                    Directory.Delete(tempDirectory, true);
                }
                catch (Exception)
                {
                    // best-effort temp cleanup; leftover files under the OS temp folder are harmless
                }

                foreach (var component in components)
                {
                    Object.DestroyImmediate(component);
                }
            }
        }

        private static void ProcessComponent(
            AliceTextureCompressor component,
            List<Renderer> renderers,
            Dictionary<Material, Material> allCloneMaps,
            Dictionary<Texture2D, Texture2D> textureReplacements,
            CompressionStats stats,
            string tempDirectory,
            OptimizationReport report,
            string scope,
            IEnumerable<Material> animatedMaterials = null,
            IEnumerable<Texture2D> animatedTextures = null,
            AnimationUsageMap animationUsage = null
        )
        {
            var slots = MaterialCollector.CollectSlots(renderers);
            var cloneMap = MaterialCloner.CloneAndAssign(slots);
            MaterialCloner.AddAnimationMaterials(cloneMap, animatedMaterials ?? Enumerable.Empty<Material>());
            foreach (var kvp in cloneMap)
            {
                allCloneMaps[kvp.Key] = kvp.Value;
            }

            var baker = new LilToonTextureBaker();
            bool IsExcluded(Texture2D texture) => TextureExclusionResolver.Classify(texture,
                AssetDatabase.GetAssetPath(texture), component) != TextureExclusionResolver.ExclusionReason.None;
            bool IsProtected(Texture2D texture) => IsExcluded(baker.GetOriginalSource(texture))
                || TextureExclusionResolver.FindFrozenOverride(component, baker.GetOriginalSource(texture)) != null
                || (animationUsage?.IsTextureAnimated(texture) ?? false);
            try
            {
                if (component.BakeLilToonTextures && animationUsage != null)
                {
                    foreach (var material in cloneMap.Values)
                    {
                        var bake = baker.Bake(material, animationUsage.AnimatedProperties,
                            (texture, property) => !IsExcluded(baker.GetOriginalSource(texture))
                                && ((component.CompressUncompressedTextures && TextureCompressionPolicy.IsColorFormat(baker.GetOriginalSource(texture).format))
                                    || UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(baker.GetOriginalSource(texture).format)),
                            IsProtected);
                        stats.BakedSlots += bake.BakedSlots;
                    }
                }
                if (component.DetectUnusedTextures)
                    stats.RemovedSlots += UnusedSlotPruner.Prune(new LilToonUnusedSlotOptimizer(), animationUsage,
                        cloneMap.Values, IsProtected).ClearedSlots;

                var usageMap = TextureCollector.Collect(cloneMap.Values);
                foreach (var texture in animatedTextures ?? Enumerable.Empty<Texture2D>())
                    if (!usageMap.ContainsKey(texture)) usageMap.Add(texture, new List<TextureUsage>());
                var pending = new List<(Texture2D Source, List<TextureUsage> Usages, TextureResizeRequest Request, TextureFormat Format)>();
                var requests = new List<TextureResizeRequest>();
                foreach (var pair in usageMap)
                {
                    var source = pair.Key;
                    if (TextureExclusionResolver.Classify(source, UnityEditor.AssetDatabase.GetAssetPath(source), component)
                        != TextureExclusionResolver.ExclusionReason.None)
                        continue;

                    if (textureReplacements.TryGetValue(source, out var previous))
                    {
                        foreach (var usage in pair.Value)
                        {
                            usage.Material.SetTexture(usage.PropertyName, previous);
                            stats.UpdatedMaterialSlots++;
                        }
                        continue;
                    }

                    var original = baker.GetOriginalSource(source);
                    var frozen = TextureExclusionResolver.FindFrozenOverride(component, original);
                    var (width, height) = ResolutionPlanner.PlanTargetSize(source, component, frozen, original);
                    var format = TextureCompressionPolicy.GetFormat(original, width, height, component.CompressUncompressedTextures);
                    bool resize = width != source.width || height != source.height;
                    if (!resize && format == source.format)
                        continue;

                    string input = TextureReadback.ExportToPng(source, source.width, source.height, tempDirectory);
                    string output = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".png");
                    var request = new TextureResizeRequest(input, output, width, height);
                    if (resize) requests.Add(request);
                    else request = new TextureResizeRequest(input, input, width, height);
                    pending.Add((source, pair.Value, request, format));
                }

                TextureReadback.ResizeBatch(requests, component.MaxConcurrentResizeJobs);

                foreach (var job in pending)
                {
                    var resized = TextureReadback.LoadResizedPng(baker.GetOriginalSource(job.Source),
                        job.Request.Width, job.Request.Height, job.Request.OutputPath, job.Format);
                    ObjectRegistry.RegisterReplacedObject(job.Source, resized);
                    textureReplacements[job.Source] = resized;
                    foreach (var usage in job.Usages)
                    {
                        usage.Material.SetTexture(usage.PropertyName, resized);
                        stats.UpdatedMaterialSlots++;
                    }
                    stats.CompressedCount++;
                    var original = baker.GetOriginalSource(job.Source);
                    if (stats.CountedSources.Add(original)) stats.OriginalBytes += EstimateBytes(original);
                    stats.CompressedBytes += EstimateBytes(resized);
                }

                // Keys are the unmodified materials; values contain the baked/pruned bindings.
                var remainingInputs = new HashSet<Texture2D>(TextureCollector.Collect(cloneMap.Keys).Keys);
                remainingInputs.UnionWith(animatedTextures ?? Enumerable.Empty<Texture2D>());
                foreach (var source in usageMap.Keys)
                {
                    var original = baker.GetOriginalSource(source);
                    remainingInputs.Remove(original);
                    var output = textureReplacements.TryGetValue(source, out var resized) ? resized : source;
                    report.RecordTexture(scope, original, output);
                }
                foreach (var removed in remainingInputs) report.RecordTexture(scope, removed, null);
            }
            finally
            {
                baker.DestroyOrphanedBakes(cloneMap.Values);
            }
        }
        private static long EstimateBytes(Texture2D texture)
        {
            try
            {
                return TextureStorage.EstimateBytes(TextureStorage.GetOutputFormat(texture.format),
                    texture.width, texture.height, texture.mipmapCount);
            }
            catch (Exception)
            {
                return (long)texture.width * texture.height * 4;
            }
        }
    }
}
