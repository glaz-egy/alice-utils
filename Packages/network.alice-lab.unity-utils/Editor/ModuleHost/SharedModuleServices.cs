using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.modules.editor
{
    public sealed class ModuleSettingsService : ISettingsService
    {
        [Serializable] private sealed class Header { public int schemaVersion = 0; }
        [Serializable] private sealed class ValueBox<T> { public int schemaVersion = 1; public T value; }
        private readonly string root;
        public ModuleSettingsService(string projectRoot = null) => root = projectRoot ?? Directory.GetCurrentDirectory();
        private string PathFor(string moduleId, string key, SettingsScope scope)
        {
            if (!ModuleIdentity.IsId(moduleId) || !ModuleIdentity.IsId(key) || !Enum.IsDefined(typeof(SettingsScope), scope)) throw new ArgumentException("Invalid module setting key or scope");
            return Path.Combine(root, scope == SettingsScope.Project ? "ProjectSettings" : "UserSettings", "AliceUnityUtilsModules", moduleId, key + ".json");
        }
        private static void ValidateSchema(string text)
        {
            var header = JsonUtility.FromJson<Header>(text);
            if (header == null || header.schemaVersion != 1) throw new InvalidDataException("Module設定の形式を確認してください。元ファイルは変更していません。");
        }
        public T Get<T>(string moduleId, string key, T fallback, SettingsScope scope = SettingsScope.User)
        {
            string path = PathFor(moduleId, key, scope);
            if (!File.Exists(path)) return fallback;
            string text = File.ReadAllText(path); ValidateSchema(text);
            return JsonUtility.FromJson<ValueBox<T>>(text).value;
        }
        public void Set<T>(string moduleId, string key, T value, SettingsScope scope = SettingsScope.User)
        {
            string path = PathFor(moduleId, key, scope);
            if (File.Exists(path)) ValidateSchema(File.ReadAllText(path));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(new ValueBox<T> { value = value }, true));
                if (File.Exists(path)) File.Replace(temporary, path, path + ".bak"); else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    public sealed class ModuleLoggingService : ILoggingService
    {
        private readonly Queue<string> entries = new Queue<string>();
        public bool DebugEnabled { get; set; }
        public IReadOnlyList<string> Entries => Array.AsReadOnly(entries.ToArray());
        public void Write(ModuleLogLevel level, string moduleId, string message, string featureId = "", string operationId = "")
        {
            if (level == ModuleLogLevel.Debug && !DebugEnabled) return;
            string safe = Regex.Replace(message ?? "", @"(?:[A-Za-z]:[\\/]|/Users/|/home/)[^\r\n]*", "[local path removed]");
            entries.Enqueue($"{level} [{moduleId}] [{featureId}] [{operationId}] {safe}");
            while (entries.Count > 200) entries.Dequeue();
        }
    }
    public sealed class ModuleNotificationService : INotificationService
    {
        public bool ReportProgress(string title, float progress, string message) => !Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar(title, message, Mathf.Clamp01(progress));
        public void ClearProgress() => EditorUtility.ClearProgressBar();
        public void ShowMessage(string title, string message) { if (!Application.isBatchMode) EditorUtility.DisplayDialog(title, message, "OK"); }
    }
    public sealed class ModuleLocalizationService : ILocalizationService
    {
        private readonly ISettingsService settings;
        public ModuleLocalizationService(ISettingsService settings) => this.settings = settings;
        public string Get(string key)
        {
            bool english = settings.Get("network.alice-lab.unity-utils", "language", "ja") == "en";
            switch (key)
            {
                case "refresh": return english ? "Refresh" : "再検出";
                case "missingSdk": return english ? "Install the required SDK." : "必要なSDKを導入してください。";
                case "operationBlocked": return english ? "The operation cannot run in the current state." : "現在の状態では実行できません。";
                default: return key;
            }
        }
    }
    public sealed class SelectionContextService : ISelectionContextService
    {
        public SelectionSnapshot Capture()
        {
            var objects = Selection.objects.ToArray();
            return new SelectionSnapshot(objects, objects.Select(AssetDatabase.GetAssetPath).Where(path => !string.IsNullOrEmpty(path)).Select(AssetDatabase.AssetPathToGUID).Where(guid => !string.IsNullOrEmpty(guid)));
        }
    }
    [InitializeOnLoad]
    internal static class ModuleServiceBootstrap
    {
        static ModuleServiceBootstrap()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            ModuleServices.Registry = EditorModuleRegistry.Default;
            ModuleServices.Project = ProjectContextService.Default;
            ModuleServices.Compatibility = new CompatibilityService();
            ModuleServices.Selection = new SelectionContextService();
            ModuleServices.Settings = new ModuleSettingsService();
            ModuleServices.Logging = new ModuleLoggingService();
            ModuleServices.Notifications = new ModuleNotificationService();
            ModuleServices.Localization = new ModuleLocalizationService(ModuleServices.Settings);
            ModuleServices.Operations = new OperationService(ModuleServices.Project, ModuleServices.Logging, ModuleServices.Notifications);
        }
    }
}
