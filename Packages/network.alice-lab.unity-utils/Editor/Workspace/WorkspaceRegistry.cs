using System;
using System.Collections.Generic;
using UnityEditor;
using network.alicelab.unityutils.editor.api;

namespace network.alicelab.unityutils.workspace
{
    public interface IWorkspaceFeature
    {
        string Id { get; }
        string DisplayName { get; }
        void Start();
        void Stop();
        void DrawSettings();
    }
    public interface IWorkspaceReadOnlyPage : IWorkspaceFeature { }

    [InitializeOnLoad]
    public static class WorkspaceRegistry
    {
        private static readonly Dictionary<string, IWorkspaceFeature> Features = new Dictionary<string, IWorkspaceFeature>();
        private static readonly HashSet<string> Running = new HashSet<string>();
        private static readonly List<string> Errors = new List<string>();
        public static IEnumerable<IWorkspaceFeature> All => Features.Values;
        public static IReadOnlyList<string> Diagnostics => Errors;
        static WorkspaceRegistry()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            WorkspaceSettings.Changed += Apply;
            AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
            EditorApplication.quitting += Shutdown;
            EditorApplication.delayCall += Discover;
        }
        private static void Discover()
        {
            foreach (var feature in UnityUtilsTypeDiscovery.CreateInstances<IWorkspaceFeature>(Errors.Add, CanDiscover))
            {
                try { Register(feature); }
                catch (Exception e) { Errors.Add(feature.GetType().FullName + ": " + e.Message); }
            }
            Apply();
        }
        internal static bool CanDiscover(Type type) => type.IsVisible && UnityUtilsTypeDiscovery.CanInstantiate(type);
        public static void Register(IWorkspaceFeature feature)
        {
            if (feature == null || string.IsNullOrWhiteSpace(feature.Id)) throw new ArgumentException(WorkspaceText.Get("ja_9e938e17373f"));
            if (Features.TryGetValue(feature.Id, out var existing))
            {
                if (ReferenceEquals(existing, feature)) return;
                throw new InvalidOperationException(WorkspaceText.Get("ja_87750fd5c060") + feature.Id);
            }
            Features.Add(feature.Id, feature);
            Apply();
        }
        public static bool IsRunning(string id) => Running.Contains(id);
        public static void Unregister(string id)
        {
            if (!Features.TryGetValue(id, out var feature)) return;
            try { if (Running.Contains(id)) feature.Stop(); }
            finally { Running.Remove(id); Features.Remove(id); }
            EditorApplication.RepaintHierarchyWindow();
            EditorApplication.RepaintProjectWindow();
        }
        public static void Apply()
        {
            foreach (var pair in Features)
            {
                bool enabled = WorkspaceSettings.IsEnabled(pair.Key) && WorkspaceSettings.CanEditFeature(pair.Key);
                if (enabled == Running.Contains(pair.Key)) continue;
                try
                {
                    if (enabled) { pair.Value.Start(); Running.Add(pair.Key); }
                    else { pair.Value.Stop(); Running.Remove(pair.Key); }
                }
                catch (Exception e)
                {
                    try { pair.Value.Stop(); } catch (Exception stop) { Errors.Add(pair.Key + ": " + stop.Message); }
                    Running.Remove(pair.Key);
                    Errors.Add(pair.Key + ": " + e.Message);
                }
            }
            EditorApplication.RepaintHierarchyWindow();
            EditorApplication.RepaintProjectWindow();
        }
        private static void Shutdown()
        {
            foreach (var id in new List<string>(Running))
                try { Features[id].Stop(); } catch (Exception e) { Errors.Add(id + ": " + e.Message); }
            Running.Clear();
        }
    }
}
