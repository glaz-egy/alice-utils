using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace network.alicelab.unityutils.editor.extensions
{
    /// <summary>Legacy v0.x discovery API. New extensions must use IAvatarToolModule.</summary>
    [Obsolete("Use ModuleRegistry.")]
    public static class UnityUtilsExtensionRegistry
    {
        public static IReadOnlyList<IUnityUtilsExtension> Discover()
        {
            return TypeCache.GetTypesDerivedFrom<IUnityUtilsExtension>()
                .Where(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
                .Select(type =>
                {
                    try { return (IUnityUtilsExtension)Activator.CreateInstance(type); }
                    catch { return null; }
                })
                .Where(extension => extension != null)
                .ToArray();
        }
    }
}
