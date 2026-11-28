using System;
using System.Collections.Generic;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;

[assembly: ExportsPlugin(typeof(network.alicelab.unityutils.editor.MaterialSlotReducerPlugin))]

namespace network.alicelab.unityutils.editor
{
    internal sealed class MaterialSlotReducerPlugin : Plugin<MaterialSlotReducerPlugin>
    {
        public override string QualifiedName => "network.alice-lab.avatar-utils.material-slots";
        public override string DisplayName => "Alice Material Slot Reducer";
        protected override void Configure()
        {
            InPhase(BuildPhase.Optimizing)
                .AfterPlugin("nadena.dev.modular-avatar")
                .AfterPlugin("net.rs64.tex-trans-tool")
                .BeforePlugin("network.alice-lab.unity-utils.texture-compressor")
                .BeforePlugin("com.anatawa12.avatar-optimizer")
                .WithRequiredExtensions(new[] { typeof(AnimatorServicesContext) },
                    sequence => sequence.Run(MaterialSlotReducerPass.Instance));
        }
    }

    internal sealed class MaterialSlotReducerPass : Pass<MaterialSlotReducerPass>
    {
        public override string DisplayName => "Reduce material slots";
        protected override void Execute(BuildContext context)
        {
            var settings = context.AvatarRootObject.GetComponentsInChildren<AliceMaterialSlotReducer>(true);
            if (settings.Length == 0) return;
            var report = context.GetState<OptimizationReport>();
            report.HasReducer = true;
            var animatedPaths = new HashSet<string>();
            try
            {
                foreach (var controller in context.Extension<AnimatorServicesContext>().ControllerContext.GetAllControllers())
                {
                    if (controller == null) continue;
                    foreach (var node in controller.AllReachableNodes())
                    {
                        if (!(node is VirtualClip clip)) continue;
                        foreach (var binding in clip.GetFloatCurveBindings()) Collect(binding, animatedPaths);
                        foreach (var binding in clip.GetObjectCurveBindings()) Collect(binding, animatedPaths);
                    }
                }
                var visited = new HashSet<Renderer>();
                int removed = 0;
                foreach (var setting in settings)
                {
                    if (!setting.enabled || !setting.ReduceSlots) continue;
                    foreach (var renderer in setting.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!visited.Add(renderer)) continue;
                        string path = AnimationUtility.CalculateTransformPath(renderer.transform, context.AvatarRootObject.transform);
                        int before = renderer.sharedMaterials.Length;
                        int reduction = MaterialSlotReducer.Reduce(renderer, animatedPaths.Contains(path), out var reason);
                        removed += reduction;
                        RecordRenderer(renderer, before, reduction, reason);
                    }
                }
                foreach (var setting in settings)
                    if (!setting.enabled || !setting.ReduceSlots)
                        foreach (var renderer in setting.GetComponentsInChildren<Renderer>(true))
                            if (visited.Add(renderer)) RecordRenderer(renderer, renderer.sharedMaterials.Length, 0, "設定が無効");
                Debug.Log($"[Alice Avatar Utils] マテリアルスロットを {removed} 個削減しました。", context.AvatarRootObject);

                void RecordRenderer(Renderer renderer, int before, int reduction, string reason)
                {
                    report.Renderers.Add(new OptimizationReport.RendererRow {
                        Path = OptimizationReport.PathOf(renderer.transform, context.AvatarRootTransform),
                        Type = renderer.GetType().Name, Before = before, After = before - reduction, Reason = reason
                    });
                }
            }
            finally
            {
                foreach (var setting in settings) UnityEngine.Object.DestroyImmediate(setting);
            }
        }

        internal static void Collect(EditorCurveBinding binding, HashSet<string> paths)
        {
            if (binding.type != null && typeof(Renderer).IsAssignableFrom(binding.type) &&
                (binding.propertyName.StartsWith("m_Materials", StringComparison.Ordinal) ||
                 binding.propertyName.StartsWith("material.", StringComparison.Ordinal) ||
                 binding.propertyName == "m_Mesh")) paths.Add(binding.path);
            if (binding.type == typeof(MeshFilter) && binding.propertyName == "m_Mesh") paths.Add(binding.path);
        }
    }
}
