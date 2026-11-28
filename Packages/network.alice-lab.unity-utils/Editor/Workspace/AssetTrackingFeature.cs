using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    public enum ReviewState { Seen, Unseen, Ignored }
    [Serializable] public sealed class TrackedAsset
    {
        public string guid;
        public string path;
        public long firstSeenAt;
        public long lastImportAt;
        public ReviewState state;
    }
    [Serializable] internal sealed class AssetIndex
    {
        public int schemaVersion = 1;
        public List<TrackedAsset> assets = new List<TrackedAsset>();
        public List<string> excludedPaths = new List<string>();
    }
    public sealed class AssetTrackingFeature : IWorkspaceFeature
    {
        internal static string IndexPath = "UserSettings/AliceUnityWorkspaceReviews.json";
        private static AssetIndex index;
        private static readonly Dictionary<string, TrackedAsset> ByGuid = new Dictionary<string, TrackedAsset>();
        private static readonly Dictionary<string, int> UnseenCounts = new Dictionary<string, int>();
        private static readonly HashSet<string> Pending = new HashSet<string>();
        private static string[] scan;
        private static int cursor;
        private static bool baseline;
        private static bool active;
        private static bool protectedIndex;
        private static bool dirty;
        public static string Diagnostic { get; private set; }
        public static bool IsScanning => scan != null;
        public static IEnumerable<TrackedAsset> Assets => ByGuid.Values;
        public string Id => "newAssetHighlight";
        public string DisplayName => WorkspaceText.Get("ja_14abb05b8bef");
        public void Start()
        {
            Stop();
            ByGuid.Clear();
            Pending.Clear();
            protectedIndex = false;
            var readPath = UnityUtilsPaths.ReadPath(IndexPath);
            baseline = !File.Exists(readPath);
            index = new AssetIndex();
            if (!baseline)
            {
                try
                {
                    index = JsonUtility.FromJson<AssetIndex>(File.ReadAllText(readPath));
                    if (index == null || index.schemaVersion != 1 || index.assets == null || index.excludedPaths == null)
                        throw new InvalidDataException(WorkspaceText.Get("ja_3adec73f17de"));
                    foreach (var asset in index.assets)
                    {
                        if (asset == null || !Guid.TryParseExact(asset.guid, "N", out _) || string.IsNullOrEmpty(asset.path) || !Enum.IsDefined(typeof(ReviewState), asset.state)) throw new InvalidDataException(WorkspaceText.Get("ja_43746c0e4a99"));
                        ByGuid.Add(asset.guid, asset);
                    }
                }
                catch (Exception e)
                {
                    Diagnostic = e.Message + WorkspaceText.Get("ja_4695ada48c9d");
                    baseline = true;
                    protectedIndex = true;
                    index = new AssetIndex();
                    ByGuid.Clear();
                }
            }
            scan = AssetDatabase.GetAllAssetPaths().Where(Eligible).ToArray();
            cursor = 0;
            active = true;
            EditorApplication.update += Update;
            Selection.selectionChanged += Selected;
            EditorApplication.projectWindowItemOnGUI += Draw;
        }
        public void Stop()
        {
            EditorApplication.update -= Update;
            Selection.selectionChanged -= Selected;
            EditorApplication.projectWindowItemOnGUI -= Draw;
            if (active && scan == null) Save();
            active = false;
            scan = null;
            UnseenCounts.Clear();
        }
        private static bool Eligible(string path) => path.StartsWith("Assets/", StringComparison.Ordinal) &&
            !index.excludedPaths.Any(x => !string.IsNullOrWhiteSpace(x) && (path == x.TrimEnd('/') || path.StartsWith(x.TrimEnd('/') + "/", StringComparison.Ordinal)));
        internal static void Queue(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!active) return;
            foreach (var path in imported.Concat(deleted).Concat(moved).Concat(movedFrom)) Pending.Add(path);
        }
        private static void Observe(string path, bool markNew, bool imported = true)
        {
            if (!Eligible(path) || (!File.Exists(path) && !Directory.Exists(path))) return;
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid)) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!ByGuid.TryGetValue(guid, out var asset))
            {
                asset = new TrackedAsset { guid = guid, firstSeenAt = now, state = markNew && !AssetDatabase.IsValidFolder(path) ? ReviewState.Unseen : ReviewState.Seen };
                ByGuid.Add(guid, asset);
            }
            asset.path = path;
            if (imported) asset.lastImportAt = now;
            dirty = true;
        }
        private static void Update()
        {
            if (scan != null)
            {
                int end = Math.Min(cursor + 300, scan.Length);
                for (; cursor < end; cursor++) Observe(scan[cursor], !baseline, false);
                if (cursor < scan.Length) return;
                scan = null;
                var missing = ByGuid.Values.Where(x =>
                {
                    string current = AssetDatabase.GUIDToAssetPath(x.guid);
                    return string.IsNullOrEmpty(current) || (!File.Exists(current) && !Directory.Exists(current));
                }).Select(x => x.guid).ToArray();
                foreach (var guid in missing) ByGuid.Remove(guid);
            }
            if (Pending.Count > 0)
            {
                foreach (var path in Pending.Take(300).ToArray()) { Observe(path, true); Pending.Remove(path); }
                // Deleted and moved-from records are resolved by GUID, so moves preserve review state.
                foreach (var asset in ByGuid.Values.Where(x => !File.Exists(x.path) && !Directory.Exists(x.path)).ToArray())
                {
                    var path = AssetDatabase.GUIDToAssetPath(asset.guid);
                    if (string.IsNullOrEmpty(path) || (!File.Exists(path) && !Directory.Exists(path))) ByGuid.Remove(asset.guid);
                    else asset.path = path;
                }
                dirty = true;
            }
            if (!dirty) return;
            Recount();
            Save();
            EditorApplication.RepaintProjectWindow();
        }
        private static void Recount()
        {
            UnseenCounts.Clear();
            foreach (var asset in ByGuid.Values)
            {
                if (asset.state != ReviewState.Unseen || !Eligible(asset.path)) continue;
                UnseenCounts[asset.guid] = 1;
                var parent = Path.GetDirectoryName(asset.path)?.Replace('\\', '/');
                while (!string.IsNullOrEmpty(parent) && parent.StartsWith("Assets", StringComparison.Ordinal))
                {
                    var guid = AssetDatabase.AssetPathToGUID(parent);
                    UnseenCounts.TryGetValue(guid, out int count);
                    UnseenCounts[guid] = count + 1;
                    parent = Path.GetDirectoryName(parent)?.Replace('\\', '/');
                }
            }
        }
        private static void Save()
        {
            if (!dirty || protectedIndex || index == null) { dirty = false; return; }
            try { index.assets = ByGuid.Values.ToList(); WorkspaceSettings.Write(IndexPath, index); dirty = false; }
            catch (Exception e) { protectedIndex = true; dirty = false; Diagnostic = e.Message; }
        }
        private static void Selected()
        {
            if (!WorkspaceSettings.Personal.selectionMarksSeen) return;
            MarkSelected(ReviewState.Seen);
        }
        public static void MarkSelected(ReviewState state)
        {
            if (!active || scan != null) return;
            foreach (var obj in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (AssetDatabase.IsValidFolder(path)) continue;
                var guid = AssetDatabase.AssetPathToGUID(path);
                if (ByGuid.TryGetValue(guid, out var asset)) { asset.state = state; dirty = true; }
            }
        }
        private static void Draw(string guid, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || !UnseenCounts.TryGetValue(guid, out int count)) return;
            GUI.Label(new Rect(rect.xMax - 30, rect.y, 30, 16), new GUIContent("●" + count, WorkspaceText.Get("ja_d2f0b1109381")), EditorStyles.miniLabel);
        }
        public void DrawSettings()
        {
            WorkspaceSettings.Personal.selectionMarksSeen = EditorGUILayout.Toggle(WorkspaceText.Get("ja_378c86d3fcf1"), WorkspaceSettings.Personal.selectionMarksSeen);
            EditorGUILayout.LabelField(IsScanning ? WorkspaceText.Format("trackingScan", cursor, scan.Length) : WorkspaceText.Format("trackingCount", ByGuid.Count, ByGuid.Values.Count(x => x.state == ReviewState.Unseen)));
            if (!string.IsNullOrEmpty(Diagnostic)) EditorGUILayout.HelpBox(Diagnostic, MessageType.Warning);
            if (index == null) return;
            var exclusions = EditorGUILayout.TextField(WorkspaceText.Get("ja_2690904e8ae8"), string.Join(";", index.excludedPaths));
            if (exclusions != string.Join(";", index.excludedPaths)) { index.excludedPaths = exclusions.Split(';').Where(x => !string.IsNullOrWhiteSpace(x)).ToList(); dirty = true; }
            if (GUILayout.Button(WorkspaceText.Get("ja_4c33795e52b8")) && EditorUtility.DisplayDialog(WorkspaceText.Get("ja_5f1c1aceee9e"), WorkspaceText.Get("ja_668d9817db89"), WorkspaceText.Get("ja_cf3c793ba104"), WorkspaceText.Get("ja_928a54f145b5")))
            {
                foreach (var asset in ByGuid.Values) asset.state = ReviewState.Seen;
                dirty = true;
            }
        }
        [MenuItem("Assets/Alice Unity Utils/確認済みにする", false, 2001)] private static void Seen() => MarkSelected(ReviewState.Seen);
        [MenuItem("Assets/Alice Unity Utils/未確認にする", false, 2002)] private static void Unseen() => MarkSelected(ReviewState.Unseen);
        [MenuItem("Assets/Alice Unity Utils/追跡から除外", false, 2003)] private static void Ignore() => MarkSelected(ReviewState.Ignored);
    }
    internal sealed class WorkspaceAssetPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom, bool didDomainReload) => AssetTrackingFeature.Queue(imported, deleted, moved, movedFrom);
    }
}
