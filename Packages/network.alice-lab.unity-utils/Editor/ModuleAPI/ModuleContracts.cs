using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.modules
{
    public static class ModuleApi { public const int MajorVersion = 1; }
    public enum FeatureArea { Common = 0, Avatar = 1, World = 2 }
    public enum DistributionTier { Free = 0, Paid = 1 }
    public enum ModuleState { Loaded, Incompatible, MissingDependency, Disabled, Failed, DuplicateId }
    public enum ProjectContextState { Unknown, Refreshing, Ready }

    public sealed class ModuleDescriptor
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Version { get; }
        public int ApiMajorVersion { get; }
        public FeatureArea Area { get; }
        public DistributionTier Tier { get; }
        public int SortOrder { get; }
        public ModuleDescriptor(string id, string displayName, string version, FeatureArea area,
            DistributionTier tier = DistributionTier.Free, int sortOrder = 0, int apiMajorVersion = ModuleApi.MajorVersion)
        { Id = id; DisplayName = displayName; Version = version; Area = area; Tier = tier; SortOrder = sortOrder; ApiMajorVersion = apiMajorVersion; }
    }

    public interface IEditorModule
    {
        ModuleDescriptor Descriptor { get; }
        IReadOnlyList<IFeatureDefinition> GetFeatures();
    }
    public interface IFeatureDefinition
    {
        string Id { get; }
        string DisplayName { get; }
        int SortOrder { get; }
        bool IsAvailable(IProjectContext context);
        IFeatureView CreateView();
    }
    public interface IFeatureView
    {
        void OnOpen();
        void OnGUI();
        void OnClose();
    }
    public interface IUIToolkitFeatureView : IFeatureView { VisualElement CreateRoot(); }
    public interface IReadOnlyFeature { }
    public interface IProjectContext
    {
        ProjectContextState State { get; }
        bool HasAvatarSdk { get; }
        bool HasWorldsSdk { get; }
        string AvatarSdkVersion { get; }
        string WorldsSdkVersion { get; }
    }
    public interface IProjectContextService
    {
        IProjectContext Current { get; }
        event Action Changed;
        void Refresh();
    }
    public interface ICompatibilityService
    {
        CompatibilityResult Check(IFeatureDefinition feature, IProjectContext context);
    }
    public sealed class FeatureRequirements
    {
        public bool AvatarSdk { get; set; }
        public bool WorldsSdk { get; set; }
        public string MinimumAvatarSdkVersion { get; set; }
        public string MinimumWorldsSdkVersion { get; set; }
    }
    public interface IFeatureRequirements { FeatureRequirements Requirements { get; } }
    public sealed class CompatibilityResult
    {
        public bool Available { get; }
        public ModuleState State { get; }
        public string Reason { get; }
        public CompatibilityResult(bool available, ModuleState state, string reason = "")
        { Available = available; State = state; Reason = reason; }
    }
    public sealed class RegisteredFeature
    {
        public string Id { get; }
        public string DisplayName { get; }
        public int SortOrder { get; }
        public IFeatureDefinition Definition { get; }
        public ModuleState State { get; internal set; }
        public string Reason { get; internal set; }
        public RegisteredFeature(IFeatureDefinition definition, string id, string displayName, int sortOrder)
        { Definition = definition; Id = id; DisplayName = displayName; SortOrder = sortOrder; State = ModuleState.Loaded; Reason = ""; }
    }
    public sealed class RegisteredModule
    {
        public ModuleDescriptor Descriptor { get; }
        public string SourceType { get; }
        public ModuleState State { get; }
        public string Reason { get; }
        public IReadOnlyList<RegisteredFeature> Features { get; }
        public RegisteredModule(ModuleDescriptor descriptor, string sourceType, ModuleState state, string reason, IReadOnlyList<RegisteredFeature> features)
        { Descriptor = descriptor; SourceType = sourceType; State = state; Reason = reason; Features = features; }
    }
    public interface IModuleRegistry
    {
        IReadOnlyList<RegisteredModule> Modules { get; }
        event Action Changed;
        void Refresh();
    }
}
