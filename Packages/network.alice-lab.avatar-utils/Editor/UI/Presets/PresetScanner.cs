using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class PresetScanner
    {
        private const double CacheDurationSeconds = 2.0;

        private static List<TextureCompressorPreset> _cache;
        private static double _cachedAt = double.MinValue;

        public static IReadOnlyList<TextureCompressorPreset> ScanMenuEligible()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_cache != null && now - _cachedAt < CacheDurationSeconds)
            {
                return _cache;
            }

            var guids = AssetDatabase.FindAssets("t:TextureCompressorPreset");
            var presets = guids
                .Select(g => AssetDatabase.LoadAssetAtPath<TextureCompressorPreset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(p => p != null && !string.IsNullOrEmpty(p.MenuPath))
                .OrderBy(p => p.MenuOrder)
                .ThenBy(p => p.MenuPath)
                .ToList();

            _cache = presets;
            _cachedAt = now;
            return presets;
        }

        public static GenericMenu BuildAssignMenu(Action<TextureCompressorPreset> onSelected)
        {
            var menu = new GenericMenu();
            var presets = ScanMenuEligible();

            if (presets.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("(プリセットが見つかりません)"));
                return menu;
            }

            foreach (var preset in presets)
            {
                var level = PresetRestrictionResolver.Classify(preset);
                string suffix = level switch
                {
                    PresetRestrictionLevel.BuiltIn => " (Built-in)",
                    PresetRestrictionLevel.FromPackage => " (Package)",
                    _ => "",
                };

                menu.AddItem(new GUIContent(preset.MenuPath + suffix), false, () => onSelected(preset));
            }

            return menu;
        }
    }
}
