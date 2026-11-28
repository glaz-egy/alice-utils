using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace network.alicelab.unityutils.modules.editor
{
    public static class ModuleIdentity
    {
        private static readonly Regex IdPattern = new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9._-]*$");
        private static readonly Regex VersionPattern = new Regex(@"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$");
        public static bool IsId(string value) => !string.IsNullOrEmpty(value) && IdPattern.IsMatch(value);
        public static bool IsVersion(string value)
        {
            if (value == null) return false;
            var match = VersionPattern.Match(value);
            return match.Success && !match.Groups[4].Value.Split('.').Any(part => part.Length > 1 && part.All(char.IsDigit) && part[0] == '0');
        }
        public static int CompareVersions(string left, string right)
        {
            if (!IsVersion(left) || !IsVersion(right)) throw new ArgumentException("Invalid SemVer");
            var a = VersionPattern.Match(left); var b = VersionPattern.Match(right);
            for (int index = 1; index <= 3; index++)
            {
                int order = CompareNumber(a.Groups[index].Value, b.Groups[index].Value);
                if (order != 0) return order;
            }
            string preA = a.Groups[4].Value, preB = b.Groups[4].Value;
            if (preA.Length == 0 || preB.Length == 0) return preA.Length == preB.Length ? 0 : preA.Length == 0 ? 1 : -1;
            var partsA = preA.Split('.'); var partsB = preB.Split('.');
            for (int index = 0; index < Math.Min(partsA.Length, partsB.Length); index++)
            {
                bool numericA = partsA[index].All(char.IsDigit), numericB = partsB[index].All(char.IsDigit);
                int order = numericA && numericB ? CompareNumber(partsA[index], partsB[index]) : numericA != numericB ? (numericA ? -1 : 1) : string.CompareOrdinal(partsA[index], partsB[index]);
                if (order != 0) return order;
            }
            return partsA.Length.CompareTo(partsB.Length);
        }
        private static int CompareNumber(string left, string right) => left.Length != right.Length ? left.Length.CompareTo(right.Length) : string.CompareOrdinal(left, right);
    }

    public sealed class EditorModuleRegistry : IModuleRegistry
    {
        private sealed class Candidate
        {
            public ModuleDescriptor Descriptor;
            public string Source;
            public ModuleState State = ModuleState.Loaded;
            public string Reason = "";
            public readonly List<RegisteredFeature> Features = new List<RegisteredFeature>();
        }
        public static EditorModuleRegistry Default { get; } = new EditorModuleRegistry();
        public IReadOnlyList<RegisteredModule> Modules { get; private set; } = Array.Empty<RegisteredModule>();
        public event Action Changed;
        public void Refresh() => Refresh(TypeCache.GetTypesDerivedFrom<IEditorModule>().Where(type =>
            !type.Assembly.GetReferencedAssemblies().Any(reference => reference.Name == "nunit.framework")));

        public void Refresh(IEnumerable<Type> types)
        {
            var candidates = new List<Candidate>();
            foreach (var type in types.OrderBy(type => type.FullName, StringComparer.Ordinal))
            {
                if (!typeof(IEditorModule).IsAssignableFrom(type) || !type.IsVisible || type.IsAbstract || type.ContainsGenericParameters || type.GetConstructor(Type.EmptyTypes) == null) continue;
                var item = new Candidate { Source = type.FullName };
                candidates.Add(item);
                try
                {
                    var module = (IEditorModule)Activator.CreateInstance(type);
                    item.Descriptor = module.Descriptor;
                    var descriptor = item.Descriptor;
                    if (descriptor == null || !ModuleIdentity.IsId(descriptor.Id) || string.IsNullOrWhiteSpace(descriptor.DisplayName) || !Enum.IsDefined(typeof(FeatureArea), descriptor.Area) || !Enum.IsDefined(typeof(DistributionTier), descriptor.Tier))
                        throw new ArgumentException("Module ID・表示名・SemVer・分類を確認してください。");
                    if (!ModuleIdentity.IsVersion(descriptor.Version))
                    { item.State = ModuleState.Incompatible; item.Reason = "ModuleのSemVerが無効です。モジュールを更新してください。"; continue; }
                    if (descriptor.ApiMajorVersion != ModuleApi.MajorVersion)
                    { item.State = ModuleState.Incompatible; item.Reason = "Core Module APIのMajorバージョンが一致しません。モジュールを更新してください。"; continue; }
                    foreach (var feature in module.GetFeatures() ?? throw new ArgumentException("GetFeatures returned null"))
                    {
                        if (feature == null) throw new ArgumentException("Feature is null");
                        string id = feature.Id, name = feature.DisplayName;
                        int order = feature.SortOrder;
                        if (!ModuleIdentity.IsId(id) || string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Feature ID・表示名が無効です。");
                        item.Features.Add(new RegisteredFeature(feature, id, name, order));
                    }
                }
                catch (Exception error) { item.State = ModuleState.Failed; item.Reason = error.GetBaseException().Message; item.Features.Clear(); }
            }
            foreach (var group in candidates.Where(item => item.Descriptor != null && ModuleIdentity.IsId(item.Descriptor.Id)).GroupBy(item => item.Descriptor.Id).Where(group => group.Count() > 1))
                foreach (var item in group) { item.State = ModuleState.DuplicateId; item.Reason = "Module IDが重複しています。重複した導入物を確認してください。"; }
            foreach (var group in candidates.Where(item => item.State == ModuleState.Loaded).SelectMany(item => item.Features).GroupBy(feature => feature.Id).Where(group => group.Count() > 1))
                foreach (var feature in group) { feature.State = ModuleState.DuplicateId; feature.Reason = "Feature IDが重複しています。"; }
            Modules = Array.AsReadOnly(candidates.OrderBy(item => item.Descriptor?.Area ?? FeatureArea.Common).ThenBy(item => item.Descriptor?.SortOrder ?? 0)
                .ThenBy(item => item.Descriptor?.DisplayName, StringComparer.Ordinal).ThenBy(item => item.Descriptor?.Id, StringComparer.Ordinal).ThenBy(item => item.Source, StringComparer.Ordinal)
                .Select(item => new RegisteredModule(item.Descriptor, item.Source, item.State, item.Reason, Array.AsReadOnly(item.Features.OrderBy(feature => feature.SortOrder).ThenBy(feature => feature.DisplayName, StringComparer.Ordinal).ThenBy(feature => feature.Id, StringComparer.Ordinal).ToArray()))).ToArray());
            if (Changed != null) foreach (Action callback in Changed.GetInvocationList()) { try { callback(); } catch { /* Subscriber failures must not discard a completed scan. */ } }
        }
    }
}
