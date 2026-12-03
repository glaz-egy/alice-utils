using System.Collections.Generic;
using System.Linq;
using network.alicelab.unityutils.modules;
using network.alicelab.unityutils.modules.editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.workspace
{
    public interface IWorkspaceToolkitPage
    {
        VisualElement Root { get; }
        void Open();
        void Close();
    }
    public sealed class ModuleManagementFeature : IWorkspaceReadOnlyPage, IWorkspaceToolkitPage
    {
        private readonly ModuleHostPanel panel = new ModuleHostPanel(Repaint);
        public string Id => "moduleRegistry";
        public string DisplayName => "モジュール管理";
        public VisualElement Root => panel.Root;
        public void Start() { }
        public void Stop() => Close();
        public void Open() => panel.Open();
        public void Close() => panel.Dispose();
        public void DrawSettings() { }
        private static void Repaint() { foreach (var window in Resources.FindObjectsOfTypeAll<WorkspaceWindow>()) window.Repaint(); }
    }
    public sealed class WorkspaceEditorModule : IEditorModule
    {
        public ModuleDescriptor Descriptor => new ModuleDescriptor("network.alice-lab.unity-utils.workspace.features", "作業環境", "2.2.1", FeatureArea.Common);
        public IReadOnlyList<IFeatureDefinition> GetFeatures() => WorkspaceRegistry.All.Where(feature => !(feature is IWorkspaceReadOnlyPage)).Select(feature => (IFeatureDefinition)new WorkspaceFeatureAdapter(feature)).ToArray();
        private sealed class WorkspaceFeatureAdapter : IFeatureDefinition
        {
            private readonly IWorkspaceFeature feature;
            public WorkspaceFeatureAdapter(IWorkspaceFeature feature) => this.feature = feature;
            public string Id => "network.alice-lab.unity-utils.workspace." + feature.Id;
            public string DisplayName => feature.DisplayName;
            public int SortOrder => 0;
            public bool IsAvailable(IProjectContext context) => true;
            public IFeatureView CreateView() => new View(feature);
        }
        private sealed class View : IFeatureView
        {
            private readonly IWorkspaceFeature feature;
            public View(IWorkspaceFeature feature) => this.feature = feature;
            public void OnOpen() { }
            public void OnClose() { }
            public void OnGUI()
            {
                if (feature is IWorkspaceReadOnlyPage) { feature.DrawSettings(); return; }
                bool enabled = WorkspaceSettings.IsEnabled(feature.Id);
                bool canEdit = WorkspaceSettings.CanEditFeature(feature.Id);
                using (new EditorGUI.DisabledScope(!canEdit))
                {
                    bool next = EditorGUILayout.Toggle("有効", enabled);
                    if (next != enabled) WorkspaceSettings.SetEnabled(feature.Id, next);
                }
                using (new EditorGUI.DisabledScope(!enabled || !canEdit)) feature.DrawSettings();
                using (new EditorGUI.DisabledScope(!canEdit))
                    if (GUILayout.Button("設定を保存")) WorkspaceSettings.Save();
            }
        }
    }
}
