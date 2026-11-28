using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;

namespace network.alicelab.unityutils.editor.analyzers
{
    public sealed class PhysBoneAnalyzer : IAvatarAnalyzer
    {
        public string Id => "network.alice-lab.unity-utils.physbone";
        public IEnumerable<AvatarIssue> Analyze(AvatarContext context)
        {
            if (context.PhysBones.Count > 64) yield return Issue("large-count", "PhysBone数が多い", $"PhysBoneが {context.PhysBones.Count} 個あります。パフォーマンス参考値として確認してください。", IssueSeverity.Suggestion, context.AvatarRoot);
            foreach (var bone in context.PhysBones)
            {
                using var serialized = new SerializedObject(bone);
                var root = serialized.FindProperty("rootTransform")?.objectReferenceValue as Transform;
                var owner = Path(bone.transform);
                if (root != null && !root.IsChildOf(context.AvatarRoot.transform)) yield return Issue("root-outside", "PhysBone Rootがアバター外", $"{owner} / rootTransform → {Path(root)}", IssueSeverity.Error, bone);
                if (!bone.gameObject.activeInHierarchy && bone is Behaviour behaviour && behaviour.enabled) yield return Issue("disabled-host", "無効Object上のPhysBone", $"{bone.name} は無効なGameObject上で有効です。", IssueSeverity.Warning, bone);
                foreach (var field in new[] { "colliders", "ignoreTransforms" })
                {
                    var list = serialized.FindProperty(field);
                    if (list == null || !list.isArray) continue;
                    for (int i = 0; i < list.arraySize; i++)
                    {
                        var element = list.GetArrayElementAtIndex(i);
                        var location = $"{owner} / {bone.GetType().Name} / {field}[{i}]";
                        var target = element.objectReferenceValue as Component;
                        if (target == null)
                        {
                            bool broken = element.objectReferenceInstanceIDValue != 0;
                            yield return Issue(element.propertyPath, broken ? "PhysBoneの参照切れ" : "PhysBoneの配列要素が未設定",
                                $"{location} の参照を割り当てるか、不要な要素を削除してください。", broken ? IssueSeverity.Error : IssueSeverity.Warning, bone);
                        }
                        else if (!target.transform.IsChildOf(context.AvatarRoot.transform))
                            yield return Issue(element.propertyPath, "PhysBoneの参照先がアバター外", $"{location} → {Path(target.transform)}", IssueSeverity.Error, bone);
                        else if (field == "ignoreTransforms" && !target.transform.IsChildOf(root != null ? root : bone.transform))
                            yield return Issue(element.propertyPath, "Ignore TransformがPhysBoneのRoot範囲外",
                                $"{location} → {Path(target.transform)}。Root: {Path(root != null ? root : bone.transform)}", IssueSeverity.Warning, bone);
                    }
                }
            }
            foreach (var collider in context.PhysBoneColliders)
            {
                using var serialized = new SerializedObject(collider);
                var root = serialized.FindProperty("rootTransform")?.objectReferenceValue as Transform;
                if (root != null && !root.IsChildOf(context.AvatarRoot.transform))
                    yield return Issue("collider-root-outside", "ColliderのRootがアバター外", $"{Path(collider.transform)} / rootTransform → {Path(root)}", IssueSeverity.Error, collider);
            }
        }

        internal static bool IsListElement(string path) =>
            path.StartsWith("colliders.Array.data[", System.StringComparison.Ordinal) ||
            path.StartsWith("ignoreTransforms.Array.data[", System.StringComparison.Ordinal);

        private static string Path(Transform transform) => AnimationUtility.CalculateTransformPath(transform, null);

        private static AvatarIssue Issue(string suffix, string title, string description, IssueSeverity severity, Object target) => new AvatarIssue
        {
            Id = "network.alice-lab.unity-utils.physbone." + suffix + "." + target.GetInstanceID(), Title = title, Description = description,
            Severity = severity, Target = target, ModuleId = "physbone", FixAction = new SelectObjectAction(target)
        };
    }
}
