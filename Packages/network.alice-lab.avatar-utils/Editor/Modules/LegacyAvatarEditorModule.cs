using System;
using System.Collections.Generic;
using System.Linq;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;
using network.alicelab.unityutils.modules;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.editor.modules
{
    public abstract class LegacyAvatarEditorModule : IEditorModule
    {
        private readonly IAvatarToolModule module;
        protected LegacyAvatarEditorModule(IAvatarToolModule module) => this.module = module;
        public ModuleDescriptor Descriptor => new ModuleDescriptor(module.Id, module.DisplayName, "1.0.0", FeatureArea.Avatar, DistributionTier.Paid, module.Order);
        public IReadOnlyList<IFeatureDefinition> GetFeatures() => new[] { LegacyAvatarFeature.Wrap(module) };
    }
    public sealed class AvatarStandardEditorModule : IEditorModule
    {
        public ModuleDescriptor Descriptor => new ModuleDescriptor("network.alice-lab.avatar-utils.standard", "アバター標準機能", "2.1.0", FeatureArea.Avatar);
        public IReadOnlyList<IFeatureDefinition> GetFeatures() => ModuleRegistry.Modules.Where(module => module.Category != AvatarToolCategory.Extension).Select(LegacyAvatarFeature.Wrap).ToArray();
    }
    internal class LegacyAvatarFeature : IFeatureDefinition, IFeatureRequirements
    {
        private readonly IAvatarToolModule module;
        protected LegacyAvatarFeature(IAvatarToolModule module) => this.module = module;
        public static IFeatureDefinition Wrap(IAvatarToolModule module) => module.Category == AvatarToolCategory.Diagnostics || module.Id == "network.alice-lab.unity-utils.dashboard" || module is OptimizationReportModule ? new ReadOnly(module) : new LegacyAvatarFeature(module);
        private sealed class ReadOnly : LegacyAvatarFeature, IReadOnlyFeature { public ReadOnly(IAvatarToolModule module) : base(module) { } }
        public string Id => module.Id;
        public string DisplayName => module.DisplayName;
        public int SortOrder => module.Order;
        public FeatureRequirements Requirements => new FeatureRequirements { AvatarSdk = true };
        public bool IsAvailable(IProjectContext context) => true;
        public IFeatureView CreateView() => new View(module);

        private sealed class View : IUIToolkitFeatureView
        {
            private readonly IAvatarToolModule module;
            private readonly VisualElement root = new VisualElement();
            private GameObject target;
            private bool open;
            public View(IAvatarToolModule module) => this.module = module;
            public void OnOpen() { open = true; Selection.selectionChanged += Selected; Selected(); }
            public void OnClose() { open = false; Selection.selectionChanged -= Selected; root.Clear(); }
            public void OnGUI() { }
            public VisualElement CreateRoot() { Rebuild(); return root; }
            private void Selected()
            {
                if (!open) return;
                var descriptors = AvatarContextBuilder.FindDescriptors(Selection.activeGameObject);
                if (descriptors.Count == 1) target = descriptors[0].gameObject;
                Rebuild();
            }
            private void Rebuild()
            {
                try { RebuildCore(); }
                catch (Exception error) { root.Clear(); root.Add(new HelpBox(error.GetBaseException().Message, HelpBoxMessageType.Error)); }
            }
            private void RebuildCore()
            {
                if (!open) return;
                root.Clear();
                var field = new ObjectField("対象アバター") { objectType = typeof(GameObject), allowSceneObjects = true, value = target };
                field.RegisterValueChangedCallback(change => { target = change.newValue as GameObject; Rebuild(); });
                root.Add(field);
                root.Add(new Button(Rebuild) { text = "更新" });
                var descriptors = AvatarContextBuilder.FindDescriptors(target);
                var avatar = descriptors.Count == 1 ? AvatarContextBuilder.Build(descriptors[0]) : null;
                if (!module.IsAvailable(avatar)) { root.Add(new HelpBox("対象アバターを選択してください。", HelpBoxMessageType.Info)); return; }
                root.Add(module.CreateGUI(new AvatarToolModuleContext(avatar, new AvatarAnalyzerRunner().Analyze(avatar), Rebuild)));
            }
        }
    }
}
