using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace network.alicelab.unityutils.modules.editor
{
    public sealed class InstalledPackage
    {
        public string Name { get; }
        public string Version { get; }
        public InstalledPackage(string name, string version) { Name = name; Version = version; }
    }
    public sealed class ProjectContextSnapshot : IProjectContext
    {
        public ProjectContextState State { get; }
        public bool HasAvatarSdk => State == ProjectContextState.Ready && AvatarSdkVersion != null;
        public bool HasWorldsSdk => State == ProjectContextState.Ready && WorldsSdkVersion != null;
        public string AvatarSdkVersion { get; }
        public string WorldsSdkVersion { get; }
        public ProjectContextSnapshot(ProjectContextState state, string avatar = null, string worlds = null)
        { State = state; AvatarSdkVersion = state == ProjectContextState.Ready ? avatar : null; WorldsSdkVersion = state == ProjectContextState.Ready ? worlds : null; }
        public static ProjectContextSnapshot FromPackages(IEnumerable<InstalledPackage> packages)
        {
            var values = packages.ToArray();
            return new ProjectContextSnapshot(ProjectContextState.Ready,
                values.FirstOrDefault(package => package.Name == "com.vrchat.avatars")?.Version,
                values.FirstOrDefault(package => package.Name == "com.vrchat.worlds")?.Version);
        }
    }

    [InitializeOnLoad]
    public sealed class ProjectContextService : IProjectContextService
    {
        public static ProjectContextService Default { get; } = new ProjectContextService(ReadPackages);
        private readonly Func<IEnumerable<InstalledPackage>> readPackages;
        private bool registering;
        public IProjectContext Current { get; private set; } = new ProjectContextSnapshot(ProjectContextState.Unknown);
        public string Diagnostic { get; private set; } = "";
        public event Action Changed;
        static ProjectContextService()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            Events.registeringPackages += Registering;
            Events.registeredPackages += Registered;
            AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
            EditorApplication.quitting += Shutdown;
            EditorApplication.delayCall += Default.Refresh;
        }
        public ProjectContextService(Func<IEnumerable<InstalledPackage>> readPackages) => this.readPackages = readPackages;
        private static IEnumerable<InstalledPackage> ReadPackages() => PackageInfo.GetAllRegisteredPackages().Select(package => new InstalledPackage(package.name, package.version));
        private static void Registering(PackageRegistrationEventArgs args) { Default.registering = true; Default.Set(new ProjectContextSnapshot(ProjectContextState.Refreshing)); }
        private static void Registered(PackageRegistrationEventArgs args) { Default.registering = false; EditorApplication.delayCall -= Default.Refresh; EditorApplication.delayCall += Default.Refresh; }
        private static void Shutdown()
        {
            Events.registeringPackages -= Registering;
            Events.registeredPackages -= Registered;
            EditorApplication.delayCall -= Default.Refresh;
            AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
            EditorApplication.quitting -= Shutdown;
        }
        private void Set(IProjectContext context)
        {
            Current = context;
            if (Changed != null) foreach (Action callback in Changed.GetInvocationList()) { try { callback(); } catch { } }
        }
        public void Refresh()
        {
            Set(new ProjectContextSnapshot(ProjectContextState.Refreshing));
            if (registering) return;
            try { var snapshot = ProjectContextSnapshot.FromPackages(readPackages()); Diagnostic = ""; Set(snapshot); }
            catch (Exception error) { Diagnostic = error.Message; Set(new ProjectContextSnapshot(ProjectContextState.Unknown)); }
        }
    }

    public sealed class CompatibilityService : ICompatibilityService
    {
        public CompatibilityResult Check(IFeatureDefinition feature, IProjectContext context)
        {
            try
            {
                var requirements = (feature as IFeatureRequirements)?.Requirements;
                if (requirements != null)
                {
                    bool avatar = requirements.AvatarSdk || requirements.MinimumAvatarSdkVersion != null;
                    bool worlds = requirements.WorldsSdk || requirements.MinimumWorldsSdkVersion != null;
                    if ((avatar || worlds) && context.State != ProjectContextState.Ready)
                        return new CompatibilityResult(false, ModuleState.MissingDependency, "SDK情報を確認中です。再検出してください。");
                    if (avatar && !context.HasAvatarSdk) return new CompatibilityResult(false, ModuleState.MissingDependency, "VRChat Avatar SDKを導入してください。");
                    if (worlds && !context.HasWorldsSdk) return new CompatibilityResult(false, ModuleState.MissingDependency, "VRChat Worlds SDKを導入してください。");
                    if (!MeetsMinimum(context.AvatarSdkVersion, requirements.MinimumAvatarSdkVersion) || !MeetsMinimum(context.WorldsSdkVersion, requirements.MinimumWorldsSdkVersion))
                        return new CompatibilityResult(false, ModuleState.Incompatible, "必要なSDKバージョンを満たしていません。SDKを更新してください。");
                }
                return feature.IsAvailable(context) ? new CompatibilityResult(true, ModuleState.Loaded) : new CompatibilityResult(false, ModuleState.Disabled, "対象や設定がこの機能の要件を満たしていません。");
            }
            catch (Exception error) { return new CompatibilityResult(false, ModuleState.Failed, error.GetBaseException().Message); }
        }
        private static bool MeetsMinimum(string installed, string minimum)
        {
            if (minimum == null) return true;
            if (!ModuleIdentity.IsVersion(installed) || !ModuleIdentity.IsVersion(minimum)) return false;
            return ModuleIdentity.CompareVersions(installed, minimum) >= 0;
        }
    }
}
