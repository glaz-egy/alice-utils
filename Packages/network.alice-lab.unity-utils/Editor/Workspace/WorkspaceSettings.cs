using System;
using System.Collections.Generic;
using System.IO;
using network.alicelab.unityutils.editor.services;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    public enum WorkspaceAppearanceScope { EditorWindows = 0, Disabled = 1, WorkspaceOnly = Disabled }
    public enum WorkspaceWallpaperMode { Desktop, SharedPerWindow, PerWindow }
    [Serializable] public sealed class WindowWallpaperPlacement
    {
        public int scaleMode;
        public Vector2 alignment = new Vector2(.5f, .5f);
        public Vector2 offset;
    }
    [Serializable] public sealed class WindowAppearanceSettings
    {
        public string windowType;
        public bool useSharedPlacement;
        public WindowWallpaperPlacement sharedPlacement = new WindowWallpaperPlacement();
        // Keep both keys because JsonUtility does not apply FormerlySerializedAs.
        [SerializeField] private bool useCustomTheme;
        [SerializeField] private bool useCustomWallpaper;
        internal bool UsesCustomWallpaper
        {
            get => useCustomTheme || useCustomWallpaper;
            set => useCustomTheme = useCustomWallpaper = value;
        }
        public string wallpaper;
        public float opacity = .25f;
        public float darkness = .45f;
        public WindowWallpaperPlacement placement = new WindowWallpaperPlacement();
    }
    [Serializable] public sealed class FeatureSwitch { public string id; public bool enabled = true; }
    [Serializable] public sealed class FolderStyle
    {
        public string guid;
        public Color color = new Color(.25f, .65f, .8f);
        public string icon = "Folder Icon";
        public string previewGuid;
        public string previewCacheName;
        public bool inherit = true;
    }
    [Serializable] public sealed class CategoryRule
    {
        public string aliases;
        public Color color;
        public string icon;
        public CategoryRule(string names, Color tint, string image) { aliases = names; color = tint; icon = image; }
    }
    [Serializable] public sealed class SharedWorkspaceSettings
    {
        public int schemaVersion = 1;
        public List<FeatureSwitch> features = new List<FeatureSwitch>();
        public List<FolderStyle> folders = new List<FolderStyle>();
        public List<CategoryRule> rules = new List<CategoryRule>
        {
            new CategoryRule("texture,textures,tex,テクスチャ", new Color(.25f,.65f,.8f), "Texture Icon"),
            new CategoryRule("material,materials,mat,マテリアル", new Color(.8f,.62f,.27f), "Material Icon"),
            new CategoryRule("mesh,meshes,model,models,モデル,メッシュ", new Color(.35f,.75f,.45f), "Mesh Icon"),
            new CategoryRule("animation,animations,anim,アニメーション", new Color(.7f,.45f,.85f), "AnimationClip Icon"),
            new CategoryRule("shader,shaders,シェーダー", new Color(.85f,.35f,.4f), "Shader Icon"),
            new CategoryRule("prefab,prefabs,プレハブ", new Color(.9f,.55f,.25f), "Prefab Icon"),
            new CategoryRule("audio,sound,sounds,音声", new Color(.25f,.8f,.8f), "AudioClip Icon"),
            new CategoryRule("script,scripts,スクリプト", new Color(.65f,.65f,.65f), "cs Script Icon")
        };
    }
    [Serializable] public sealed class PersonalWorkspaceSettings
    {
        public int schemaVersion = 1;
        public bool confirmTags = true;
        public bool selectionMarksSeen = true;
        public bool includeDescendants;
        public int maxEntries = 10000;
        public long maxImportBytes = 1073741824;
        public float maxCompressionRatio = 200;
    }
    [Serializable] public sealed class WorkspaceControlColors
    {
        public Color inspectorHeader = Color.clear;
        public Color componentHeader = Color.clear;
        public Color buttons = Color.clear;
        public Color fields = Color.clear;
        public Color dropdowns = Color.clear;
        public Color projectToolbar = Color.clear;
        public Color editorRows = Color.clear;
        public Color sdkBuildPanel = Color.clear;
        public Color sdkIssueCard = Color.clear;
        public bool HasColor => inspectorHeader.a > 0 || componentHeader.a > 0 || buttons.a > 0 || fields.a > 0 || dropdowns.a > 0 ||
            projectToolbar.a > 0 || editorRows.a > 0 || sdkBuildPanel.a > 0 || sdkIssueCard.a > 0;
        internal Color ListSurfaces => editorRows.a > 0 ? editorRows : projectToolbar;
        internal Color DropdownColor => dropdowns.a > 0 ? dropdowns : fields;
    }
    [Serializable] public sealed class WorkspaceAppearanceSettings
    {
        public int schemaVersion = 1;
        public bool enabled = true;
        public string wallpaper;
        public float opacity = .25f;
        public float darkness = .45f;
        public int scaleMode;
        public Vector2 alignment = new Vector2(.5f, .5f);
        public int theme;
        public Color accent = new Color(.2f,.5f,.8f);
        public WorkspaceAppearanceScope appearanceScope = WorkspaceAppearanceScope.EditorWindows;
        public WorkspaceWallpaperMode wallpaperMode;
        public List<WindowAppearanceSettings> windowAppearances = new List<WindowAppearanceSettings>();
        public float panelOpacity = .35f;
        public float editorOverlayOpacity = .15f;
        public int themePaletteVersion;
        public WorkspaceControlColors controlColors = new WorkspaceControlColors();
        public bool useCustomTextColor;
        public Color textColor = Color.white;

        internal WindowAppearanceSettings FindWindowAppearance(string windowType) =>
            windowAppearances?.Find(entry => entry != null && entry.windowType == windowType);
    }

    public static class WorkspaceSettings
    {
        private const string LegacySharedPath = "ProjectSettings/AliceUnityWorkspace.json";
        private const string LegacyPersonalPath = "UserSettings/AliceUnityWorkspace.json";
        public static readonly string SharedPath = UnityUtilsPreferences.PathFor("WorkspaceShared.json");
        public static readonly string PersonalPath = UnityUtilsPreferences.PathFor("WorkspacePersonal.json");
        public static readonly string AppearancePath = UnityUtilsPreferences.PathFor("Appearance.json");
        private static readonly Preference<SharedWorkspaceSettings> shared = new Preference<SharedWorkspaceSettings>(SharedPath, LegacySharedPath);
        private static readonly Preference<PersonalWorkspaceSettings> personal = new Preference<PersonalWorkspaceSettings>(PersonalPath, LegacyPersonalPath);
        public static SharedWorkspaceSettings Shared => shared.Value;
        public static PersonalWorkspaceSettings Personal => personal.Value;
        public static WorkspaceAppearanceSettings Appearance { get; private set; } = new WorkspaceAppearanceSettings();
        public static bool CanSave => Diagnostic == null;
        public static string Diagnostic => shared.Diagnostic ?? personal.Diagnostic;
        internal static string AppearanceDiagnostic { get; private set; }
        internal static string AppearanceSaveError { get; private set; }
        public static event Action Changed;
        private static string savedAppearance;
        private static double saveAppearanceAt;

        static WorkspaceSettings()
        {
            bool importWorker = AssetDatabase.IsAssetImportWorkerProcess();
            shared.Load(initial: true, migrate: !importWorker);
            personal.Load(initial: true, migrate: !importWorker);
            LoadAppearance(migrateLegacy: !importWorker && CanSave);
            if (!importWorker) EditorApplication.focusChanged += ReloadOnFocus;
        }

        private sealed class Preference<T> where T : class, new()
        {
            private readonly string path;
            private readonly string legacyPath;
            private string savedJson;
            internal T Value { get; set; } = new T();
            internal string Diagnostic { get; private set; }

            internal Preference(string path, string legacyPath)
            {
                this.path = path;
                this.legacyPath = legacyPath;
            }

            internal bool Load(bool initial = false, bool migrate = false)
            {
                if (!initial && JsonUtility.ToJson(Value, true) != savedJson) return false;
                var previousJson = savedJson;
                var previousDiagnostic = Diagnostic;
                string readPath = path;
                try
                {
                    var candidate = new T();
                    if (File.Exists(path)) candidate = ReadSettings<T>(path);
                    else if (initial && File.Exists(readPath = UnityUtilsPaths.ReadPath(legacyPath)))
                    {
                        candidate = ReadSettings<T>(readPath);
                        RemoveLegacyAppearance(candidate);
                        if (migrate && path != null)
                        {
                            if (candidate is SharedWorkspaceSettings settings) FolderStylesFeature.MigratePreviews(settings);
                            try { WriteJson(path, JsonUtility.ToJson(candidate, true), replace: false); }
                            catch (IOException) when (File.Exists(path))
                            {
                                readPath = path;
                                candidate = ReadSettings<T>(path);
                            }
                        }
                    }
                    RemoveLegacyAppearance(candidate);
                    savedJson = JsonUtility.ToJson(candidate, true);
                    if (previousJson != savedJson) Value = candidate;
                    Diagnostic = path == null ? WorkspaceText.Get("workspacePathUnavailable") : null;
                }
                catch (Exception e)
                {
                    savedJson ??= JsonUtility.ToJson(Value, true);
                    Diagnostic = readPath + ": " + e.Message;
                }
                return previousJson != savedJson || previousDiagnostic != Diagnostic;
            }

            internal void Save()
            {
                var json = JsonUtility.ToJson(Value, true);
                if (json == savedJson) return;
                if (File.Exists(path)) ReadSettings<T>(path);
                WriteJson(path, json);
                savedJson = json;
            }
        }

        private static T ReadSettings<T>(string path) where T : class, new()
        {
            var json = File.ReadAllText(path);
            var header = JsonUtility.FromJson<Schema>(json);
            if (header?.schemaVersion != 1) throw new InvalidDataException(WorkspaceText.Get("ja_1a69abebe831"));
            var result = new T();
            JsonUtility.FromJsonOverwrite(json, result);
            if (result is SharedWorkspaceSettings settings && (settings.features == null || settings.folders == null || settings.rules == null || settings.features.Exists(x => x == null || string.IsNullOrWhiteSpace(x.id)) || settings.folders.Exists(x => x == null || string.IsNullOrEmpty(x.guid)) || settings.rules.Exists(x => x == null)))
                throw new InvalidDataException(WorkspaceText.Get("ja_3b5dbfd3022f"));
            return result;
        }

        private static void RemoveLegacyAppearance(object preferences)
        {
            if (preferences is SharedWorkspaceSettings settings)
                settings.features.RemoveAll(entry => entry.id == AppearanceFeature.FeatureId);
        }
        [Serializable] private sealed class Schema { public int schemaVersion = 0; }

        private static void LoadAppearance(bool migrateLegacy)
        {
            if (AppearancePath == null)
            {
                savedAppearance = JsonUtility.ToJson(Appearance, true);
                AppearanceDiagnostic = WorkspaceText.Get("appearancePathUnavailable");
                return;
            }
            try
            {
                var settings = new WorkspaceAppearanceSettings();
                if (File.Exists(AppearancePath))
                    ReadAppearance(AppearancePath, settings);
                else if (migrateLegacy)
                {
                    var defaults = JsonUtility.ToJson(settings, true);
                    var legacyPath = UnityUtilsPaths.ReadPath(LegacyPersonalPath);
                    if (File.Exists(legacyPath)) ReadAppearance(legacyPath, settings);
                    var legacySharedPath = UnityUtilsPaths.ReadPath(LegacySharedPath);
                    if (File.Exists(legacySharedPath))
                        settings.enabled = ReadSettings<SharedWorkspaceSettings>(legacySharedPath).features.Find(entry => entry.id == AppearanceFeature.FeatureId)?.enabled ?? true;
                    settings.wallpaper = ResolveLegacyWallpaper(settings.wallpaper);
                    if (settings.windowAppearances != null)
                        foreach (var entry in settings.windowAppearances)
                            if (entry != null) entry.wallpaper = ResolveLegacyWallpaper(entry.wallpaper);
                    var migrated = JsonUtility.ToJson(settings, true);
                    if (migrated != defaults)
                    {
                        try { WriteJson(AppearancePath, migrated, replace: false); }
                        catch (IOException) when (File.Exists(AppearancePath))
                        {
                            settings = new WorkspaceAppearanceSettings();
                            ReadAppearance(AppearancePath, settings);
                        }
                    }
                }
                var candidate = JsonUtility.ToJson(settings, true);
                if (savedAppearance != candidate) Appearance = settings;
                savedAppearance = candidate;
                AppearanceDiagnostic = null;
            }
            catch (Exception e)
            {
                savedAppearance ??= JsonUtility.ToJson(Appearance, true);
                AppearanceDiagnostic = AppearancePath + ": " + e.Message;
            }
        }

        private static void ReadAppearance(string path, WorkspaceAppearanceSettings settings)
        {
            var json = File.ReadAllText(path);
            var header = JsonUtility.FromJson<Schema>(json);
            if (header?.schemaVersion != 1) throw new InvalidDataException(WorkspaceText.Get("ja_1a69abebe831"));
            JsonUtility.FromJsonOverwrite(json, settings);
            WorkspaceThemePalette.Migrate(settings);
        }

        private static string ResolveLegacyWallpaper(string path) =>
            string.IsNullOrEmpty(path) || Path.IsPathRooted(path) ? path : Path.GetFullPath(path);

        private static void ReloadOnFocus(bool focused)
        {
            if (!focused)
            {
                if (saveAppearanceAt > 0) FlushAppearanceSave();
                return;
            }
            bool changed = shared.Load();
            changed |= personal.Load();
            if (JsonUtility.ToJson(Appearance, true) == savedAppearance)
            {
                var previous = savedAppearance;
                var diagnostic = AppearanceDiagnostic;
                LoadAppearance(migrateLegacy: false);
                changed |= savedAppearance != previous || AppearanceDiagnostic != diagnostic;
            }
            if (changed) Changed?.Invoke();
        }

        public static void Save()
        {
            if (!CanSave) throw new InvalidOperationException(Diagnostic + WorkspaceText.Get("ja_283af3f93829"));
            SaveAppearance();
            SavePreferences();
        }

        internal static void ScheduleAppearanceSave()
        {
            if (saveAppearanceAt == 0)
            {
                EditorApplication.update += SaveAppearanceWhenReady;
                AssemblyReloadEvents.beforeAssemblyReload += FlushAppearanceSave;
                EditorApplication.quitting += FlushAppearanceSave;
            }
            saveAppearanceAt = EditorApplication.timeSinceStartup + .25;
        }

        private static void SaveAppearanceWhenReady()
        {
            if (EditorApplication.timeSinceStartup >= saveAppearanceAt) FlushAppearanceSave();
        }

        private static void FlushAppearanceSave()
        {
            saveAppearanceAt = 0;
            EditorApplication.update -= SaveAppearanceWhenReady;
            AssemblyReloadEvents.beforeAssemblyReload -= FlushAppearanceSave;
            EditorApplication.quitting -= FlushAppearanceSave;
            try { SaveAppearance(); }
            catch (Exception e) { AppearanceSaveError = e.Message; }
            foreach (var window in Resources.FindObjectsOfTypeAll<WorkspaceWindow>()) window.Repaint();
        }

        private static void SaveAppearance()
        {
            WorkspaceThemePalette.Migrate(Appearance);
            var json = JsonUtility.ToJson(Appearance, true);
            if (json == savedAppearance) return;
            if (AppearanceDiagnostic != null) throw new InvalidOperationException(AppearanceDiagnostic);
            if (File.Exists(AppearancePath)) ReadAppearance(AppearancePath, new WorkspaceAppearanceSettings());
            WriteJson(AppearancePath, json);
            savedAppearance = json;
            AppearanceSaveError = null;
        }

        private static void SavePreferences()
        {
            try
            {
                shared.Save();
                personal.Save();
            }
            finally { Changed?.Invoke(); }
        }

        internal static void Write(string path, object value) => WriteJson(path, JsonUtility.ToJson(value, true));

        private static void WriteJson(string path, string json, bool replace = true) =>
            UnityUtilsPreferences.WriteFile(path, temp => File.WriteAllText(temp, json), replace);

        internal static bool CanEditFeature(string id) => CanSave && (id != AppearanceFeature.FeatureId || AppearanceDiagnostic == null);

        public static bool IsEnabled(string id) => id == AppearanceFeature.FeatureId
            ? Appearance.enabled
            : Shared.features.Find(x => x.id == id)?.enabled ?? true;

        public static void SetEnabled(string id, bool enabled)
        {
            if (!CanSave) throw new InvalidOperationException(Diagnostic);
            if (id == AppearanceFeature.FeatureId)
            {
                if (AppearanceDiagnostic != null) throw new InvalidOperationException(AppearanceDiagnostic);
                var previous = Appearance.enabled;
                Appearance.enabled = enabled;
                try { SaveAppearance(); }
                catch { Appearance.enabled = previous; throw; }
                Changed?.Invoke();
                return;
            }
            var entry = Shared.features.Find(x => x.id == id);
            if (entry == null) Shared.features.Add(new FeatureSwitch { id = id, enabled = enabled });
            else entry.enabled = enabled;
            SavePreferences();
        }
        public static void Export(string path) => File.WriteAllText(path, JsonUtility.ToJson(Shared, true));
        public static void ResetNewSettings()
        {
            if (!CanSave || LibraryFeature.IsBusy) throw new InvalidOperationException(WorkspaceText.Get("ja_086ca06fbe6b"));
            shared.Value = new SharedWorkspaceSettings();
            personal.Value = new PersonalWorkspaceSettings();
            SavePreferences();
        }
        public static void Import(string path)
        {
            if (!CanSave) throw new InvalidOperationException(Diagnostic);
            if (LibraryFeature.IsBusy) throw new InvalidOperationException(WorkspaceText.Get("ja_7f610af70ed3"));
            var candidate = ReadSettings<SharedWorkspaceSettings>(path);
            RemoveLegacyAppearance(candidate);
            shared.Value = candidate;
            SavePreferences();
        }
    }
}
