using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;

namespace network.alicelab.unityutils.editor.analyzers
{
    public sealed class MissingReferenceAnalyzer : IAvatarAnalyzer
    {
        public string Id => "network.alice-lab.unity-utils.missing-references";
        public IEnumerable<AvatarIssue> Analyze(AvatarContext context)
        {
            foreach (var transform in context.AvatarRoot.GetComponentsInChildren<Transform>(true))
            {
                var path = AnimationUtility.CalculateTransformPath(transform, context.AvatarRoot.transform);
                path = path.Length == 0 ? context.AvatarRoot.name : context.AvatarRoot.name + "/" + path;
                var components = transform.GetComponents<Component>();
                for (int slot = 0; slot < components.Length; slot++)
                {
                    var component = components[slot];
                    if (component == null)
                    {
                        yield return Issue("missing-script." + slot, "Missing Script", $"{path} のComponents[{slot}] のScriptが見つかりません。", transform.gameObject);
                        continue;
                    }
                    using var serialized = new SerializedObject(component);
                    using var property = serialized.GetIterator();
                    var enterChildren = true;
                    HashSet<long> managedReferences = null;
                    while (property.NextVisible(enterChildren))
                    {
                        enterChildren = property.propertyType == SerializedPropertyType.Generic;
                        if (property.propertyType == SerializedPropertyType.ManagedReference)
                        {
                            managedReferences ??= new HashSet<long>();
                            enterChildren = managedReferences.Add(property.managedReferenceId);
                        }
                        if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue != null) continue;
                        var field = property.propertyPath;
                        bool missing = property.objectReferenceInstanceIDValue != 0;
                        bool materialSlot = component is Renderer && field.StartsWith("m_Materials.Array.data[", System.StringComparison.Ordinal);
                        if (!missing && !materialSlot) continue;
                        if (PhysBoneAnalyzer.IsListElement(field) && context.PhysBones.Contains(component)) continue;
                        yield return Issue((missing ? "missing-reference." : "missing-material.") + field,
                            missing ? "Missing Reference" : "Missing Material",
                            $"{path} / {component.GetType().Name}（Components[{slot}]） / {field} が{(missing ? "参照切れ" : "未設定")}です。", component);
                    }
                }
            }
        }

        private static AvatarIssue Issue(string suffix, string title, string description, Object target) => new AvatarIssue
        {
            Id = "network.alice-lab.unity-utils.missing." + suffix + "." + target.GetInstanceID(), Title = title, Description = description,
            Severity = IssueSeverity.Error, Target = target, ModuleId = "diagnostics", FixAction = new SelectObjectAction(target)
        };
    }
}
