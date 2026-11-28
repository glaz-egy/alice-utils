using System;
using System.Collections.Generic;
using UnityEditor;

namespace network.alicelab.unityutils.editor.api
{
    public static class UnityUtilsTypeDiscovery
    {
        public static bool CanInstantiate(Type type) =>
            !type.IsAbstract && !type.ContainsGenericParameters && type.GetConstructor(Type.EmptyTypes) != null;

        public static IEnumerable<T> CreateInstances<T>(Action<string> onError, Func<Type, bool> filter = null)
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<T>())
            {
                if (!CanInstantiate(type) || (filter != null && !filter(type))) continue;
                T instance;
                try { instance = (T)Activator.CreateInstance(type); }
                catch (Exception exception) { onError(type.FullName + ": " + exception.Message); continue; }
                yield return instance;
            }
        }
    }
}
