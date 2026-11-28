using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    public sealed class LibraryFeature : IWorkspaceFeature
    {
        public string Id => "libraryImport";
        public string DisplayName => WorkspaceText.Get("ja_066f7ee55d2a");
        public static bool IsBusy => false;
        private const int PageSize = 100;
        private string search = "";
        private int filter;
        private int page;
        public void Start() { }
        public void Stop() { }
        internal static IEnumerable<TrackedAsset> History(IEnumerable<TrackedAsset> assets, string search, int filter) =>
            assets.Where(x => x.path.StartsWith("Assets/",StringComparison.Ordinal) &&
                (string.IsNullOrEmpty(search) || x.path.IndexOf(search,StringComparison.OrdinalIgnoreCase) >= 0) &&
                (filter == 0 || (filter == 1 && x.state == ReviewState.Unseen) || (filter == 2 && x.state == ReviewState.Seen) || (filter == 3 && x.state == ReviewState.Ignored)))
                .OrderByDescending(x => x.firstSeenAt).ThenBy(x => x.path,StringComparer.OrdinalIgnoreCase);
        public void DrawSettings()
        {
            EditorGUILayout.HelpBox(WorkspaceText.Get("assetHistoryHelp"),MessageType.Info);
            if (!WorkspaceRegistry.IsRunning("newAssetHighlight"))
            {
                EditorGUILayout.HelpBox(WorkspaceText.Get("assetHistoryTrackingOff"),MessageType.Info);
                if (GUILayout.Button(WorkspaceText.Get("assetHistoryEnableTracking"))) WorkspaceSettings.SetEnabled("newAssetHighlight",true);
                return;
            }
            if (AssetTrackingFeature.IsScanning)
            {
                EditorGUILayout.LabelField(WorkspaceText.Get("assetHistoryScanning"));
                return;
            }
            if (!string.IsNullOrEmpty(AssetTrackingFeature.Diagnostic)) EditorGUILayout.HelpBox(AssetTrackingFeature.Diagnostic,MessageType.Warning);
            EditorGUI.BeginChangeCheck();
            search = EditorGUILayout.TextField(WorkspaceText.Get("ja_3f348699b9b6"),search);
            filter = EditorGUILayout.Popup(WorkspaceText.Get("assetHistoryFilter"),filter,new[] {
                WorkspaceText.Get("ja_e7b224ee4d64"),WorkspaceText.Get("assetHistoryNew"),WorkspaceText.Get("assetHistorySeen"),WorkspaceText.Get("assetHistoryIgnored") });
            if (EditorGUI.EndChangeCheck()) page = 0;
            var items = History(AssetTrackingFeature.Assets,search,filter).Where(x => !AssetDatabase.IsValidFolder(x.path)).ToList();
            EditorGUILayout.LabelField(WorkspaceText.Format("assetHistoryCount",items.Count,items.Count(x => x.state == ReviewState.Unseen)));
            int pages = Math.Max(1,(items.Count+PageSize-1)/PageSize);
            page = Mathf.Clamp(page,0,pages-1);
            foreach (var item in items.Skip(page*PageSize).Take(PageSize))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var icon = AssetDatabase.GetCachedIcon(item.path);
                    if (icon) GUILayout.Label(icon,GUILayout.Width(20),GUILayout.Height(20));
                    GUILayout.Label(WorkspaceText.Get(item.state == ReviewState.Unseen ? "assetHistoryNew" : item.state == ReviewState.Seen ? "assetHistorySeen" : "assetHistoryIgnored"),GUILayout.Width(90));
                    if (GUILayout.Button(new GUIContent(item.path,WorkspaceText.Get("assetHistorySelect")),EditorStyles.linkLabel))
                    {
                        var asset = AssetDatabase.LoadMainAssetAtPath(item.path);
                        if (asset) { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
                    }
                }
                EditorGUILayout.LabelField(WorkspaceText.Get("assetHistoryDetectedAt"),FormatTime(item.firstSeenAt),EditorStyles.miniLabel);
            }
            if (items.Count == 0) EditorGUILayout.LabelField(WorkspaceText.Get("assetHistoryEmpty"));
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(page == 0)) if (GUILayout.Button(WorkspaceText.Get("assetHistoryPrevious"))) page--;
                GUILayout.Label(WorkspaceText.Format("assetHistoryPage",page+1,pages));
                using (new EditorGUI.DisabledScope(page+1 >= pages)) if (GUILayout.Button(WorkspaceText.Get("assetHistoryNext"))) page++;
            }
        }
        private static string FormatTime(long time) => time > 0 && time <= 253402300799 ? DateTimeOffset.FromUnixTimeSeconds(time).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss") : WorkspaceText.Get("assetHistoryUnknown");
    }
}