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
        public string Id => "appearance";
        public string DisplayName => WorkspaceText.Get("appearance");
        internal static Texture2D Wallpaper;
        private static string loadedPath;
        public static string Diagnostic { get; private set; }
        public void Start() { Stop(); WorkspaceSettings.Changed += SettingsChanged; Reload(); EditorAppearanceLayers.Start(); }
        public void Stop()
        {
            EditorAppearanceLayers.Stop();
            WorkspaceSettings.Changed -= SettingsChanged;
            if (Wallpaper) UnityEngine.Object.DestroyImmediate(Wallpaper);
            Wallpaper = null;
            loadedPath = null;
            Diagnostic = null;
        }
        private static void SettingsChanged() { Reload(); EditorAppearanceLayers.Refresh(); }
        private static void Reload()
        {
            string path = WorkspaceSettings.Personal.wallpaper;
            if (path == loadedPath) return;
            if (Wallpaper) UnityEngine.Object.DestroyImmediate(Wallpaper);
            Wallpaper = null;
            loadedPath = path;
            Diagnostic = null;
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (!File.Exists(path)) throw new FileNotFoundException(WorkspaceText.Get("ja_7203786204ae"));
                if (new FileInfo(path).Length > 16 * 1024 * 1024) throw new InvalidDataException(WorkspaceText.Get("ja_6d4afeb20b61"));
                var texture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), true) || texture.width > 8192 || texture.height > 8192) throw new InvalidDataException(WorkspaceText.Get("ja_26e6f21f8f04"));
                    Wallpaper = texture;
                }
                catch { UnityEngine.Object.DestroyImmediate(texture); throw; }
            }
            catch (Exception e) { Diagnostic = e.Message; }
        }
        public void DrawSettings()
        {
            var settings = WorkspaceSettings.Personal;
            EditorGUILayout.HelpBox(WorkspaceText.Get("appearanceScopeHelp"),MessageType.Info);
            EditorGUI.BeginChangeCheck();
            bool apply = EditorGUILayout.Toggle(WorkspaceText.Get("appearanceApplyStandard"),settings.appearanceScope == WorkspaceAppearanceScope.EditorWindows);
            settings.appearanceScope = apply ? WorkspaceAppearanceScope.EditorWindows : WorkspaceAppearanceScope.Disabled;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(WorkspaceText.Get("appearanceColors"),EditorStyles.boldLabel);
                settings.theme = EditorGUILayout.Popup(WorkspaceText.Get("ja_f2fb498d7f14"),settings.theme,new[] { "Default", "Dark", "Blue", "Custom" });
                if (settings.theme == 3) settings.accent = EditorGUILayout.ColorField(WorkspaceText.Get("ja_3fb0f9004654"),settings.accent);
                settings.editorOverlayOpacity = EditorGUILayout.Slider(WorkspaceText.Get("editorOverlayOpacity"),settings.editorOverlayOpacity,0,1);
            }
            GUILayout.Space(8);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(WorkspaceText.Get("ja_2d17b0fde9e9"),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(string.IsNullOrEmpty(settings.wallpaper) ? WorkspaceText.Get("ja_9c6f06096b6d") : Path.GetFileName(settings.wallpaper),EditorStyles.wordWrappedLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(WorkspaceText.Get("ja_f9d2dd712cf9")))
                    {
                        var path = EditorUtility.OpenFilePanel(WorkspaceText.Get("ja_2d17b0fde9e9"),"","png,jpg,jpeg");
                        if (!string.IsNullOrEmpty(path)) { settings.wallpaper = path; Reload(); EditorAppearanceLayers.Refresh(); }
                    }
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(settings.wallpaper)))
                        if (GUILayout.Button(WorkspaceText.Get("appearanceClearImage"),GUILayout.Width(90))) { settings.wallpaper = ""; Reload(); EditorAppearanceLayers.Refresh(); }
                }
                settings.opacity = EditorGUILayout.Slider(WorkspaceText.Get("ja_9fe888383025"),settings.opacity,0,1);
                settings.darkness = EditorGUILayout.Slider(WorkspaceText.Get("ja_518f4cce511e"),settings.darkness,0,.9f);
                settings.scaleMode = EditorGUILayout.Popup(WorkspaceText.Get("ja_eec055952380"),settings.scaleMode,new[] { "Cover", "Contain", "Stretch" });
                settings.alignment = EditorGUILayout.Vector2Field(WorkspaceText.Get("ja_c936d57c015f"),settings.alignment);
                settings.alignment = new Vector2(Mathf.Clamp01(settings.alignment.x),Mathf.Clamp01(settings.alignment.y));
            }
            GUILayout.Space(8);
            if (GUILayout.Button(WorkspaceText.Get("ja_607b035adb9b")))
            {
                settings.wallpaper = ""; settings.theme = 0; settings.opacity = .25f; settings.darkness = .45f;
                settings.scaleMode = 0; settings.alignment = new Vector2(.5f,.5f); Reload(); EditorAppearanceLayers.Refresh();
            }
            if (EditorGUI.EndChangeCheck() && WorkspaceRegistry.IsRunning("appearance")) EditorAppearanceLayers.Refresh();
            if (Wallpaper && settings.opacity * (1-settings.darkness) < .05f) EditorGUILayout.HelpBox(WorkspaceText.Get("faintWallpaper"),MessageType.Info);
            if (!string.IsNullOrEmpty(Diagnostic)) EditorGUILayout.HelpBox(Diagnostic,MessageType.Warning);
        }
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils.workspace", "network.alice-lab.avatar-utils.workspace.editor", "WorkspaceWindow")]
    public sealed class WorkspaceWindow : EditorWindow
    {
        [SerializeField] private Vector2 scroll;
        [SerializeField] private string selected = "hierarchyTags";
        private Vector2 navigationScroll;
        internal Rect NavigationBounds { get; private set; }
        internal readonly Dictionary<string,Rect> NavigationButtonBounds = new Dictionary<string,Rect>();
        private string error;
        private readonly Dictionary<string,string> drawErrors = new Dictionary<string,string>();
        private GUIStyle titleStyle, pageTitleStyle, navigationStyle, cardStyle;
        private bool stylesDark;
        private IWorkspaceToolkitPage toolkitPage;
        [MenuItem("Tools/Alice Unity Utils/Open")]
        public static void OpenUnityUtils() => Open();

        public static void Open() => GetWindow<WorkspaceWindow>(WorkspaceText.Get("title"));
        public static IEnumerable<IWorkspaceFeature> OrderedFeatures => NavigationOrder(WorkspaceRegistry.All);
        private void OnEnable()
        {
            minSize = MinimumSize;
            titleContent = new GUIContent(WorkspaceText.Get("title"));
            WorkspaceSettings.Changed += Repaint;
        }
        private void OnDisable() { toolkitPage?.Close(); toolkitPage = null; WorkspaceSettings.Changed -= Repaint; }
        private void OnInspectorUpdate() { if (selected == "libraryImport" || AssetTrackingFeature.IsScanning) Repaint(); }
        internal static readonly Vector2 MinimumSize = new Vector2(700, 460);
        internal const int HeaderHeight = 82;
        internal const int NavigationWidth = 184;
        internal const int NavigationRowHeight = 38;
        internal const int ContentInset = 20;
        internal const int ContentTop = 18;
        internal const int TitleSize = 21;
        internal const int PageTitleSize = 18;
        internal static RectOffset CardPadding => new RectOffset(16, 16, 14, 16);
        internal static Color BackgroundColor(bool darkSkin) => darkSkin ? new Color(.17f,.17f,.17f,1) : new Color(.94f,.94f,.94f,1);
        internal static Color NavigationColor(bool darkSkin) => darkSkin ? new Color(.19f,.19f,.19f) : new Color(.89f,.89f,.89f);
        internal static Color SelectedNavigationColor(bool darkSkin) => darkSkin ? new Color(.25f,.29f,.34f) : new Color(.76f,.84f,.94f);
        internal static Color NavigationAccent => new Color(.25f,.55f,.9f);
        internal static Color SeparatorColor(bool darkSkin) => darkSkin ? new Color(.1f,.1f,.1f) : new Color(.75f,.75f,.75f);
        internal static IEnumerable<IWorkspaceFeature> NavigationOrder(IEnumerable<IWorkspaceFeature> features) => features.OrderBy(x => NavigationRank(x.Id)).ThenBy(x => x.Id,StringComparer.Ordinal);
        private static int NavigationRank(string id)
        {
            switch (id)
            {
                case "hierarchyTags": return 0;
                case "sceneVisibility": return 1;
                case "folderStyles": return 2;
                case "newAssetHighlight": return 3;
                case "libraryImport": return 4;
                case "appearance": return 5;
                case "modules": return 6;
                default: return 100;
            }
        }
        private void PrepareStyles()
        {
            if (titleStyle != null && stylesDark == EditorGUIUtility.isProSkin) return;
            stylesDark = EditorGUIUtility.isProSkin;
            titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = TitleSize };
            pageTitleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = PageTitleSize };
            navigationStyle = new GUIStyle(EditorStyles.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14,8,0,0) };
            cardStyle = new GUIStyle(EditorStyles.helpBox) { padding = CardPadding };
        }
        private void OnGUI()
        {
            PrepareStyles();
            EditorGUI.DrawRect(new Rect(0,0,position.width,position.height),BackgroundColor(EditorGUIUtility.isProSkin));
            var features = NavigationOrder(WorkspaceRegistry.All).ToArray();
            var current = features.FirstOrDefault(x => x.Id == selected) ?? features.FirstOrDefault();
            if (current != null) selected = current.Id;
            var nextToolkit = current as IWorkspaceToolkitPage;
            if (!ReferenceEquals(toolkitPage, nextToolkit))
            {
                toolkitPage?.Close(); toolkitPage = nextToolkit;
                toolkitPage?.Open();
            }
            DrawHeader();
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                DrawNavigation(features);
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                {
                    GUILayout.Space(ContentTop);
                    scroll = EditorGUILayout.BeginScrollView(scroll);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Space(ContentInset);
                        using (new EditorGUILayout.VerticalScope()) DrawContent(current);
                        GUILayout.Space(ContentInset);
                    }
                    GUILayout.Space(ContentTop);
                    EditorGUILayout.EndScrollView();
                }
            }
            DrawFooter();
            if (toolkitPage != null)
            {
                var element = toolkitPage.Root;
                if (element.parent == null) rootVisualElement.Add(element);
                element.style.position = UnityEngine.UIElements.Position.Absolute;
                element.style.left = 208; element.style.top = 100;
                element.style.right = 20; element.style.bottom = 48;
            }
        }
        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(HeaderHeight)))
            {
                GUILayout.Space(22);
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Space(14);
                    GUILayout.Label("Alice Unity Utils",EditorStyles.miniLabel);
                    GUILayout.Label(WorkspaceText.Get("title"),titleStyle);
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(90)))
                {
                    GUILayout.Space(28);
                    if (GUILayout.Button(WorkspaceText.Get("workspaceSettingsMenu"),GUILayout.Height(26))) ShowSettingsMenu();
                }
                GUILayout.Space(20);
            }
            Separator();
        }
        private void DrawNavigation(IWorkspaceFeature[] features)
        {
            using (var navigation = new EditorGUILayout.VerticalScope(GUILayout.Width(NavigationWidth),GUILayout.ExpandHeight(true)))
            {
                var area = navigation.rect;
                EditorGUI.DrawRect(area,NavigationColor(EditorGUIUtility.isProSkin));
                if (Event.current.type == EventType.Repaint)
                {
                    NavigationBounds = new Rect(GUIUtility.GUIToScreenPoint(area.position),area.size);
                    NavigationButtonBounds.Clear();
                }
                GUILayout.Space(14);
                using (new EditorGUILayout.HorizontalScope()) { GUILayout.Space(14); GUILayout.Label(WorkspaceText.Get("workspaceFeatures"),EditorStyles.miniBoldLabel); }
                navigationScroll = GUILayout.BeginScrollView(navigationScroll);
                foreach (var feature in features)
                {
                    var rect = GUILayoutUtility.GetRect(NavigationWidth - 4,NavigationRowHeight,GUILayout.ExpandWidth(true));
                    if (Event.current.type == EventType.Repaint)
                        NavigationButtonBounds[feature.Id] = new Rect(GUIUtility.GUIToScreenPoint(rect.position),rect.size);
                    bool active = selected == feature.Id;
                    if (active)
                    {
                        EditorGUI.DrawRect(rect,SelectedNavigationColor(EditorGUIUtility.isProSkin));
                        EditorGUI.DrawRect(new Rect(rect.x,rect.y,3,rect.height),NavigationAccent);
                    }
                    if (GUI.Button(rect,feature.DisplayName,navigationStyle) && !active) { selected = feature.Id; scroll = Vector2.zero; GUI.FocusControl(null); }
                }
                GUILayout.EndScrollView();
            }
        }
        private void DrawContent(IWorkspaceFeature current)
        {
            if (current is IWorkspaceToolkitPage) return;
            if (!WorkspaceSettings.CanSave) EditorGUILayout.HelpBox(WorkspaceSettings.Diagnostic + WorkspaceText.Get("ja_59d1b1b923fa"),MessageType.Error);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error,MessageType.Error);
            if (current == null) { EditorGUILayout.HelpBox(WorkspaceText.Get("workspaceLoading"),MessageType.Info); return; }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(current.DisplayName,pageTitleStyle);
                GUILayout.FlexibleSpace();
                if (!(current is IWorkspaceReadOnlyPage))
                using (new EditorGUI.DisabledScope(!WorkspaceSettings.CanSave))
                {
                    bool enabled = WorkspaceSettings.IsEnabled(current.Id);
                    bool desired = GUILayout.Toggle(enabled,WorkspaceText.Get("workspaceEnabled"),GUILayout.Width(60));
                    if (enabled != desired) Try(() => WorkspaceSettings.SetEnabled(current.Id,desired));
                }
            }
            GUILayout.Space(4);
            string descriptionKey = "workspaceDescription_" + current.Id;
            string description = WorkspaceText.Get(descriptionKey);
            if (description != descriptionKey) EditorGUILayout.LabelField(description,EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);
            if (!(current is IWorkspaceReadOnlyPage)) GUILayout.Label(WorkspaceText.Get(WorkspaceRegistry.IsRunning(current.Id) ? "ja_5f1e14921e9d" : "ja_9f2ae12d98ce"),EditorStyles.miniLabel);
            GUILayout.Space(12);
            using (new EditorGUILayout.VerticalScope(cardStyle))
            using (new EditorGUI.DisabledScope(!(current is IWorkspaceReadOnlyPage) && (!WorkspaceSettings.CanSave || !WorkspaceSettings.IsEnabled(current.Id))))
            {
                float priorLabelWidth = EditorGUIUtility.labelWidth;
                bool priorWideMode = EditorGUIUtility.wideMode;
                try
                {
                    EditorGUIUtility.labelWidth = Mathf.Clamp((position.width-244)*.38f,130,210);
                    EditorGUIUtility.wideMode = true;
                    if (drawErrors.TryGetValue(current.Id,out var drawError))
                    {
                        EditorGUILayout.HelpBox(drawError,MessageType.Error);
                        if (GUILayout.Button(WorkspaceText.Get("retryFeature"))) drawErrors.Remove(current.Id);
                    }
                    else
                    {
                        try { current.DrawSettings(); }
                        catch (ExitGUIException) { throw; }
                        catch (Exception exception) { drawErrors[current.Id] = current.Id + ": " + exception; }
                    }
                }
                finally { EditorGUIUtility.labelWidth = priorLabelWidth; EditorGUIUtility.wideMode = priorWideMode; }
            }
            foreach (var diagnostic in WorkspaceRegistry.Diagnostics) EditorGUILayout.HelpBox(diagnostic,MessageType.Warning);
        }
        private void DrawFooter()
        {
            Separator();
            using (new EditorGUILayout.HorizontalScope(GUILayout.Height(56)))
            {
                GUILayout.Space(20);
                GUILayout.Label(WorkspaceText.Get("workspaceSaveHint"),EditorStyles.miniLabel,GUILayout.ExpandHeight(true));
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(130)))
                {
                    GUILayout.Space(12);
                    using (new EditorGUI.DisabledScope(!WorkspaceSettings.CanSave))
                        if (GUILayout.Button(WorkspaceText.Get("save"),GUILayout.Height(30))) Try(WorkspaceSettings.Save);
                }
                GUILayout.Space(20);
            }
        }
        private static void Separator() => EditorGUI.DrawRect(GUILayoutUtility.GetRect(0,1,GUILayout.ExpandWidth(true)),SeparatorColor(EditorGUIUtility.isProSkin));
        private void ShowSettingsMenu()
        {
            var menu = new GenericMenu();
            if (WorkspaceSettings.CanSave)
            {
                menu.AddItem(new GUIContent(WorkspaceText.Get("export")),false,() => Try(() => { var path = EditorUtility.SaveFilePanel(WorkspaceText.Get("export"),"","UnityWorkspace.json","json"); if (!string.IsNullOrEmpty(path)) WorkspaceSettings.Export(path); }));
                menu.AddItem(new GUIContent(WorkspaceText.Get("import")),false,() => Try(() => { var path = EditorUtility.OpenFilePanel(WorkspaceText.Get("import"),"","json"); if (!string.IsNullOrEmpty(path) && EditorUtility.DisplayDialog(WorkspaceText.Get("import"),WorkspaceText.Get("ja_ddbc8bca437f"),WorkspaceText.Get("apply"),WorkspaceText.Get("cancel"))) WorkspaceSettings.Import(path); }));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent(WorkspaceText.Get("workspaceReset")),false,() => Try(() => { if (EditorUtility.DisplayDialog(WorkspaceText.Get("workspaceReset"),WorkspaceText.Get("ja_fc075a990e4a"),WorkspaceText.Get("apply"),WorkspaceText.Get("cancel"))) WorkspaceSettings.ResetNewSettings(); }));
            }
            else
            {
                menu.AddDisabledItem(new GUIContent(WorkspaceText.Get("export")));
                menu.AddDisabledItem(new GUIContent(WorkspaceText.Get("import")));
                menu.AddDisabledItem(new GUIContent(WorkspaceText.Get("workspaceReset")));
            }
            menu.ShowAsContext();
        }
        private void Try(Action action) { try { action(); error = null; } catch (Exception e) { error = e.Message; } Repaint(); }
    }
}
