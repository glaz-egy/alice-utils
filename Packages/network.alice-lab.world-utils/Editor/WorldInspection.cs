using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("network.alice-lab.world-utils.worlds.editor")]
[assembly: InternalsVisibleTo("network.alice-lab.world-utils.editor.tests")]

namespace network.alicelab.worldutils.editor
{
    internal sealed class InspectionFinding
    {
        internal readonly GameObject Target;
        internal readonly string Path;
        internal readonly string Detail;

        internal InspectionFinding(GameObject target, string detail)
        {
            Target = target;
            var names = new Stack<string>();
            for (var node = target.transform; node != null; node = node.parent)
                names.Push(node.name);
            Path = string.Join("/", names);
            Detail = detail;
        }

        internal bool SelectInScene(Scene scene)
        {
            if (!Target || Target.scene != scene || scene != SceneManager.GetActiveScene())
                return false;

            Selection.activeGameObject = Target;
            EditorGUIUtility.PingObject(Target);
            var view = SceneView.lastActiveSceneView;
            if (!view && !Application.isBatchMode) view = EditorWindow.GetWindow<SceneView>();
            if (view) view.FrameSelected();
            return true;
        }
    }

    internal static class WorldInspection
    {
        // The SDK-specific assembly registers this check when Worlds is installed.
        internal static Action<Scene, float, int, List<InspectionFinding>> CheckSpawns;

        internal static List<InspectionFinding> Scan(Scene scene, float distance, int layers)
        {
            var findings = new List<InspectionFinding>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var node in root.GetComponentsInChildren<Transform>(true))
                {
                    var target = node.gameObject;
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(target);
                    if (missing > 0)
                        findings.Add(new InspectionFinding(target, $"Missing Script（{missing} 件）"));

                    foreach (var component in target.GetComponents<Component>())
                        if (component)
                            CheckReferences(component, findings);
                }
            }
            CheckSpawns?.Invoke(scene, distance, layers, findings);
            return findings;
        }

        private static void CheckReferences(Component component, List<InspectionFinding> findings)
        {
            using var serialized = new SerializedObject(component);
            using var property = serialized.GetIterator();
            HashSet<long> managedReferences = null;
            bool descend = true;
            while (property.Next(descend))
            {
                // Only containers can hold nested references. In particular, do not expand strings.
                descend = property.propertyType == SerializedPropertyType.Generic;
                if (property.propertyType == SerializedPropertyType.ManagedReference)
                {
                    managedReferences ??= new HashSet<long>();
                    descend = managedReferences.Add(property.managedReferenceId);
                }
                if (property.propertyType == SerializedPropertyType.ObjectReference &&
                    property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                {
                    findings.Add(new InspectionFinding(component.gameObject,
                        $"参照切れ　{component.GetType().Name} / {property.propertyPath}"));
                }
            }
        }
    }
}
