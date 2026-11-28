using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace network.alicelab.unityutils.editor.services
{
    [Serializable]
    public sealed class AvatarSnapshotManifest
    {
        public int Version;
        public SnapshotAsset[] Assets;
        public string CreatedAtUtc;
        public string AvatarName;
        public string AvatarScenePath;
        public string DescriptorPath;
        public string[] InputAssetGuids;
        public string[] InputDependencyHashes;
        public string[] EditorOnlyConfigurationTypes;
    }

    [Serializable]
    public sealed class SnapshotAsset
    {
        public string Kind, Guid, Path, Name, DependencyHash;
        public long LocalId;
    }

    public static class AvatarSnapshotService
    {
        public static string CreateSnapshot(AvatarContext context)
            => CreateSnapshot(context, DateTime.UtcNow);

        internal static string CreateSnapshot(AvatarContext context, DateTime utcNow)
        {
            // The window may still hold its context from before an outfit was added.
            context = AvatarContextBuilder.Build(context.Descriptor);
            var assetPaths = new HashSet<string>();
            CollectAssetPath(context.Descriptor, assetPaths);
            foreach (var renderer in context.Renderers)
            {
                CollectAssetPath(renderer, assetPaths);
                foreach (var material in renderer.sharedMaterials) CollectAssetPath(material, assetPaths);
            }
            foreach (var controller in context.AnimatorControllers) CollectAssetPath(controller, assetPaths);
            CollectAssetPath(context.ExpressionsMenu, assetPaths);
            CollectAssetPath(context.ExpressionParameters, assetPaths);

            var hashes = new Dictionary<string, string>();
            string Hash(string path)
            {
                if (!hashes.TryGetValue(path, out var hash))
                    hashes[path] = hash = AssetDatabase.GetAssetDependencyHash(path).ToString();
                return hash;
            }
            var paths = assetPaths.OrderBy(path => path, StringComparer.Ordinal).ToArray();
            var assets = new List<SnapshotAsset>();
            foreach (var asset in ReferencedAssets(context).Distinct())
            {
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long localId)) continue;
                var path = AssetDatabase.GetAssetPath(asset);
                if (string.IsNullOrEmpty(path)) continue;
                assets.Add(new SnapshotAsset { Guid = guid, LocalId = localId, Path = path, Name = asset.name,
                    Kind = asset is Material ? "Material" : asset is RuntimeAnimatorController ? "Animator Controller" : "Expression Menu",
                    DependencyHash = Hash(path) });
            }

            var manifest = new AvatarSnapshotManifest
            {
                Version = 2, Assets = assets.OrderBy(asset => asset.Guid, StringComparer.Ordinal).ThenBy(asset => asset.LocalId).ToArray(),
                CreatedAtUtc = utcNow.ToString("O"), AvatarName = context.AvatarRoot.name,
                AvatarScenePath = context.AvatarRoot.scene.path, DescriptorPath = AnimationUtility.CalculateTransformPath(context.Descriptor.transform, context.AvatarRoot.transform),
                InputAssetGuids = paths.Select(path => AssetDatabase.AssetPathToGUID(path)).ToArray(), InputDependencyHashes = paths.Select(Hash).ToArray(),
                EditorOnlyConfigurationTypes = CollectEditorOnlyTypes(context.AvatarRoot),
            };
            var json = JsonUtility.ToJson(manifest, true);
            var directory = GeneratedAssetService.CreateOperationDirectory(context.AvatarRoot, "snapshot", utcNow.ToLocalTime());
            var temporary = Path.Combine(directory, "Snapshot.json.tmp");
            try
            {
                File.WriteAllText(temporary, json);
                File.Move(temporary, Path.Combine(directory, "Snapshot.json"));
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            AssetDatabase.Refresh();
            return directory;
        }

        private static void CollectAssetPath(UnityEngine.Object target, ISet<string> paths)
        {
            if (target == null) return;
            var path = AssetDatabase.GetAssetPath(target);
            if (!string.IsNullOrEmpty(path)) paths.Add(path);
        }

        private static IEnumerable<UnityEngine.Object> ReferencedAssets(AvatarContext context)
        {
            foreach (var material in context.Materials) yield return material;
            var controllers = new HashSet<RuntimeAnimatorController>(context.AnimatorControllers);
            if (context.Descriptor is VRCAvatarDescriptor descriptor && descriptor.specialAnimationLayers != null)
                foreach (var layer in descriptor.specialAnimationLayers)
                    if (layer.animatorController != null) controllers.Add(layer.animatorController);
            var clips = new HashSet<AnimationClip>();
            foreach (var controller in controllers.ToArray())
            {
                clips.UnionWith(controller.animationClips);
                var current = controller;
                while (current is AnimatorOverrideController overrides)
                {
                    current = overrides.runtimeAnimatorController;
                    if (current == null || !controllers.Add(current)) break;
                }
            }
            foreach (var controller in controllers) yield return controller;
            foreach (var clip in clips.Where(clip => clip != null))
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    if (typeof(Renderer).IsAssignableFrom(binding.type))
                        foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                            if (key.value is Material material) yield return material;

            var visited = new HashSet<VRCExpressionsMenu>();
            var pending = new Stack<VRCExpressionsMenu>();
            if (context.ExpressionsMenu is VRCExpressionsMenu root) pending.Push(root);
            while (pending.Count > 0)
            {
                var menu = pending.Pop();
                if (!visited.Add(menu)) continue;
                yield return menu;
                if (menu.controls == null) continue;
                foreach (var control in menu.controls)
                    if (control?.type == VRCExpressionsMenu.Control.ControlType.SubMenu && control.subMenu != null)
                        pending.Push(control.subMenu);
            }
        }

        private static string[] CollectEditorOnlyTypes(GameObject root)
        {
            var types = new HashSet<string>();
            foreach (var component in root.GetComponentsInChildren<Component>(true))
                if (component is nadena.dev.ndmf.INDMFEditorOnly) types.Add(component.GetType().FullName);
            return new List<string>(types).ToArray();
        }
    }
}
