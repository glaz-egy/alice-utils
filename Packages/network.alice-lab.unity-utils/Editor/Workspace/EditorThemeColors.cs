using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace network.alicelab.unityutils.workspace
{
    internal static class EditorThemeColors
    {
        private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Assembly EditorAssembly = typeof(EditorWindow).Assembly;
        private static readonly Dictionary<(Texture2D source, Color32 color), Texture2D> Backgrounds =
            new Dictionary<(Texture2D, Color32), Texture2D>();
        private static readonly Dictionary<(string type, string field), FieldInfo> StyleFields =
            new Dictionary<(string, string), FieldInfo>();
        private static readonly Dictionary<Texture2D, Color> Swatches = new Dictionary<Texture2D, Color>();
        private static StyleScope dockStyles;
        private static bool drawing;

        internal static void Draw(WorkspaceThemePalette palette, Action draw, string windowType = null)
        {
            if (drawing || Event.current.type != EventType.Repaint)
            {
                draw?.Invoke();
                return;
            }

            drawing = true;
            try
            {
                DrawStyled(palette, draw, windowType);
            }
            finally { drawing = false; }
        }

        private static void DrawStyled(WorkspaceThemePalette palette, Action draw, string windowType)
        {
            using (var styles = new StyleScope(useNativeColors: true))
            {
                var colors = palette.Controls;
                Color? text = palette.Text;
                if (colors?.HasColor == true)
                {
                    styles.Apply(colors.inspectorHeader, null, true, Skin("IN BigTitle"), Skin("IN BigTitle Post"),
                        NativeStyle("UnityEditor.Editor+BaseStyles", "inspectorBig"));
                    styles.Apply(colors.componentHeader, null, true, Skin("IN Title"));
                    var section = colors.componentHeader.a > 0 ? colors.componentHeader : colors.projectToolbar;
                    styles.ApplyInteractive(section, text, true, EditorStyles.foldoutHeader, Skin("RL Header"), Skin("RL Empty Header"));
                    styles.Apply(colors.ListSurfaces, null, true, Skin("RL Background"), Skin("RL Footer"));
                    styles.ApplyInteractive(colors.buttons, text, false, GUI.skin.button, EditorStyles.miniButton, EditorStyles.miniButtonLeft,
                        EditorStyles.miniButtonMid, EditorStyles.miniButtonRight, EditorStyles.toolbarButton);
                    styles.ApplyInteractive(colors.buttons, text, true, Skin("RL FooterButton"));
                    styles.ApplyInteractive(colors.buttons, null, false, GUI.skin.horizontalScrollbarThumb, GUI.skin.verticalScrollbarThumb);
                    var dropdown = colors.DropdownColor;
                    var toolbarDropdown = colors.dropdowns.a > 0 ? colors.dropdowns : colors.buttons;
                    if (windowType == "UnityEditor.ConsoleWindow" || windowType == "UnityEditor.SceneHierarchyWindow")
                        styles.ApplyInteractive(toolbarDropdown, text, true, EditorStyles.toolbarDropDown, Skin("ToolbarDropDownToggle"));
                    styles.ApplyInteractive(dropdown.a > 0 ? dropdown : colors.buttons, text, false, Skin("DropDownButton"));
                    styles.ApplyInteractive(dropdown, text, false, EditorStyles.popup,
                        NativeStyle("UnityEditor.GameObjectInspector+Styles", "tagPopup"),
                        NativeStyle("UnityEditor.GameObjectInspector+Styles", "layerPopup"));
                    styles.ApplyInteractive(colors.fields, text, false, GUI.skin.textField, GUI.skin.textArea, EditorStyles.textField,
                        EditorStyles.numberField, EditorStyles.objectField);
                    ApplyWindowSurfaces(styles, colors, windowType);
                }
                if (EditorAppearanceLayer.IsPicker(windowType)) ApplyPickerSurfaces(styles, palette, windowType);
                if (text.HasValue)
                {
                    styles.Apply(Color.clear, text, false, GUI.skin.label, GUI.skin.button, GUI.skin.textField, GUI.skin.textArea,
                        EditorStyles.label, EditorStyles.boldLabel, EditorStyles.largeLabel, EditorStyles.miniLabel,
                        EditorStyles.wordWrappedLabel, EditorStyles.textField, EditorStyles.numberField, EditorStyles.popup,
                        EditorStyles.objectField, EditorStyles.toggle, EditorStyles.foldout, EditorStyles.toolbarButton,
                        EditorStyles.miniButton, EditorStyles.miniButtonLeft, EditorStyles.miniButtonMid,
                        EditorStyles.miniButtonRight, Skin("IN TitleText"), Skin("TV Line"), Skin("TV LineBold"));
                    styles.Apply(Color.clear, text, false,
                        NativeStyle("UnityEditor.ObjectListArea+Styles", "resultsLabel"),
                        NativeStyle("UnityEditor.ObjectListArea+Styles", "resultsGridLabel"));
                    foreach (string field in ConsoleTextFields)
                        styles.Apply(Color.clear, text, false, NativeStyle("UnityEditor.ConsoleWindow+Constants", field));
                }
                ApplyDock(colors, text);
                draw?.Invoke();
            }
        }

        private static readonly string[] ConsoleTextFields =
            { "LogStyle", "WarningStyle", "ErrorStyle", "LogSmallStyle", "WarningSmallStyle", "ErrorSmallStyle", "MessageStyle" };

        private static void ApplyWindowSurfaces(StyleScope styles, WorkspaceControlColors colors, string windowType)
        {
            var toolbar = colors.projectToolbar;
            var rows = colors.ListSurfaces;
            if (toolbar.a <= 0 && rows.a <= 0) return;
            switch (windowType)
            {
                case "UnityEditor.ProjectBrowser":
                    styles.Apply(toolbar, null, true, EditorStyles.toolbar, Skin("ProjectBrowserTopBarBg"), Skin("ProjectBrowserBottomBarBg"));
                    break;
                case "UnityEditor.SceneHierarchyWindow":
                    styles.Apply(toolbar, null, true, EditorStyles.toolbar);
                    styles.Apply(rows, null, true, Skin("SceneTopBarBg"),
                        NativeStyle("UnityEditor.GameObjectTreeViewGUI+GameObjectStyles", "hoveredItemBackgroundStyle"));
                    styles.Apply(SelectedTabColor(rows, Color.clear, Color.clear), null, true, Skin("TV Selection"));
                    break;
                case "UnityEditor.ConsoleWindow":
                    const string console = "UnityEditor.ConsoleWindow+Constants";
                    styles.Apply(toolbar, null, true, EditorStyles.toolbar, NativeStyle(console, "Toolbar"));
                    styles.Apply(rows, SelectedTabColor(rows, Color.clear, Color.clear), null, true, NativeStyle(console, "EvenBackground"));
                    break;
            }
        }

        private static void ApplyPickerSurfaces(StyleScope styles, WorkspaceThemePalette palette, string windowType)
        {
            var colors = palette.Controls;
            var body = palette.PickerBackground(EditorGUIUtility.isProSkin);
            var bar = colors.projectToolbar.a > 0 ? colors.projectToolbar : body;
            var selected = SelectedTabColor(colors.tabs, colors.selectedTab, colors.ListSurfaces);
            styles.ApplyInteractive(colors.fields, palette.Text, false, Skin("ToolbarSearchTextField"),
                Skin("ToolbarSearchTextFieldPopup"), Skin("SearchTextField"),
                NativeStyle("UnityEditor.IMGUI.Controls.AdvancedDropdownGUI+Styles", "searchFieldStyle"));
            switch (windowType)
            {
                case "UnityEditor.Experimental.GraphView.SearchWindow":
                    styles.Apply(body, null, true, Skin("grey_border"));
                    styles.Apply(bar, palette.Text, true, Skin("AC BoldHeader"));
                    styles.ApplySelected(selected, palette.Text, Skin("AC ComponentButton"), Skin("AC GroupButton"));
                    break;
                case "UnityEditor.IMGUI.Controls.AdvancedDropdownWindow":
                    styles.Apply(body, null, true, Skin("DD Background"));
                    styles.Apply(bar, palette.Text, true, Skin("DD HeaderStyle"));
                    styles.ApplySelected(selected, palette.Text, Skin("DD ItemStyle"));
                    break;
                case "UnityEditor.ObjectSelector":
                    styles.Apply(body, palette.Text, true, NativeStyle("UnityEditor.ObjectListArea+Styles", "iconAreaBg"),
                        Skin("PopupCurveSwatchBackground"), Skin("ObjectPickerPreviewBackground"));
                    styles.Apply(bar, null, true, EditorStyles.toolbar);
                    styles.Apply(colors.tabs, selected, palette.Text, false, Skin("ObjectPickerTab"));
                    styles.ApplySelected(selected, palette.Text, Skin("TV Selection"),
                        NativeStyle("UnityEditor.ObjectListArea+Styles", "resultsLabel"),
                        NativeStyle("UnityEditor.ObjectListArea+Styles", "resultsGridLabel"));
                    break;
            }
        }

        private static GUIStyle Skin(string name) => GUI.skin.FindStyle(name);

        internal static Color NativeSwatch(GUIStyle style, Color fallback)
        {
            var texture = style?.normal.background;
            if (!texture || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return fallback;
            if (Swatches.TryGetValue(texture, out var sampled)) return sampled;
            // Use the center of the normal skin texture rather than its border or icon.
            var previous = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, buffer);
                RenderTexture.active = buffer;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                sampled = pixel.GetPixel(0, 0);
                if (sampled.a < .01f) sampled = fallback;
                sampled.a = 1;
                Swatches.Add(texture, sampled);
                return sampled;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
                Object.DestroyImmediate(pixel);
            }
        }

        private static GUIStyle NativeStyle(string type, string field)
        {
            if (!StyleFields.TryGetValue((type, field), out var member))
            {
                member = EditorAssembly.GetType(type)?.GetField(field, StaticMembers);
                StyleFields.Add((type, field), member);
            }
            try { return member?.GetValue(null) as GUIStyle; }
            catch (TypeInitializationException) { return null; }
        }

        internal static Color SelectedTabColor(Color tabs, Color selected, Color fallback)
        {
            if (selected.a > 0) return selected;
            if (tabs.a <= 0) tabs = fallback;
            var target = tabs.grayscale < .55f ? Color.white : Color.black;
            var adjusted = Color.Lerp(tabs, target, .18f);
            adjusted.a = tabs.a;
            return adjusted;
        }

        private static void ApplyDock(WorkspaceControlColors colors, Color? text)
        {
            var inactive = colors.tabs;
            var selected = SelectedTabColor(inactive, colors.selectedTab, Color.clear);
            var strip = inactive.a > 0 ? inactive : colors.projectToolbar;
            if (dockStyles != null || (strip.a <= 0 && selected.a <= 0 && !text.HasValue)) return;
            dockStyles = new StyleScope();
            const string dock = "UnityEditor.DockArea+Styles";
            foreach (var style in new[] { NativeStyle(dock, "dragTab"), NativeStyle(dock, "dragTabFirst") })
            {
                if (style == null) continue;
                var baseColor = inactive;
                // Unity's style painter uses the named skin if the normal state has no texture.
                if (baseColor.a <= 0 && selected.a > 0 && !style.normal.background)
                    baseColor = EditorGUIUtility.isProSkin ? new Color32(37, 37, 37, 255) : new Color32(200, 200, 200, 255);
                dockStyles.Apply(baseColor, selected, null, true, style);
            }
            if (strip.a > 0)
            {
                var baseTone = EditorGUIUtility.isProSkin ? Color.black : Color.white;
                var muted = Color.Lerp(strip, baseTone, .45f);
                muted.a = strip.a;
                dockStyles.Apply(muted, null, true, NativeStyle(dock, "dockTitleBarStyle"));
            }
            dockStyles.Apply(Color.clear, text, false, NativeStyle(dock, "tabLabel"));
            const string maximized = "UnityEditor.MaximizedHostView+Styles";
            dockStyles.Apply(selected, null, true, NativeStyle(maximized, "titleBackground"));
            dockStyles.Apply(Color.clear, text, false, NativeStyle(maximized, "titleLabel"));
            RequestDockRepaint();
        }

        private static void RequestDockRepaint()
        {
            EditorApplication.delayCall -= UnityEditorInternal.InternalEditorUtility.RepaintAllViews;
            EditorApplication.delayCall += UnityEditorInternal.InternalEditorUtility.RepaintAllViews;
        }

        internal static void Clear()
        {
            if (dockStyles != null)
            {
                dockStyles.Dispose();
                dockStyles = null;
                RequestDockRepaint();
            }
            foreach (var texture in Backgrounds.Values) Object.DestroyImmediate(texture);
            Backgrounds.Clear();
            NativeStyleColors.Clear();
        }

        private sealed class StyleScope : IDisposable
        {
            private readonly List<StateChange> changes = new List<StateChange>();
            private readonly NativeStyleColors nativeColors;

            internal StyleScope(bool useNativeColors = false)
            {
                if (useNativeColors) nativeColors = new NativeStyleColors();
            }

            private readonly struct StateChange
            {
                private readonly GUIStyleState state;
                private readonly Color previousText;
                private readonly Texture2D background;
                private readonly Texture2D[] scaled;
                private readonly bool textChanged, backgroundChanged;

                internal StateChange(GUIStyleState state, bool textChanged, bool backgroundChanged)
                {
                    this.state = state;
                    this.textChanged = textChanged;
                    this.backgroundChanged = backgroundChanged;
                    previousText = textChanged ? state.textColor : default;
                    background = backgroundChanged ? state.background : null;
                    scaled = backgroundChanged ? state.scaledBackgrounds : null;
                }

                internal void Restore()
                {
                    if (textChanged) state.textColor = previousText;
                    if (!backgroundChanged) return;
                    state.background = background;
                    state.scaledBackgrounds = scaled;
                }
            }

            internal void Apply(Color color, Color? text, bool fill, params GUIStyle[] styles) =>
                Apply(color, color, text, fill, styles);

            internal void Apply(Color color, Color selected, Color? text, bool fill, params GUIStyle[] styles) =>
                ApplyCore(color, selected, text, fill, false, styles);

            internal void ApplyInteractive(Color color, Color? text, bool fill, params GUIStyle[] styles) =>
                ApplyCore(color, color, text, fill, true, styles);

            internal void ApplySelected(Color selected, Color? text, params GUIStyle[] styles) =>
                ApplyCore(Color.clear, selected, text, false, true, styles);

            private void ApplyCore(Color color, Color selected, Color? text, bool fill, bool interactive, GUIStyle[] styles)
            {
                if (color.a <= 0 && selected.a <= 0 && !text.HasValue) return;
                foreach (var style in styles)
                {
                    if (style == null) continue;
                    bool native = nativeColors?.Register(style, color, selected, interactive) == true;
                    var normalColor = native ? Color.clear : color;
                    var selectedColor = native ? Color.clear : selected;
                    Apply(style.normal, normalColor, text, fill);
                    Apply(style.hover, interactive ? NativeStyleColors.HoverColor(normalColor) : normalColor, text, fill);
                    Apply(style.active, normalColor, text, fill);
                    Apply(style.focused, normalColor, text, fill);
                    // Keep the selected-row text contrast supplied by Unity.
                    Apply(style.onNormal, selectedColor, null, fill);
                    Apply(style.onHover, interactive ? NativeStyleColors.HoverColor(selectedColor) : selectedColor, null, fill);
                    Apply(style.onActive, selectedColor, null, fill);
                    Apply(style.onFocused, selectedColor, null, fill);
                }
            }

            private void Apply(GUIStyleState state, Color color, Color? text, bool fill)
            {
                bool textChanged = text.HasValue && state.textColor != text.Value;
                var background = color.a > 0 ? state.background : null;
                var scaled = color.a > 0 ? state.scaledBackgrounds : null;
                bool backgroundChanged = color.a > 0 && (fill || background || scaled?.Length > 0);
                if (!textChanged && !backgroundChanged) return;
                changes.Add(new StateChange(state, textChanged, backgroundChanged));
                if (textChanged) state.textColor = text.Value;
                if (!backgroundChanged) return;
                state.background = Tinted(background, color);
                if (scaled?.Length > 0)
                    state.scaledBackgrounds = Array.ConvertAll(scaled, texture => Tinted(texture, color));
            }

            public void Dispose()
            {
                for (int i = changes.Count - 1; i >= 0; i--) changes[i].Restore();
                nativeColors?.Dispose();
            }
        }

        private static Texture2D Tinted(Texture2D source, Color32 color)
        {
            var key = (source, color);
            if (Backgrounds.TryGetValue(key, out var cached)) return cached;
            int width = source ? source.width : 1;
            int height = source ? source.height : 1;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            if (source)
            {
                var previous = RenderTexture.active;
                var buffer = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                try
                {
                    Graphics.Blit(source, buffer);
                    RenderTexture.active = buffer;
                    texture.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(buffer);
                }
                // Retain the skin texture's outline, transparency and control glyphs.
                var pixels = texture.GetPixels32();
                Color tint = color;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color original = pixels[i];
                    Color target = tint * (original.grayscale + .5f);
                    target.a = original.a;
                    pixels[i] = Color.Lerp(original, target, tint.a);
                }
                texture.SetPixels32(pixels);
            }
            else
            {
                Color fill = color;
                float blend = fill.a;
                fill.a = 1;
                texture.SetPixel(0, 0, Color.Lerp(WorkspaceWindow.BackgroundColor(EditorGUIUtility.isProSkin), fill, blend));
            }
            texture.Apply(false, true);
            Backgrounds.Add(key, texture);
            return texture;
        }
    }

    internal sealed class EditorThemeElements : IDisposable
    {
        private readonly VisualElement root;
        private readonly WorkspaceThemePalette palette;
        private readonly bool sdkControlPanel;
        private readonly bool hierarchy;
        private readonly string windowType;
        private readonly Dictionary<IMGUIContainer, (Action original, Action wrapped)> containers =
            new Dictionary<IMGUIContainer, (Action, Action)>();
        private readonly Dictionary<VisualElement, Action> backgrounds = new Dictionary<VisualElement, Action>();
        private readonly Dictionary<TextElement, Action> foregrounds = new Dictionary<TextElement, Action>();

        internal EditorThemeElements(EditorWindow window, WorkspaceThemePalette palette)
        {
            root = window.rootVisualElement;
            this.palette = palette;
            windowType = window.GetType().FullName;
            sdkControlPanel = windowType == "VRCSdkControlPanel";
            hierarchy = windowType == "UnityEditor.SceneHierarchyWindow";
        }

        internal void Refresh()
        {
            RemoveDetached(containers, (element, handler) =>
            {
                if (element.onGUIHandler == handler.wrapped) element.onGUIHandler = handler.original;
            });
            RemoveDetached(backgrounds, (_, restore) => restore());
            RemoveDetached(foregrounds, (_, restore) => restore());

            root.Query<IMGUIContainer>().ForEach(Wrap);
            if (palette.Controls.buttons.a > 0)
            {
                root.Query<Button>().ForEach(button => ColorBackground(button, palette.Controls.buttons, interactive: true));
                root.Query<VisualElement>(className: "unity-base-slider__dragger")
                    .ForEach(handle => ColorBackground(handle, palette.Controls.buttons, interactive: true));
            }
            if (palette.Controls.fields.a > 0 || palette.Controls.DropdownColor.a > 0)
                root.Query<VisualElement>(className: "unity-base-field__input")
                    .ForEach(field =>
                    {
                        if (field.parent is Toggle toggle && toggle.ClassListContains(Foldout.toggleUssClassName)
                            && (palette.Controls.componentHeader.a > 0 || sdkControlPanel && palette.Controls.sdkBuildPanel.a > 0)) return;
                        var color = IsDropdown(field) ? palette.Controls.DropdownColor : palette.Controls.fields;
                        if (color.a > 0) ColorBackground(field, color, interactive: true);
                    });
            if (hierarchy && palette.Controls.ListSurfaces.a > 0 && root.Q("alice-hierarchy-left-gutter") is VisualElement gutter)
                ColorBackground(gutter, palette.Controls.ListSurfaces, opaque: true);
            var heading = palette.Controls.componentHeader;
            if (sdkControlPanel)
            {
                var panel = palette.Controls.sdkBuildPanel;
                heading = panel.a > 0 ? panel : heading.a > 0 ? heading : palette.Controls.projectToolbar;
                var build = root.Q<Foldout>("build-foldout");
                if (build != null && panel.a > 0) ColorBackground(build.contentContainer, panel, opaque: true);
                if (palette.Controls.sdkIssueCard.a > 0)
                    root.Q("validations-block")?.Query<HelpBox>()
                        .ForEach(card => ColorBackground(card, palette.Controls.sdkIssueCard, opaque: true));
            }
            if (heading.a > 0)
                root.Query<Foldout>(className: sdkControlPanel ? "section-foldout" : null).ForEach(foldout =>
                {
                    var toggle = foldout.Q<Toggle>(className: Foldout.toggleUssClassName);
                    if (toggle != null) ColorBackground(toggle, heading, opaque: true, interactive: true);
                });
            if (palette.Text.HasValue)
                root.Query<TextElement>().ForEach(ColorText);
        }

        private static bool IsDropdown(VisualElement field) =>
            field.ClassListContains("unity-base-popup-field__input") ||
            field.ClassListContains("unity-enum-field__input") ||
            field.ClassListContains("unity-enum-flags-field__input");

        private void Wrap(IMGUIContainer element)
        {
            Action original = element.onGUIHandler;
            if (original == null || containers.TryGetValue(element, out var previous) && previous.wrapped == original) return;
            Action wrapped = () => EditorThemeColors.Draw(palette, original, windowType);
            containers[element] = (original, wrapped);
            element.onGUIHandler = wrapped;
        }

        private void ColorBackground(VisualElement element, Color color, bool opaque = false, bool interactive = false)
        {
            if (backgrounds.ContainsKey(element)) return;
            backgrounds.Add(element, SetBackground(element, color, opaque, interactive));
        }

        internal static Action SetBackground(VisualElement element, Color color, bool opaque, bool interactive = false)
        {
            var style = element.style;
            StyleColor previous = style.backgroundColor;
            StyleColor left = style.borderLeftColor, top = style.borderTopColor;
            StyleColor right = style.borderRightColor, bottom = style.borderBottomColor;
            Color current = element.resolvedStyle.backgroundColor;
            Color tinted = current.a > 0 ? Color.Lerp(current, new Color(color.r, color.g, color.b, current.a), color.a) : color;
            if (opaque || interactive) tinted.a = 1;
            StyleColor applied = default, border = default;
            void Paint(Color background)
            {
                applied = new StyleColor(background);
                border = new StyleColor(NativeStyleColors.DarkerBorder(background));
                style.backgroundColor = applied;
                style.borderLeftColor = style.borderTopColor = style.borderRightColor = style.borderBottomColor = border;
            }
            Paint(tinted);
            EventCallback<PointerEnterEvent> enter = null;
            EventCallback<PointerLeaveEvent> leave = null;
            if (interactive)
            {
                enter = e => { if (e.target == element) Paint(NativeStyleColors.HoverColor(tinted)); };
                leave = e => { if (e.target == element) Paint(tinted); };
                element.RegisterCallback(enter);
                element.RegisterCallback(leave);
            }
            return () =>
            {
                if (interactive)
                {
                    element.UnregisterCallback(enter);
                    element.UnregisterCallback(leave);
                }
                if (style.backgroundColor == applied) style.backgroundColor = previous;
                if (style.borderLeftColor == border) style.borderLeftColor = left;
                if (style.borderTopColor == border) style.borderTopColor = top;
                if (style.borderRightColor == border) style.borderRightColor = right;
                if (style.borderBottomColor == border) style.borderBottomColor = bottom;
            };
        }

        private void ColorText(TextElement element)
        {
            if (foregrounds.ContainsKey(element)) return;
            var style = element.style;
            StyleColor previous = style.color;
            StyleColor applied = palette.Text.Value;
            style.color = applied;
            foregrounds.Add(element, () => { if (style.color == applied) style.color = previous; });
        }

        private void RemoveDetached<T, TValue>(Dictionary<T, TValue> items, Action<T, TValue> restore) where T : VisualElement
        {
            var detached = new List<T>();
            foreach (var pair in items)
                if (!root.Contains(pair.Key))
                {
                    restore(pair.Key, pair.Value);
                    detached.Add(pair.Key);
                }
            foreach (var element in detached) items.Remove(element);
        }

        public void Dispose()
        {
            foreach (var pair in containers)
                if (pair.Key.onGUIHandler == pair.Value.wrapped) pair.Key.onGUIHandler = pair.Value.original;
            foreach (var restore in backgrounds.Values) restore();
            foreach (var restore in foregrounds.Values) restore();
            containers.Clear();
            backgrounds.Clear();
            foregrounds.Clear();
        }
    }

    internal static class EditorThemeToolbars
    {
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type ToolbarType = typeof(EditorWindow).Assembly.GetType("UnityEditor.Toolbar");
        private static readonly FieldInfo ActiveToolbar = ToolbarType?.GetField("get", StaticMembers);
        private static readonly FieldInfo ToolbarRoot = ToolbarType?.GetField("m_Root", InstanceMembers);
        private static readonly PropertyInfo OverlayCanvas = typeof(EditorWindow).GetProperty("overlayCanvas", InstanceMembers);
        private static readonly PropertyInfo OverlayRoot = OverlayCanvas?.PropertyType.GetProperty("rootVisualElement", InstanceMembers);
        private static readonly Dictionary<VisualElement, (Color color, Action restore)> Backgrounds =
            new Dictionary<VisualElement, (Color, Action)>();
        private static readonly HashSet<VisualElement> Current = new HashSet<VisualElement>();
        private static readonly List<VisualElement> Removed = new List<VisualElement>();

        internal static void Refresh(EditorWindow[] windows, WorkspaceControlColors colors)
        {
            if (colors.projectToolbar.a <= 0 && colors.buttons.a <= 0 && colors.dropdowns.a <= 0 && colors.selectedTab.a <= 0) return;
            Current.Clear();
            if (ActiveToolbar?.GetValue(null) is Object toolbar && toolbar && ToolbarRoot?.GetValue(toolbar) is VisualElement main)
                ApplyToolbar(main.Q("ToolbarContainerContent"), colors);

            foreach (var window in windows)
            {
                if (!(window is SceneView scene) || !scene || OverlayCanvas?.GetValue(scene) is not object canvas ||
                    OverlayRoot?.GetValue(canvas) is not VisualElement root || root.panel == null) continue;
                root.Query<VisualElement>(className: "overlay-toolbar-area").ForEach(bar => ApplyToolbar(bar, colors));
                root.Query<VisualElement>(className: "overlay-layout--toolbar-horizontal").ForEach(bar => ApplyOverlay(bar, colors));
                root.Query<VisualElement>(className: "overlay-layout--toolbar-vertical").ForEach(bar => ApplyOverlay(bar, colors));
            }

            foreach (var entry in Backgrounds)
                if (!Current.Contains(entry.Key)) Removed.Add(entry.Key);
            foreach (var element in Removed)
            {
                Backgrounds[element].restore();
                Backgrounds.Remove(element);
            }
            Removed.Clear();
        }

        private static void ApplyOverlay(VisualElement overlay, WorkspaceControlColors colors) =>
            ApplyToolbar(overlay.Q(className: "overlay-box-background"), colors);

        private static void ApplyToolbar(VisualElement bar, WorkspaceControlColors colors)
        {
            if (bar == null) return;
            Apply(bar, colors.projectToolbar);
            var dropdown = colors.dropdowns.a > 0 ? colors.dropdowns : colors.buttons;
            if (colors.buttons.a > 0 || colors.dropdowns.a > 0)
                bar.Query<Button>(className: "unity-toolbar-button").ForEach(button =>
                {
                    if (button.ClassListContains("unity-dropdown-toggle__toggle") || button.ClassListContains("unity-dropdown-toggle__dropdown")) return;
                    Apply(button, button.Q(className: "unity-icon-arrow") != null ? dropdown : colors.buttons, interactive: true);
                });
            bar.Query<Toggle>(className: "unity-toolbar-toggle").ForEach(toggle =>
                ApplyToggle(toggle, toggle.value, colors.buttons, colors.selectedTab));
            bar.Query<BaseField<bool>>(className: "unity-dropdown-toggle").ForEach(toggle =>
            {
                ApplyToggle(toggle.Q(className: "unity-dropdown-toggle__toggle"), toggle.value, colors.buttons, colors.selectedTab);
                ApplyToggle(toggle.Q(className: "unity-dropdown-toggle__dropdown"), toggle.value, dropdown, colors.selectedTab);
            });
        }

        private static void ApplyToggle(VisualElement element, bool active, Color normal, Color selected)
        {
            if (!active || (normal.a <= 0 && selected.a <= 0))
            {
                Apply(element, normal, interactive: true);
                return;
            }
            if (normal.a <= 0) normal = WorkspaceWindow.BackgroundColor(EditorGUIUtility.isProSkin);
            Apply(element, ActiveControlColor(normal, selected), interactive: true);
        }

        internal static Color ActiveControlColor(Color normal, Color selected)
        {
            var hover = NativeStyleColors.HoverColor(normal);
            if (selected.a <= 0 || Mathf.Abs(selected.grayscale - normal.grayscale) < .20f
                || Mathf.Abs(selected.grayscale - hover.grayscale) < .18f)
                selected = Color.Lerp(normal, normal.grayscale < .5f ? Color.white : Color.black, .55f);
            selected.a = 1;
            return selected;
        }

        private static void Apply(VisualElement element, Color color, bool interactive = false)
        {
            if (element == null || color.a <= 0) return;
            Current.Add(element);
            if (Backgrounds.TryGetValue(element, out var applied))
            {
                if (applied.color == color) return;
                applied.restore();
            }
            Backgrounds[element] = (color, EditorThemeElements.SetBackground(element, color, opaque: true, interactive: interactive));
        }

        internal static void Clear()
        {
            foreach (var entry in Backgrounds.Values) entry.restore();
            Backgrounds.Clear();
            Current.Clear();
        }
    }
}
