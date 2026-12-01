using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    public sealed class AppearanceFeature : IWorkspaceFeature
    {
        private sealed class WallpaperAsset
        {
            internal Texture2D Texture;
            internal string Diagnostic;
        }

        private static readonly Dictionary<string, WallpaperAsset> Wallpapers = new Dictionary<string, WallpaperAsset>(StringComparer.Ordinal);
        private static readonly string[] WallpaperModes =
        {
            WorkspaceText.Get("appearanceDesktop"),
            WorkspaceText.Get("appearanceSharedPerWindow"),
            WorkspaceText.Get("appearancePerWindow")
        };
        private static readonly string[] ThemeNames = { "Default", "Dark", "Blue", "Custom" };
        private static readonly string[] ScaleNames = { "Cover", "Contain", "Stretch" };
        private string selectedWindowType;

        internal const string FeatureId = "appearance";
        public string Id => FeatureId;
        public string DisplayName => WorkspaceText.Get("appearance");
        public static string Diagnostic => FindWallpaper(WorkspaceSettings.Appearance.wallpaper)?.Diagnostic;

        public void Start()
        {
            Stop();
            WorkspaceSettings.Changed += SettingsChanged;
            ReloadWallpapers();
            EditorAppearanceLayers.Start();
        }

        public void Stop()
        {
            EditorAppearanceLayers.Stop();
            WorkspaceSettings.Changed -= SettingsChanged;
            foreach (var asset in Wallpapers.Values)
                if (asset.Texture) UnityEngine.Object.DestroyImmediate(asset.Texture);
            Wallpapers.Clear();
        }

        internal static Texture2D GetWallpaper(string path) => FindWallpaper(path)?.Texture;

        private static WallpaperAsset FindWallpaper(string path) =>
            !string.IsNullOrEmpty(path) && Wallpapers.TryGetValue(path, out var asset) ? asset : null;

        private static void SettingsChanged()
        {
            ReloadWallpapers();
            EditorAppearanceLayers.Refresh();
        }

        private static void ReloadWallpapers()
        {
            var settings = WorkspaceSettings.Appearance;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(settings.wallpaper)) paths.Add(settings.wallpaper);
            if (settings.wallpaperMode == WorkspaceWallpaperMode.PerWindow && settings.windowAppearances != null)
                foreach (var entry in settings.windowAppearances)
                    if (entry?.UsesCustomWallpaper == true && !string.IsNullOrEmpty(entry.wallpaper))
                        paths.Add(entry.wallpaper);

            foreach (var path in Wallpapers.Keys.Where(path => !paths.Contains(path)).ToArray())
            {
                if (Wallpapers[path].Texture) UnityEngine.Object.DestroyImmediate(Wallpapers[path].Texture);
                Wallpapers.Remove(path);
            }
            foreach (var path in paths)
                if (!Wallpapers.ContainsKey(path)) Wallpapers.Add(path, ReadWallpaper(path));
        }

        private static WallpaperAsset ReadWallpaper(string path)
        {
            var asset = new WallpaperAsset();
            Texture2D texture = null;
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists) throw new FileNotFoundException(WorkspaceText.Get("ja_7203786204ae"));
                if (file.Length > 16 * 1024 * 1024) throw new InvalidDataException(WorkspaceText.Get("ja_6d4afeb20b61"));
                texture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), true) || texture.width > 8192 || texture.height > 8192)
                    throw new InvalidDataException(WorkspaceText.Get("ja_26e6f21f8f04"));
                asset.Texture = texture;
            }
            catch (Exception e)
            {
                if (texture) UnityEngine.Object.DestroyImmediate(texture);
                asset.Diagnostic = e.Message;
            }
            return asset;
        }

        public void DrawSettings()
        {
            if (WorkspaceSettings.AppearanceDiagnostic != null)
            {
                EditorGUILayout.HelpBox(WorkspaceSettings.AppearanceDiagnostic, MessageType.Error);
                return;
            }
            if (WorkspaceSettings.AppearanceSaveError != null)
                EditorGUILayout.HelpBox(WorkspaceSettings.AppearanceSaveError, MessageType.Error);
            var settings = WorkspaceSettings.Appearance;
            EditorGUI.BeginChangeCheck();
            bool apply = EditorGUILayout.Toggle(WorkspaceText.Get("appearanceApplyStandard"),
                settings.appearanceScope == WorkspaceAppearanceScope.EditorWindows);
            settings.appearanceScope = apply ? WorkspaceAppearanceScope.EditorWindows : WorkspaceAppearanceScope.Disabled;
            GUILayout.Space(8);
            DrawColors(settings);
            GUILayout.Space(8);
            var modeLabel = new GUIContent(WorkspaceText.Get("appearanceWallpaperMode"), WorkspaceText.Get("appearanceScopeHelp"));
            settings.wallpaperMode = (WorkspaceWallpaperMode)EditorGUILayout.Popup(modeLabel,
                Mathf.Clamp((int)settings.wallpaperMode, 0, WallpaperModes.Length - 1), WallpaperModes);

            if (settings.wallpaperMode != WorkspaceWallpaperMode.Desktop)
                DrawWindowPicker(settings);

            GUILayout.Space(8);
            if (settings.wallpaperMode == WorkspaceWallpaperMode.Desktop || string.IsNullOrEmpty(selectedWindowType))
                DrawCommonSettings(settings);
            else
                DrawWindowSettings(settings);

            GUILayout.Space(8);
            if (GUILayout.Button(WorkspaceText.Get("ja_607b035adb9b")))
                ResetTheme(settings);
            if (EditorGUI.EndChangeCheck()) ApplyAppearanceChanges();
            if (!EditorAppearanceLayer.IsSupported)
                EditorGUILayout.HelpBox(WorkspaceText.Get("appearanceUnsupported"), MessageType.Warning);
        }

        private void DrawWindowPicker(WorkspaceAppearanceSettings settings)
        {
            var windows = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "UnityEditor.SceneHierarchyWindow", "Hierarchy" },
                { "UnityEditor.InspectorWindow", "Inspector" },
                { "UnityEditor.ProjectBrowser", "Project" },
                { "UnityEditor.ConsoleWindow", "Console" }
            };
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (!window) continue;
                var type = window.GetType();
                if (EditorAppearanceLayers.ExcludedWindowType(type) || EditorAppearanceLayer.IsPicker(type.FullName)
                    || windows.ContainsKey(type.FullName)) continue;
                var title = window.titleContent?.text;
                windows[type.FullName] = string.IsNullOrEmpty(title) ? ObjectNames.NicifyVariableName(type.Name) : title;
            }
            if (settings.windowAppearances != null)
                foreach (var entry in settings.windowAppearances)
                    if (!string.IsNullOrEmpty(entry?.windowType) && !windows.ContainsKey(entry.windowType))
                        windows[entry.windowType] = ObjectNames.NicifyVariableName(entry.windowType.Split('.').Last());

            var choices = windows.OrderBy(pair => pair.Value, StringComparer.CurrentCulture).ThenBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
            int selectedIndex = Array.FindIndex(choices, pair => pair.Key == selectedWindowType) + 1;
            var labels = new[] { WorkspaceText.Get("appearanceCommonSettings") }
                .Concat(choices.Select(pair => pair.Value)).ToArray();
            bool wasChanged = GUI.changed;
            int index = EditorGUILayout.Popup(WorkspaceText.Get("appearanceWindowType"), selectedIndex, labels);
            GUI.changed = wasChanged;
            selectedWindowType = index > 0 ? choices[index - 1].Key : null;
        }

        private static void DrawCommonSettings(WorkspaceAppearanceSettings settings)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawWallpaper(ref settings.wallpaper, ref settings.opacity, ref settings.darkness);
                DrawPlacement(ref settings.scaleMode, ref settings.alignment);
            }
        }

        private void DrawWindowSettings(WorkspaceAppearanceSettings settings)
        {
            var entry = settings.FindWindowAppearance(selectedWindowType);
            if (settings.wallpaperMode == WorkspaceWallpaperMode.SharedPerWindow)
            {
                bool customize = EditorGUILayout.Toggle(WorkspaceText.Get("appearanceCustomPosition"), entry?.useSharedPlacement == true);
                if (customize)
                {
                    entry ??= AddWindowSettings(settings, selectedWindowType);
                    entry.sharedPlacement ??= DefaultPlacement(settings);
                    entry.useSharedPlacement = true;
                    DrawPlacement(ref entry.sharedPlacement.scaleMode, ref entry.sharedPlacement.alignment);
                    entry.sharedPlacement.offset = EditorGUILayout.Vector2Field(WorkspaceText.Get("appearanceOffset"), entry.sharedPlacement.offset);
                }
                else if (entry != null) entry.useSharedPlacement = false;
                return;
            }

            bool useCustomWallpaper = EditorGUILayout.Toggle(WorkspaceText.Get("appearanceCustomWallpaper"), entry?.UsesCustomWallpaper == true);
            if (useCustomWallpaper)
            {
                entry ??= AddWindowSettings(settings, selectedWindowType);
                entry.UsesCustomWallpaper = true;
                entry.placement ??= DefaultPlacement(settings);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    DrawWallpaper(ref entry.wallpaper, ref entry.opacity, ref entry.darkness, selectedWindowType);
                    DrawPlacement(ref entry.placement.scaleMode, ref entry.placement.alignment);
                    entry.placement.offset = EditorGUILayout.Vector2Field(WorkspaceText.Get("appearanceOffset"), entry.placement.offset);
                }
            }
            else if (entry != null) entry.UsesCustomWallpaper = false;
        }

        private static WindowAppearanceSettings AddWindowSettings(WorkspaceAppearanceSettings settings, string windowType)
        {
            var entry = new WindowAppearanceSettings
            {
                windowType = windowType,
                sharedPlacement = DefaultPlacement(settings),
                wallpaper = settings.wallpaper,
                opacity = settings.opacity,
                darkness = settings.darkness,
                placement = DefaultPlacement(settings)
            };
            settings.windowAppearances ??= new List<WindowAppearanceSettings>();
            settings.windowAppearances.Add(entry);
            return entry;
        }

        private static WindowWallpaperPlacement DefaultPlacement(WorkspaceAppearanceSettings settings) =>
            new WindowWallpaperPlacement { scaleMode = settings.scaleMode, alignment = settings.alignment };

        private static void DrawColors(WorkspaceAppearanceSettings settings)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(WorkspaceText.Get("appearanceColors"), EditorStyles.boldLabel);
                settings.theme = EditorGUILayout.Popup(WorkspaceText.Get("ja_f2fb498d7f14"),
                    Mathf.Clamp(settings.theme, 0, ThemeNames.Length - 1), ThemeNames);
                var palette = WorkspaceThemePalette.Resolve(settings);
                var colors = palette.Controls;
                var nativeBackground = EditorGUIUtility.isProSkin ? new Color(.22f, .22f, .22f) : new Color(.78f, .78f, .78f);
                var nativeText = EditorStyles.label.normal.textColor;

                EditorGUI.BeginChangeCheck();
                Color background = palette.Tint.a > 0 ? palette.Tint : nativeBackground;
                Color tint = EditorGUILayout.ColorField(new GUIContent(WorkspaceText.Get("ja_3fb0f9004654")), background, true, false, false);
                tint.a = EditorGUILayout.Slider(WorkspaceText.Get("editorOverlayOpacity"), palette.Tint.a, 0, 1);
                if (tint.a == 0 && (tint.r != background.r || tint.g != background.g || tint.b != background.b))
                    tint.a = .15f;
                Color displayedText = palette.Text ?? nativeText;
                Color text = EditorGUILayout.ColorField(new GUIContent(WorkspaceText.Get("appearanceTextColor")), displayedText, true, false, false);
                GUILayout.Space(8);
                EditorGUILayout.LabelField(WorkspaceText.Get("appearanceControlColors"), EditorStyles.boldLabel);
                var edited = new WorkspaceControlColors
                {
                    inspectorHeader = ControlColor("appearanceInspectorHeaderColor", colors.inspectorHeader, GUI.skin.FindStyle("IN BigTitle"), nativeBackground),
                    componentHeader = ControlColor("appearanceComponentHeaderColor", colors.componentHeader, GUI.skin.FindStyle("IN Title"), nativeBackground),
                    buttons = ControlColor("appearanceButtonColor", colors.buttons, EditorStyles.miniButton, nativeBackground),
                    fields = ControlColor("appearanceInputColor", colors.fields, EditorStyles.textField, nativeBackground),
                    dropdowns = ControlColor("appearanceDropdownColor", colors.dropdowns,
                        colors.fields.a > 0 ? null : EditorStyles.popup, colors.fields.a > 0 ? colors.fields : nativeBackground,
                        "appearanceDropdownColorHelp"),
                    tabs = ControlColor("appearanceTabColor", colors.tabs, GUI.skin.FindStyle("dragtab"), nativeBackground),
                    selectedTab = ControlColor("appearanceSelectedTabColor", colors.selectedTab, null,
                        EditorThemeColors.SelectedTabColor(colors.tabs, Color.clear, nativeBackground), "appearanceSelectedTabColorHelp"),
                    projectToolbar = ControlColor("appearanceProjectToolbarColor", colors.projectToolbar, EditorStyles.toolbar, nativeBackground,
                        "appearanceEditorToolbarHelp"),
                    editorRows = ControlColor("appearanceEditorRowsColor", colors.editorRows, null,
                        colors.projectToolbar.a > 0 ? colors.projectToolbar : nativeBackground, "appearanceEditorRowsHelp"),
                    sdkBuildPanel = ControlColor("appearanceSdkBuildPanelColor", colors.sdkBuildPanel, null,
                        EditorGUIUtility.isProSkin ? new Color32(56, 56, 56, 255) : new Color32(194, 194, 194, 255)),
                    sdkIssueCard = ControlColor("appearanceSdkIssueCardColor", colors.sdkIssueCard, null, nativeBackground)
                };
                if (EditorGUI.EndChangeCheck())
                    new WorkspaceThemePalette(tint, edited, text == displayedText ? palette.Text : text).SaveAsCustom(settings);
            }
        }

        private static Color ControlColor(string key, Color color, GUIStyle nativeStyle, Color fallback,
            string help = "appearanceControlColorHelp")
        {
            var shown = color.a > 0 ? color : EditorThemeColors.NativeSwatch(nativeStyle, fallback);
            var edited = EditorGUILayout.ColorField(new GUIContent(WorkspaceText.Get(key), WorkspaceText.Get(help)), shown, true, true, false);
            return edited == shown ? color : edited;
        }

        private static void DrawWallpaper(ref string path, ref float opacity, ref float darkness, string windowType = null)
        {
            EditorGUILayout.LabelField(WorkspaceText.Get("ja_2d17b0fde9e9"), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(string.IsNullOrEmpty(path) ? WorkspaceText.Get("ja_9c6f06096b6d") : Path.GetFileName(path),
                EditorStyles.wordWrappedLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(WorkspaceText.Get("ja_f9d2dd712cf9")))
                {
                    string folder = string.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path);
                    EditorApplication.delayCall += () => SelectWallpaper(windowType, folder);
                }
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(path)))
                    if (GUILayout.Button(WorkspaceText.Get("appearanceClearImage"), GUILayout.Width(90)))
                    {
                        path = "";
                        GUI.changed = true;
                    }
            }
            opacity = EditorGUILayout.Slider(WorkspaceText.Get("ja_9fe888383025"), opacity, 0, 1);
            darkness = EditorGUILayout.Slider(WorkspaceText.Get("ja_518f4cce511e"), darkness, 0, .9f);
            var asset = FindWallpaper(path);
            if (asset?.Diagnostic != null) EditorGUILayout.HelpBox(asset.Diagnostic, MessageType.Warning);
            if (asset?.Texture && EditorAppearanceLayer.ImageOpacity(opacity, darkness) < .05f)
                EditorGUILayout.HelpBox(WorkspaceText.Get("faintWallpaper"), MessageType.Info);
        }

        private static void SelectWallpaper(string windowType, string folder)
        {
            string picked = EditorUtility.OpenFilePanel(WorkspaceText.Get("ja_2d17b0fde9e9"), folder, "png,jpg,jpeg");
            if (string.IsNullOrEmpty(picked) || WorkspaceSettings.AppearanceDiagnostic != null) return;

            // The native picker can restore focus and reload the saved settings before returning.
            ApplyWallpaper(windowType, picked);
            ApplyAppearanceChanges();
            foreach (var window in Resources.FindObjectsOfTypeAll<WorkspaceWindow>()) window.Repaint();
        }

        private static void ApplyAppearanceChanges()
        {
            WorkspaceSettings.ScheduleAppearanceSave();
            if (WorkspaceRegistry.IsRunning(FeatureId)) SettingsChanged();
        }

        internal static void ApplyWallpaper(string windowType, string picked)
        {
            var settings = WorkspaceSettings.Appearance;
            if (windowType == null)
                settings.wallpaper = picked;
            else
            {
                var entry = settings.FindWindowAppearance(windowType) ?? AddWindowSettings(settings, windowType);
                entry.UsesCustomWallpaper = true;
                entry.wallpaper = picked;
            }

            if (Wallpapers.TryGetValue(picked, out var previous))
            {
                if (previous.Texture) UnityEngine.Object.DestroyImmediate(previous.Texture);
                Wallpapers.Remove(picked);
            }
        }

        private static void DrawPlacement(ref int scaleMode, ref Vector2 alignment)
        {
            scaleMode = EditorGUILayout.Popup(WorkspaceText.Get("ja_eec055952380"), scaleMode, ScaleNames);
            using (new EditorGUI.DisabledScope(scaleMode == 2))
            {
                alignment.x = EditorGUILayout.Slider(WorkspaceText.Get("appearanceHorizontalAlignment"), alignment.x, 0, 1);
                alignment.y = EditorGUILayout.Slider(WorkspaceText.Get("appearanceVerticalAlignment"), alignment.y, 0, 1);
            }
        }

        private static void ResetTheme(WorkspaceAppearanceSettings settings)
        {
            var defaults = new WorkspaceAppearanceSettings();
            settings.wallpaperMode = defaults.wallpaperMode;
            settings.wallpaper = defaults.wallpaper;
            settings.opacity = defaults.opacity;
            settings.darkness = defaults.darkness;
            settings.scaleMode = defaults.scaleMode;
            settings.alignment = defaults.alignment;
            settings.theme = defaults.theme;
            settings.accent = defaults.accent;
            settings.editorOverlayOpacity = defaults.editorOverlayOpacity;
            settings.themePaletteVersion = WorkspaceThemePalette.CurrentVersion;
            settings.controlColors = defaults.controlColors;
            settings.useCustomTextColor = defaults.useCustomTextColor;
            settings.textColor = defaults.textColor;
            settings.windowAppearances = defaults.windowAppearances;
            GUI.changed = true;
        }
    }
}
