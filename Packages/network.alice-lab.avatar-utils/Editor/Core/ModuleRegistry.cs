using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using network.alicelab.unityutils.editor.api;

namespace network.alicelab.unityutils.editor
{
    public static class ModuleRegistry
    {
        private static readonly List<IAvatarToolModule> ModulesInternal = new List<IAvatarToolModule>();
        private static readonly List<string> LoadErrorsInternal = new List<string>();
        public static IReadOnlyList<IAvatarToolModule> Modules => ModulesInternal;
        public static IReadOnlyList<string> LoadErrors => LoadErrorsInternal;

        public static void Refresh()
        {
            ModulesInternal.Clear();
            LoadErrorsInternal.Clear();
            foreach (var module in UnityUtilsTypeDiscovery.CreateInstances<IAvatarToolModule>(message =>
            {
                LoadErrorsInternal.Add(message);
                Debug.LogWarning($"[AvatarTools] モジュールを読み込めませんでした: {message}");
            })) ModulesInternal.Add(module);
            ModulesInternal.Sort((left, right) => left.Order != right.Order ? left.Order.CompareTo(right.Order) : string.Compare(left.DisplayName, right.DisplayName, StringComparison.Ordinal));
        }

        static ModuleRegistry() => Refresh();
    }
}
