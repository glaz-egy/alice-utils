using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    public enum WorkspaceAppearanceScope { EditorWindows = 0, Disabled = 1, WorkspaceOnly = Disabled }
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
        public string wallpaper;
        public float opacity = .25f;
        public float darkness = .45f;
        public int scaleMode;
        public Vector2 alignment = new Vector2(.5f, .5f);
        public int theme;
        public Color accent = new Color(.2f,.5f,.8f);
        public WorkspaceAppearanceScope appearanceScope = WorkspaceAppearanceScope.EditorWindows;
        public float panelOpacity = .35f;
        public float editorOverlayOpacity = .15f;
        public int maxEntries = 10000;
        public long maxImportBytes = 1073741824;
        public float maxCompressionRatio = 200;
    }

    public static class WorkspaceSettings
    {
        public const string SharedPath = "ProjectSettings/AliceUnityWorkspace.json";
        public const string PersonalPath = "UserSettings/AliceUnityWorkspace.json";
        public static SharedWorkspaceSettings Shared { get; private set; }
        public static PersonalWorkspaceSettings Personal { get; private set; }
        public static bool CanSave { get; private set; } = true;
        public static string Diagnostic { get; private set; }
        public static event Action Changed;
        static WorkspaceSettings()
        {
            Shared = Load<SharedWorkspaceSettings>(SharedPath);
            Personal = Load<PersonalWorkspaceSettings>(PersonalPath);
        }
        private static T Load<T>(string path) where T : new()
        {
            path = UnityUtilsPaths.ReadPath(path);
            if (!File.Exists(path)) return new T();
            try
            {
                var json = File.ReadAllText(path);
                var header = JsonUtility.FromJson<Schema>(json);
                if (header == null || header.schemaVersion != 1) throw new InvalidDataException(WorkspaceText.Get("ja_1a69abebe831"));
                var result = JsonUtility.FromJson<T>(json);
                if (result == null) throw new InvalidDataException(WorkspaceText.Get("ja_7aaac9c094a7"));
                if (result is SharedWorkspaceSettings shared && (shared.features == null || shared.folders == null || shared.rules == null || shared.features.Exists(x => x == null || string.IsNullOrWhiteSpace(x.id)) || shared.folders.Exists(x => x == null || string.IsNullOrEmpty(x.guid)) || shared.rules.Exists(x => x == null)))
                    throw new InvalidDataException(WorkspaceText.Get("ja_3b5dbfd3022f"));
                return result;
            }
            catch (Exception e) { CanSave = false; Diagnostic = path + ": " + e.Message; return new T(); }
        }
        [Serializable] private sealed class Schema { public int schemaVersion = 0; }
        public static void Save()
        {
            if (!CanSave) throw new InvalidOperationException(Diagnostic + WorkspaceText.Get("ja_283af3f93829"));
            Write(SharedPath, Shared);
            Write(PersonalPath, Personal);
            Changed?.Invoke();
        }
        internal static void Write(string path, object value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(value, true));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        public static bool IsEnabled(string id) => Shared.features.Find(x => x.id == id)?.enabled ?? true;
        public static void SetEnabled(string id, bool enabled)
        {
            if (!CanSave) throw new InvalidOperationException(Diagnostic);
            var entry = Shared.features.Find(x => x.id == id);
            if (entry == null) Shared.features.Add(new FeatureSwitch { id = id, enabled = enabled });
            else entry.enabled = enabled;
            Save();
        }
        public static void Export(string path) => File.WriteAllText(path, JsonUtility.ToJson(Shared, true));
        public static void ResetNewSettings()
        {
            if (!CanSave || LibraryFeature.IsBusy) throw new InvalidOperationException(WorkspaceText.Get("ja_086ca06fbe6b"));
            Shared = new SharedWorkspaceSettings();
            Personal = new PersonalWorkspaceSettings();
            Save();
        }
        public static void Import(string path)
        {
            if (!CanSave) throw new InvalidOperationException(Diagnostic);
            if (LibraryFeature.IsBusy) throw new InvalidOperationException(WorkspaceText.Get("ja_7f610af70ed3"));
            string priorDiagnostic = Diagnostic;
            var candidate = Load<SharedWorkspaceSettings>(path);
            if (!CanSave)
            {
                var error = Diagnostic;
                CanSave = true;
                Diagnostic = priorDiagnostic;
                throw new InvalidDataException(error);
            }
            Shared = candidate;
            Save();
        }
    }
}
