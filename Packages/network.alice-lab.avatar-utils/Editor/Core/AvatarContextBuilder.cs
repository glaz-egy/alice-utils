using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    public static class AvatarContextBuilder
    {
        private const string AvatarDescriptorType = "VRC.SDK3.Avatars.Components.VRCAvatarDescriptor";

        public static IReadOnlyList<Component> FindDescriptors(GameObject selection)
        {
            if (selection == null) return new Component[0];
            var candidates = new List<Component>();
            for (var cursor = selection.transform; cursor != null; cursor = cursor.parent)
                candidates.AddRange(cursor.GetComponents<Component>().Where(IsDescriptor));
            candidates.AddRange(selection.GetComponentsInChildren<Component>(true).Where(IsDescriptor));
            return candidates.Distinct().ToArray();
        }

        public static AvatarContext Build(Component descriptor)
        {
            return descriptor == null ? null : new AvatarContext(descriptor.gameObject, descriptor);
        }

        internal static RuntimeAnimatorController[] CollectAnimatorControllers(GameObject root, Component descriptor)
        {
            var controllers = root.GetComponentsInChildren<Animator>(true).Select(animator => animator.runtimeAnimatorController).Where(controller => controller != null).ToList();
            if (descriptor != null)
            {
                var layers = new SerializedObject(descriptor).FindProperty("baseAnimationLayers");
                if (layers != null && layers.isArray)
                {
                    for (var index = 0; index < layers.arraySize; index++)
                    {
                        var controller = layers.GetArrayElementAtIndex(index).FindPropertyRelative("animatorController")?.objectReferenceValue as RuntimeAnimatorController;
                        if (controller != null) controllers.Add(controller);
                    }
                }
            }
            return controllers.Distinct().ToArray();
        }

        internal static Object GetObjectReference(Component component, string propertyName)
        {
            return component == null ? null : new SerializedObject(component).FindProperty(propertyName)?.objectReferenceValue;
        }

        private static bool IsDescriptor(Component component) => component != null && component.GetType().FullName == AvatarDescriptorType;
    }
}
