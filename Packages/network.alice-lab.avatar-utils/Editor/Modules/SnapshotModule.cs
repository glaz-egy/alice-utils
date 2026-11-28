using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.services;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.editor.modules
{
    [AvatarToolModule("network.alice-lab.unity-utils.snapshot")]
    internal sealed class SnapshotModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.unity-utils.snapshot";
        public override string DisplayName => "Snapshot";
        public override string Description => "アバターの参照を記録し、2件のSnapshotを比較";
        public override int Order => 90;
        public override AvatarToolCategory Category => AvatarToolCategory.Utility;

        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header(DisplayName, "衣装追加の前後でSnapshotを作成すると、Material・Animator Controller・Expression Menuの参照を比較できます。依存ハッシュは保存済みアセットを対象にします。");
            if (context.Avatar == null) { root.Add(Text("対象アバターを選択してください。")); return root; }
            var key = Id + "." + context.Avatar.AvatarRoot.GetInstanceID();
            var folder = UnityUtilsSettings.instance.EffectiveGeneratedAssetPath;
            var comparison = new VisualElement();
            root.Add(new Button(() =>
            {
                try
                {
                    var directory = AvatarSnapshotService.CreateSnapshot(context.Avatar);
                    var latest = SessionState.GetString(key + ".after", "");
                    var path = Path.Combine(directory, "Snapshot.json");
                    if (latest.Length != 0) SessionState.SetString(key + ".before", latest);
                    if (SessionState.GetString(key + ".before", "").Length == 0) SessionState.SetString(key + ".before", path);
                    else SessionState.SetString(key + ".after", path);
                    Refresh();
                    EditorUtility.RevealInFinder(directory);
                }
                catch (Exception e) { comparison.Add(new HelpBox(e.Message, HelpBoxMessageType.Error)); }
            }) { text = "Snapshotを作成" });
            root.Add(Text("出力先: " + folder));
            root.Add(comparison);
            Refresh();
            return root;

            void Refresh()
            {
                comparison.Clear();
                var before = Picker("比較前", ".before");
                var after = Picker("比較後", ".after");
                if (before.Length == 0 || after.Length == 0) return;
                try
                {
                    var older = AvatarSnapshotDiff.Read(before);
                    var newer = AvatarSnapshotDiff.Read(after);
                    comparison.Add(Text($"{older.AvatarName}（{older.CreatedAtUtc}） → {newer.AvatarName}（{newer.CreatedAtUtc}）"));
                    var diff = AvatarSnapshotDiff.Compare(older, newer);
                    if (diff.Legacy)
                        comparison.Add(new HelpBox("旧形式を含むため、両方に記録された方式で比較します。現在のプロジェクトで型を確認できるメインアセットが対象です。サブアセットやサブメニューの詳細は含みません。型を確認できないGUID: " + diff.UnresolvedGuids.Count, HelpBoxMessageType.Info));
                    AddGroup("追加", diff.Added.Select(Describe));
                    AddGroup("変更", diff.Changed.Select(change => Describe(change.Before) +
                        ((change.Before.Path != change.After.Path || change.Before.Name != change.After.Name) ? " → " + Describe(change.After) : "") +
                        (change.Before.DependencyHash != change.After.DependencyHash ? "（依存ハッシュ変更）" : "")));
                    AddGroup("参照から外れた", diff.Removed.Select(Describe));
                }
                catch (Exception e) { comparison.Add(new HelpBox(e.Message, HelpBoxMessageType.Error)); }
            }

            string Picker(string title, string suffix)
            {
                string path = SessionState.GetString(key + suffix, "");
                comparison.Add(new Button(() =>
                {
                    var start = File.Exists(path) ? Path.GetDirectoryName(path) : folder;
                    var selected = EditorUtility.OpenFilePanel(title + "のSnapshotを選択",
                        Directory.Exists(start) ? Path.GetFullPath(start) : Application.dataPath, "json");
                    if (string.IsNullOrEmpty(selected)) return;
                    SessionState.SetString(key + suffix, selected);
                    Refresh();
                }) { text = title + "のSnapshotを選択" });
                if (path.Length != 0) comparison.Add(Text(path));
                return path;
            }

            void AddGroup(string title, IEnumerable<string> entries)
            {
                var rows = entries.ToList();
                var group = new Foldout { text = $"{title}（{rows.Count}）", value = rows.Count > 0 };
                foreach (var row in rows) group.Add(Text(row));
                comparison.Add(group);
            }
        }

        private static string Describe(SnapshotAsset asset) => $"{asset.Kind}　{asset.Name}　{asset.Path}";
    }
}
