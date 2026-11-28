using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace network.alicelab.unityutils.editor.services
{
    internal sealed class AvatarSnapshotDiff
    {
        internal readonly List<SnapshotAsset> Added = new List<SnapshotAsset>();
        internal readonly List<(SnapshotAsset Before, SnapshotAsset After)> Changed = new List<(SnapshotAsset, SnapshotAsset)>();
        internal readonly List<SnapshotAsset> Removed = new List<SnapshotAsset>();
        internal bool Legacy;
        internal readonly HashSet<string> UnresolvedGuids = new HashSet<string>();

        internal static AvatarSnapshotManifest Read(string file)
        {
            var manifest = JsonUtility.FromJson<AvatarSnapshotManifest>(File.ReadAllText(file));
            if (manifest == null || string.IsNullOrEmpty(manifest.CreatedAtUtc) || string.IsNullOrEmpty(manifest.AvatarName))
                throw new InvalidDataException("Avatar UtilsのSnapshotを選んでください。");
            if (manifest.Version != 0 && manifest.Version != 2)
                throw new InvalidDataException($"Snapshotの形式（バージョン {manifest.Version}）に対応していません。");
            return manifest;
        }

        internal static AvatarSnapshotDiff Compare(AvatarSnapshotManifest before, AvatarSnapshotManifest after)
        {
            var diff = new AvatarSnapshotDiff { Legacy = before.Version == 0 || after.Version == 0 };
            var previous = diff.Index(before);
            var current = diff.Index(after);
            foreach (var pair in current)
            {
                if (!previous.TryGetValue(pair.Key, out var old)) diff.Added.Add(pair.Value);
                else if (old.DependencyHash != pair.Value.DependencyHash || old.Path != pair.Value.Path || old.Name != pair.Value.Name)
                    diff.Changed.Add((old, pair.Value));
            }
            foreach (var pair in previous)
                if (!current.ContainsKey(pair.Key)) diff.Removed.Add(pair.Value);
            return diff;
        }

        private Dictionary<(string, long), SnapshotAsset> Index(AvatarSnapshotManifest manifest)
        {
            var entries = Legacy ? LegacyFiles(manifest) : manifest.Assets ?? throw new InvalidDataException("Snapshotのアセット一覧がありません。");
            var index = new Dictionary<(string, long), SnapshotAsset>();
            foreach (var asset in entries.OrderBy(asset => asset?.Kind, StringComparer.Ordinal)
                         .ThenBy(asset => asset?.Path, StringComparer.Ordinal).ThenBy(asset => asset?.LocalId))
            {
                if (asset == null || string.IsNullOrEmpty(asset.Guid) || string.IsNullOrEmpty(asset.Kind) ||
                    string.IsNullOrEmpty(asset.DependencyHash) || !index.TryAdd((asset.Guid, asset.LocalId), asset))
                    throw new InvalidDataException("Snapshotのアセット記録が不完全または重複しています。");
            }
            return index;
        }

        private IEnumerable<SnapshotAsset> LegacyFiles(AvatarSnapshotManifest manifest)
        {
            var guids = manifest.InputAssetGuids;
            var hashes = manifest.InputDependencyHashes;
            if (guids == null || hashes == null || guids.Length != hashes.Length)
                throw new InvalidDataException("旧形式SnapshotのGUIDと依存ハッシュが対応していません。");
            for (int i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var type = string.IsNullOrEmpty(path) ? null : AssetDatabase.GetMainAssetTypeAtPath(path);
                if (type == null) { UnresolvedGuids.Add(guids[i]); continue; }
                string kind;
                if (typeof(Material).IsAssignableFrom(type)) kind = "Material";
                else if (typeof(RuntimeAnimatorController).IsAssignableFrom(type)) kind = "Animator Controller";
                else if (typeof(VRCExpressionsMenu).IsAssignableFrom(type)) kind = "Expression Menu";
                else continue;
                yield return new SnapshotAsset { Guid = guids[i], Path = path, Name = Path.GetFileNameWithoutExtension(path),
                    DependencyHash = hashes[i], Kind = kind };
            }
        }
    }
}
