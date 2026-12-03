using System;
using System.Collections.Generic;
using System.IO;
using network.alicelab.unityutils.editor.services;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    public sealed class FolderStylesFeature : IWorkspaceFeature
    {
        private sealed class Decoration { internal Color color; internal Texture icon; internal Texture preview; }
        private static readonly Dictionary<string, Decoration> Cache = new Dictionary<string, Decoration>();
        private static readonly List<Texture2D> OwnedPreviews = new List<Texture2D>();
        private static readonly Dictionary<string, Texture2D> ExternalPreviews = new Dictionary<string, Texture2D>();
        private const string LegacyPreviewFolder = "UserSettings/AliceUnityWorkspaceThumbnails";
        internal static readonly string PreviewFolder = UnityUtilsPreferences.PathFor("Thumbnails");
        public string Id => "folderStyles";
        public string DisplayName => WorkspaceText.Get("ja_64b05568ca0d");
        public void Start()
        {
            Stop();
            EditorApplication.projectWindowItemOnGUI += Draw;
            EditorApplication.projectChanged += Queue;
            WorkspaceSettings.Changed += Queue;
            Queue();
        }
        public void Stop()
        {
            EditorApplication.projectWindowItemOnGUI -= Draw;
            EditorApplication.projectChanged -= Queue;
            WorkspaceSettings.Changed -= Queue;
            EditorApplication.delayCall -= Rebuild;
            ClearCache();
        }
        private static void ClearCache()
        {
            Cache.Clear();
            foreach (var texture in OwnedPreviews) if (texture) UnityEngine.Object.DestroyImmediate(texture);
            OwnedPreviews.Clear();
            ExternalPreviews.Clear();
        }
        private static void Queue() { EditorApplication.delayCall -= Rebuild; EditorApplication.delayCall += Rebuild; }

        private static string LegacyPreviewPath(string name) => UnityUtilsPaths.ReadPath(LegacyPreviewFolder + "/" + name);

        internal static void MigratePreviews(SharedWorkspaceSettings settings)
        {
            foreach (var style in settings.folders)
            {
                var name = style.previewCacheName;
                if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name) continue;
                var source = LegacyPreviewPath(name);
                var destination = Path.Combine(PreviewFolder, name);
                if (File.Exists(destination) || !File.Exists(source) || new FileInfo(source).Length > 1024 * 1024) continue;
                try { UnityUtilsPreferences.WriteFile(destination, temp => File.Copy(source, temp), replace: false); }
                catch (IOException) when (File.Exists(destination)) { }
            }
        }
        public static FolderStyle Resolve(string guid, string path)
        {
            var settings = WorkspaceSettings.Shared;
            var exact = settings.folders.Find(x => x.guid == guid);
            if (exact != null) return exact;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(parent) && parent.StartsWith("Assets", StringComparison.Ordinal))
            {
                string parentGuid = AssetDatabase.AssetPathToGUID(parent);
                var inherited = settings.folders.Find(x => x.guid == parentGuid && x.inherit);
                if (inherited != null) return inherited;
                parent = Path.GetDirectoryName(parent)?.Replace('\\', '/');
            }
            string name = Path.GetFileName(path);
            foreach (var rule in settings.rules)
                foreach (var alias in (rule.aliases ?? "").Split(','))
                    if (string.Equals(name, alias.Trim(), StringComparison.OrdinalIgnoreCase))
                        return new FolderStyle { color = rule.color, icon = rule.icon };
            return null;
        }
        private static void Rebuild()
        {
            ClearCache();
            foreach (var path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsValidFolder(path)) continue;
                var guid = AssetDatabase.AssetPathToGUID(path);
                var style = Resolve(guid, path);
                if (style == null) continue;
                Texture preview = string.IsNullOrEmpty(style.previewGuid) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(style.previewGuid));
                if (!preview && !string.IsNullOrEmpty(style.previewCacheName) && Path.GetFileName(style.previewCacheName) == style.previewCacheName)
                {
                    if (ExternalPreviews.TryGetValue(style.previewCacheName, out var cachedPreview)) preview = cachedPreview;
                    else
                    {
                    ExternalPreviews[style.previewCacheName] = null;
                    var cached = PreviewFolder == null ? null : Path.Combine(PreviewFolder, style.previewCacheName);
                    if (!File.Exists(cached)) cached = LegacyPreviewPath(style.previewCacheName);
                    Texture2D texture = null;
                    try
                    {
                        if (File.Exists(cached) && new FileInfo(cached).Length <= 1024 * 1024)
                        {
                            texture = new Texture2D(2,2) { hideFlags = HideFlags.HideAndDontSave };
                            if (ImageConversion.LoadImage(texture, File.ReadAllBytes(cached), true))
                            {
                                preview = texture;
                                ExternalPreviews[style.previewCacheName] = texture;
                                OwnedPreviews.Add(texture);
                                texture = null;
                            }
                        }
                    }
                    catch (IOException) { /* Missing cache falls back to the category icon. */ }
                    finally { if (texture) UnityEngine.Object.DestroyImmediate(texture); }
                    }
                }
                Cache[guid] = new Decoration
                {
                    color = style.color,
                    icon = EditorGUIUtility.IconContent(string.IsNullOrEmpty(style.icon) ? "Folder Icon" : style.icon).image,
                    preview = preview
                };
            }
            EditorApplication.RepaintProjectWindow();
        }
        private static void Draw(string guid, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || !Cache.TryGetValue(guid, out var item)) return;
            bool grid = rect.height > 20;
            var iconRect = grid ? new Rect(rect.x + 3, rect.y + 3, Mathf.Min(rect.width - 6, rect.height - 20), Mathf.Min(rect.width - 6, rect.height - 20)) : new Rect(rect.x, rect.y, 16, 16);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3, grid ? iconRect.height : rect.height), item.color);
            var preview = item.preview;
            if (preview) GUI.DrawTexture(iconRect, preview, ScaleMode.ScaleToFit);
            else if (item.icon)
            {
                var prior = GUI.color;
                GUI.color = item.color;
                GUI.DrawTexture(iconRect, item.icon, ScaleMode.ScaleToFit);
                GUI.color = prior;
            }
        }
        public void DrawSettings()
        {
            EditorGUILayout.LabelField(WorkspaceText.Get("ja_229749d9c815"));
            foreach (var rule in WorkspaceSettings.Shared.rules)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    rule.aliases = EditorGUILayout.TextField(rule.aliases);
                    rule.color = EditorGUILayout.ColorField(rule.color, GUILayout.Width(70));
                }
            }
            EditorGUILayout.HelpBox(WorkspaceText.Get("ja_ea7bc84a1f2d"), MessageType.Info);
            if (GUILayout.Button(WorkspaceText.Get("ja_f4a571135214"))) FolderStyleWindow.Open();
        }
        [MenuItem("Assets/Alice Unity Utils/フォルダ表示を設定", false, 2000)]
        private static void Edit() => FolderStyleWindow.Open();
        [MenuItem("Assets/Alice Unity Utils/フォルダ表示を設定", true)]
        private static bool CanEdit() => AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(Selection.activeObject));
    }

    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils.workspace", "network.alice-lab.avatar-utils.workspace.editor", "FolderStyleWindow")]
    internal sealed class FolderStyleWindow : EditorWindow
    {
        private string guid;
        private Color tint = new Color(.25f,.65f,.8f);
        private Texture2D preview;
        private bool inherit = true;
        private string previewCacheName;
        private string diagnostic;
        private int icon;
        private static readonly string[] Icons = { "Folder Icon", "Texture Icon", "Material Icon", "Mesh Icon", "AnimationClip Icon", "Shader Icon", "Prefab Icon", "AudioClip Icon", "cs Script Icon" };
        internal static void Open()
        {
            var path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!AssetDatabase.IsValidFolder(path)) { EditorUtility.DisplayDialog(WorkspaceText.Get("ja_387086dc4cda"), WorkspaceText.Get("ja_531457c5a587"), "OK"); return; }
            var window = GetWindow<FolderStyleWindow>(WorkspaceText.Get("ja_387086dc4cda"));
            window.guid = AssetDatabase.AssetPathToGUID(path);
            var style = WorkspaceSettings.Shared.folders.Find(x => x.guid == window.guid);
            window.tint = style?.color ?? new Color(.25f,.65f,.8f);
            window.inherit = style?.inherit ?? true;
            window.icon = Math.Max(0, Array.IndexOf(Icons, style?.icon));
            window.preview = style == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(style.previewGuid ?? ""));
            window.previewCacheName = style?.previewCacheName;
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField(AssetDatabase.GUIDToAssetPath(guid));
            tint = EditorGUILayout.ColorField(WorkspaceText.Get("ja_51b72e2f6370"), tint);
            icon = EditorGUILayout.Popup(WorkspaceText.Get("ja_f5c1e78a9172"), icon, Icons);
            inherit = EditorGUILayout.Toggle(WorkspaceText.Get("ja_f5e2a52eff81"), inherit);
            preview = (Texture2D)EditorGUILayout.ObjectField(WorkspaceText.Get("ja_a1985062f565"), preview, typeof(Texture2D), false);
            EditorGUILayout.LabelField(WorkspaceText.Get("ja_958ed1f20a46"), previewCacheName ?? WorkspaceText.Get("ja_3a203c49e473"));
            if (GUILayout.Button(WorkspaceText.Get("ja_1601a9ea8dcc")))
            {
                string path = EditorUtility.OpenFilePanel(WorkspaceText.Get("ja_8c7dfa716122"), "", "png,jpg,jpeg");
                if (!string.IsNullOrEmpty(path) && EditorUtility.DisplayDialog(WorkspaceText.Get("ja_d5756ca5bcfa"), path + WorkspaceText.Get("ja_cae4a8d11f48") + FolderStylesFeature.PreviewFolder + WorkspaceText.Get("ja_284a3291f1ab"), WorkspaceText.Get("ja_ee33d8dd2b20"), WorkspaceText.Get("ja_928a54f145b5")))
                {
                    try { previewCacheName = CachePreview(path); preview = null; diagnostic = null; }
                    catch (Exception e) { diagnostic = e.Message; }
                }
            }
            if (GUILayout.Button(WorkspaceText.Get("ja_bad0cff31ce2"))) { preview = null; previewCacheName = null; }
            if (!string.IsNullOrEmpty(diagnostic)) EditorGUILayout.HelpBox(diagnostic, MessageType.Warning);
            using (new EditorGUI.DisabledScope(!WorkspaceSettings.CanSave || string.IsNullOrEmpty(guid)))
            {
                if (GUILayout.Button(WorkspaceText.Get("ja_8c5d3a09723d")))
                {
                    WorkspaceSettings.Shared.folders.RemoveAll(x => x.guid == guid);
                    WorkspaceSettings.Shared.folders.Add(new FolderStyle { guid = guid, color = tint, icon = Icons[icon], inherit = inherit, previewGuid = preview ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(preview)) : "", previewCacheName = previewCacheName });
                    WorkspaceSettings.Save();
                }
                if (GUILayout.Button(WorkspaceText.Get("ja_0ce14ea84ddf")))
                {
                    WorkspaceSettings.Shared.folders.RemoveAll(x => x.guid == guid);
                    WorkspaceSettings.Save();
                }
            }
        }
        internal static string CachePreview(string path)
        {
            if (FolderStylesFeature.PreviewFolder == null) throw new InvalidOperationException(WorkspaceText.Get("workspacePathUnavailable"));
            if (new FileInfo(path).Length > 16 * 1024 * 1024) throw new InvalidDataException(WorkspaceText.Get("ja_4c6cc39f1236"));
            var source = new Texture2D(2,2) { hideFlags = HideFlags.HideAndDontSave };
            Texture2D result = null;
            RenderTexture target = null;
            var previous = RenderTexture.active;
            try
            {
                if (!ImageConversion.LoadImage(source, File.ReadAllBytes(path)) || source.width > 8192 || source.height > 8192) throw new InvalidDataException(WorkspaceText.Get("ja_8b7a26502ddc"));
                float ratio = Mathf.Min(1, 256f / Mathf.Max(source.width, source.height));
                int width = Mathf.Max(1, Mathf.RoundToInt(source.width * ratio));
                int height = Mathf.Max(1, Mathf.RoundToInt(source.height * ratio));
                target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                result = new Texture2D(width, height, TextureFormat.RGBA32, false);
                result.ReadPixels(new Rect(0,0,width,height),0,0); result.Apply();
                Directory.CreateDirectory(FolderStylesFeature.PreviewFolder);
                string name = Guid.NewGuid().ToString("N") + ".png";
                File.WriteAllBytes(Path.Combine(FolderStylesFeature.PreviewFolder,name), ImageConversion.EncodeToPNG(result));
                return name;
            }
            finally
            {
                RenderTexture.active = previous;
                if (target) RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(source);
                if (result) UnityEngine.Object.DestroyImmediate(result);
            }
        }
    }
}
