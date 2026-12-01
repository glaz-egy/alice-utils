using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.workspace
{
    internal sealed class EditorAppearanceLayer
    {
        private const BindingFlags HostMembers = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo ParentField = typeof(EditorWindow).GetField("m_Parent", HostMembers);
        private static readonly PropertyInfo ActiveWindow = ParentField?.FieldType.GetProperty("actualView", HostMembers);
        private static readonly FieldInfo OnGUIField = ParentField?.FieldType.GetField("m_OnGUI", HostMembers);

        private readonly EditorWindow window;
        private readonly UnityEngine.Object host;
        private readonly Delegate original;
        private readonly Delegate wrapper;
        private readonly Action drawNative;
        private readonly bool spanDesktop;
        private readonly bool picker;
        private readonly Texture2D image;
        private readonly float opacity;
        private readonly int scaleMode;
        private readonly Vector2 alignment;
        private readonly Vector2 offset;
        private StyleColor previousTextColor;
        private readonly WorkspaceThemePalette palette;
        private EditorThemeElements themeElements;
        private Rect lastCanvas;
        private Rect lastWindow;

        internal static bool IsSupported => ActiveWindow != null && OnGUIField != null;

        private EditorAppearanceLayer(EditorWindow window, UnityEngine.Object host, WorkspaceAppearanceSettings settings,
            WindowAppearanceSettings entry, WorkspaceThemePalette palette)
        {
            this.window = window;
            this.host = host;
            this.palette = palette;
            picker = IsPicker(window.GetType().FullName);
            spanDesktop = settings.wallpaperMode == WorkspaceWallpaperMode.Desktop;

            bool useCustomWallpaper = settings.wallpaperMode == WorkspaceWallpaperMode.PerWindow && entry?.UsesCustomWallpaper == true;
            var placement = useCustomWallpaper ? entry.placement
                : settings.wallpaperMode == WorkspaceWallpaperMode.SharedPerWindow && entry?.useSharedPlacement == true
                    ? entry.sharedPlacement : null;
            if (!picker) image = AppearanceFeature.GetWallpaper(useCustomWallpaper ? entry.wallpaper : settings.wallpaper);
            opacity = ImageOpacity(useCustomWallpaper ? entry.opacity : settings.opacity, useCustomWallpaper ? entry.darkness : settings.darkness);
            scaleMode = placement?.scaleMode ?? settings.scaleMode;
            alignment = placement?.alignment ?? settings.alignment;
            offset = placement?.offset ?? Vector2.zero;

            if (!picker && (!image || opacity <= 0) && !palette.HasEffect) return;
            original = (Delegate)OnGUIField.GetValue(host);
            if (original != null)
                foreach (var callback in original.GetInvocationList())
                    drawNative += (Action)callback.Method.CreateDelegate(typeof(Action), callback.Target);
            wrapper = new Action(OnGUI).Method.CreateDelegate(OnGUIField.FieldType, this);
        }

        internal static EditorAppearanceLayer Attach(EditorWindow window, WorkspaceAppearanceSettings settings, WorkspaceThemePalette palette)
        {
            var host = ParentField.GetValue(window) as UnityEngine.Object;
            if (!host || !ReferenceEquals(ActiveWindow.GetValue(host), window)) return null;
            var layer = new EditorAppearanceLayer(window, host, settings, settings.FindWindowAppearance(window.GetType().FullName), palette);
            if (layer.wrapper == null) return null;

            // HostView draws the tab background before this callback and the native controls after it.
            OnGUIField.SetValue(host, layer.wrapper);
            if (palette.Text.HasValue)
            {
                var style = window.rootVisualElement.style;
                layer.previousTextColor = style.color;
                style.color = palette.Text.Value;
            }
            layer.UpdateElements();
            window.Repaint();
            return layer;
        }

        internal bool IsAttached => window && host && ReferenceEquals(ParentField.GetValue(window), host)
            && ReferenceEquals(ActiveWindow.GetValue(host), window) && IsWrapperInstalled();

        private bool IsWrapperInstalled() => host && ReferenceEquals(OnGUIField.GetValue(host), wrapper);

        internal void Detach()
        {
            if (IsWrapperInstalled()) OnGUIField.SetValue(host, original);
            themeElements?.Dispose();
            if (!window) return;
            if (palette.Text.HasValue && window.rootVisualElement.style.color == new StyleColor(palette.Text.Value))
                window.rootVisualElement.style.color = previousTextColor;
            window.Repaint();
        }

        internal void UpdateElements()
        {
            if (!picker && !palette.Text.HasValue && !palette.Controls.HasColor) return;
            themeElements ??= new EditorThemeElements(window, palette);
            themeElements.Refresh();
        }

        internal void UpdateGeometry(Rect canvas)
        {
            if (!spanDesktop || !image || !window) return;
            var position = window.position;
            if (canvas == lastCanvas && position == lastWindow) return;
            lastCanvas = canvas;
            lastWindow = position;
            window.Repaint();
        }

        private void OnGUI()
        {
            if (Event.current.type == EventType.Repaint)
            {
                var rect = new Rect(Vector2.zero, window.rootVisualElement.worldBound.size);
                if (rect.width > 0 && rect.height > 0)
                {
                    if (picker) EditorGUI.DrawRect(rect, palette.PickerBackground(EditorGUIUtility.isProSkin));
                    else if (palette.Tint.a > 0) EditorGUI.DrawRect(rect, palette.Tint);
                    if (image && opacity > 0) DrawWallpaper(rect);
                }
                Action draw = !picker && (palette.Tint.a > 0 || (image && opacity > 0))
                    ? (Action)(() => NativePanelBackgrounds.Draw(window, drawNative))
                    : drawNative;
                if (picker || palette.Text.HasValue || palette.Controls.HasColor)
                    EditorThemeColors.Draw(palette, draw, window.GetType().FullName);
                else draw?.Invoke();
                return;
            }
            drawNative?.Invoke();
        }

        internal static bool IsPicker(string type) =>
            type == "UnityEditor.Experimental.GraphView.SearchWindow" ||
            type == "UnityEditor.IMGUI.Controls.AdvancedDropdownWindow" ||
            type == "UnityEditor.ObjectSelector";

        private void DrawWallpaper(Rect rect)
        {
            var viewport = spanDesktop ? new Rect(GUIUtility.GUIToScreenPoint(Vector2.zero), rect.size) : rect;
            var canvas = spanDesktop ? EditorGUIUtility.GetMainWindowPosition() : rect;
            canvas.position += offset;
            if (!SharedImageGeometry(canvas, viewport, new Vector2(image.width, image.height), scaleMode, alignment,
                    out var destination, out var uv)) return;

            var priorColor = GUI.color;
            try
            {
                GUI.color = new Color(1, 1, 1, opacity);
                GUI.DrawTextureWithTexCoords(destination, image, uv, true);
            }
            finally { GUI.color = priorColor; }
        }

        internal static float ImageOpacity(float opacity, float darkness) =>
            Mathf.Clamp01(opacity) * (1 - Mathf.Clamp01(darkness));

        internal static bool SharedImageGeometry(Rect canvas, Rect viewport, Vector2 imageSize, int mode, Vector2 alignment, out Rect destination, out Rect uv)
        {
            destination = default;
            uv = default;
            if (canvas.width <= 0 || canvas.height <= 0 || imageSize.x <= 0 || imageSize.y <= 0) return false;
            ImageGeometry(canvas, imageSize, mode, alignment, out var whole, out var wholeUv);
            float left = Mathf.Max(whole.xMin, viewport.xMin), right = Mathf.Min(whole.xMax, viewport.xMax);
            float top = Mathf.Max(whole.yMin, viewport.yMin), bottom = Mathf.Min(whole.yMax, viewport.yMax);
            if (right <= left || bottom <= top) return false;
            destination = new Rect(left - viewport.x, top - viewport.y, right - left, bottom - top);
            uv = new Rect(wholeUv.x + (left - whole.x) / whole.width * wholeUv.width,
                wholeUv.y + (whole.yMax - bottom) / whole.height * wholeUv.height,
                destination.width / whole.width * wholeUv.width, destination.height / whole.height * wholeUv.height);
            return true;
        }

        internal static void ImageGeometry(Rect bounds, Vector2 imageSize, int mode, Vector2 alignment, out Rect destination, out Rect uv)
        {
            alignment = new Vector2(Mathf.Clamp01(alignment.x), Mathf.Clamp01(alignment.y));
            destination = bounds;
            uv = new Rect(0, 0, 1, 1);
            if (mode == 2) return;
            float ratio = mode == 1 ? Mathf.Min(bounds.width / imageSize.x, bounds.height / imageSize.y)
                : Mathf.Max(bounds.width / imageSize.x, bounds.height / imageSize.y);
            var scaled = imageSize * ratio;
            if (mode == 1)
                destination = new Rect(bounds.x + (bounds.width - scaled.x) * alignment.x,
                    bounds.y + (bounds.height - scaled.y) * alignment.y, scaled.x, scaled.y);
            else
                uv = new Rect((scaled.x - bounds.width) / scaled.x * alignment.x,
                    (scaled.y - bounds.height) / scaled.y * (1 - alignment.y), bounds.width / scaled.x, bounds.height / scaled.y);
        }
    }

    internal static class NativePanelBackgrounds
    {
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Assembly EditorAssembly = typeof(EditorWindow).Assembly;
        private static readonly FieldInfo SceneHierarchy = EditorAssembly.GetType("UnityEditor.SceneHierarchyWindow")
            ?.GetField("m_SceneHierarchy", InstanceMembers);
        private static readonly FieldInfo HierarchyTree = SceneHierarchy?.FieldType.GetField("m_TreeView", InstanceMembers);
        private static readonly Type ProjectBrowser = EditorAssembly.GetType("UnityEditor.ProjectBrowser");
        private static readonly FieldInfo AssetTree = ProjectBrowser?.GetField("m_AssetTree", InstanceMembers);
        private static readonly FieldInfo FolderTree = ProjectBrowser?.GetField("m_FolderTree", InstanceMembers);
        private static readonly PropertyInfo TreeBackground = (HierarchyTree ?? AssetTree)?.FieldType.GetProperty("scrollViewStyle", InstanceMembers);
        private static readonly FieldInfo IconAreaBackground = EditorAssembly.GetType("UnityEditor.ObjectListArea+Styles")
            ?.GetField("iconAreaBg", StaticMembers);
        private static readonly FieldInfo ConsoleBackground = EditorAssembly.GetType("UnityEditor.ConsoleWindow+Constants")
            ?.GetField("Box", StaticMembers);

        internal static void Draw(EditorWindow window, Action draw)
        {
            // These built-in views paint their content backgrounds again inside OnGUI.
            switch (window.GetType().FullName)
            {
                case "UnityEditor.SceneHierarchyWindow":
                    var hierarchy = SceneHierarchy?.GetValue(window);
                    using (new TreeBackgroundScope(hierarchy == null ? null : HierarchyTree?.GetValue(hierarchy)))
                        draw?.Invoke();
                    break;
                case "UnityEditor.ProjectBrowser":
                    var icons = IconAreaBackground?.GetValue(null) as GUIStyle;
                    using (new TreeBackgroundScope(AssetTree?.GetValue(window)))
                    using (new TreeBackgroundScope(FolderTree?.GetValue(window)))
                        DrawWithoutBackground(icons, draw);
                    break;
                case "UnityEditor.ConsoleWindow":
                    DrawWithoutBackground(ConsoleBackground?.GetValue(null) as GUIStyle, draw);
                    break;
                default:
                    draw?.Invoke();
                    break;
            }
        }

        private static void DrawWithoutBackground(GUIStyle style, Action draw)
        {
            if (style == null)
            {
                draw?.Invoke();
                return;
            }

            var name = style.name;
            using (new StyleBackgroundScope(style.normal))
            using (new StyleBackgroundScope(style.hover))
            {
                // Unity can also resolve a background color from the style name.
                style.name = "";
                try { draw?.Invoke(); }
                finally { style.name = name; }
            }
        }

        private readonly struct TreeBackgroundScope : IDisposable
        {
            private readonly object tree;
            private readonly GUIStyle previous;

            internal TreeBackgroundScope(object tree)
            {
                this.tree = TreeBackground?.CanWrite == true && TreeBackground.DeclaringType.IsInstanceOfType(tree) ? tree : null;
                previous = null;
                if (this.tree == null) return;
                previous = (GUIStyle)TreeBackground.GetValue(tree);
                TreeBackground.SetValue(tree, GUIStyle.none);
            }

            public void Dispose()
            {
                if (tree != null) TreeBackground.SetValue(tree, previous);
            }
        }

        private readonly struct StyleBackgroundScope : IDisposable
        {
            private readonly GUIStyleState state;
            private readonly Texture2D background;
            private readonly Texture2D[] scaledBackgrounds;

            internal StyleBackgroundScope(GUIStyleState state)
            {
                this.state = state;
                background = state?.background;
                scaledBackgrounds = state?.scaledBackgrounds ?? Array.Empty<Texture2D>();
                if (state == null) return;
                state.background = null;
                state.scaledBackgrounds = Array.Empty<Texture2D>();
            }

            public void Dispose()
            {
                if (state == null) return;
                state.background = background;
                state.scaledBackgrounds = scaledBackgrounds;
            }
        }
    }

    internal static class EditorAppearanceLayers
    {
        private static readonly Dictionary<EditorWindow, EditorAppearanceLayer> Layers = new Dictionary<EditorWindow, EditorAppearanceLayer>();
        private static readonly List<EditorWindow> DetachedWindows = new List<EditorWindow>();
        private static bool active;
        private static bool hasAppearance;
        private static WorkspaceThemePalette palette;
        private static double nextScan;

        internal static void Start()
        {
            Stop();
            active = true;
            EditorApplication.update += FollowWindows;
            Refresh();
        }

        internal static void Stop()
        {
            active = false;
            EditorApplication.update -= FollowWindows;
            Clear();
        }

        internal static void Refresh()
        {
            Clear();
            var settings = WorkspaceSettings.Appearance;
            palette = WorkspaceThemePalette.Resolve(settings);
            hasAppearance = palette.HasEffect || !string.IsNullOrEmpty(settings.wallpaper)
                || (settings.wallpaperMode == WorkspaceWallpaperMode.PerWindow
                    && settings.windowAppearances?.Exists(entry => entry?.UsesCustomWallpaper == true &&
                        !string.IsNullOrEmpty(entry.wallpaper)) == true);
            if (CanAttach) ScanWindows();
        }

        private static void Clear()
        {
            foreach (var layer in Layers.Values) layer.Detach();
            Layers.Clear();
            EditorThemeColors.Clear();
            EditorThemeToolbars.Clear();
        }

        private static bool CanAttach => active && hasAppearance && EditorAppearanceLayer.IsSupported
            && WorkspaceSettings.Appearance.appearanceScope == WorkspaceAppearanceScope.EditorWindows;

        private static void FollowWindows()
        {
            if (!CanAttach) return;
            if (EditorApplication.timeSinceStartup >= nextScan) ScanWindows();
            if (WorkspaceSettings.Appearance.wallpaperMode != WorkspaceWallpaperMode.Desktop || Layers.Count == 0) return;

            var canvas = EditorGUIUtility.GetMainWindowPosition();
            foreach (var layer in Layers.Values) layer.UpdateGeometry(canvas);
        }

        private static void ScanWindows()
        {
            nextScan = EditorApplication.timeSinceStartup + .25;
            foreach (var pair in Layers)
                if (!pair.Value.IsAttached) DetachedWindows.Add(pair.Key);
                else pair.Value.UpdateElements();
            foreach (var window in DetachedWindows)
            {
                Layers[window].Detach();
                Layers.Remove(window);
            }
            DetachedWindows.Clear();

            var settings = WorkspaceSettings.Appearance;
            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            EditorThemeToolbars.Refresh(windows, palette.Controls);
            foreach (var window in windows)
            {
                if (!window || ExcludedWindowType(window.GetType()) || Layers.ContainsKey(window)) continue;
                var layer = EditorAppearanceLayer.Attach(window, settings, palette);
                if (layer != null) Layers.Add(window, layer);
            }
        }

        internal static bool ExcludedWindowType(Type type)
        {
            if (typeof(WorkspaceWindow).IsAssignableFrom(type) || typeof(SceneView).IsAssignableFrom(type)) return true;
            for (var current = type; current != null && current != typeof(EditorWindow); current = current.BaseType)
                if (current.FullName == "UnityEditor.GameView" || current.FullName == "UnityEditor.PlayModeView"
                    || current.FullName == "network.alicelab.unityutils.editor.window.UnityUtilsWindow") return true;
            return false;
        }
    }
}
