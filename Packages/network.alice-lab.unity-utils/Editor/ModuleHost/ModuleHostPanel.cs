using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.modules.editor
{
    public sealed class FeatureViewSession : IDisposable
    {
        private IFeatureView view;
        public string Error { get; private set; } = "";
        public VisualElement Root { get; private set; }
        public bool Open(IFeatureDefinition feature)
        {
            Dispose(); Error = "";
            try
            {
                view = feature.CreateView() ?? throw new InvalidOperationException("CreateView returned null");
                view.OnOpen();
                Root = view is IUIToolkitFeatureView toolkit ? toolkit.CreateRoot() : new IMGUIContainer(Draw);
                if (Root == null) throw new InvalidOperationException("CreateRoot returned null");
                return true;
            }
            catch (Exception error) { Error = error.GetBaseException().Message; Dispose(); return false; }
        }
        private void Draw()
        {
            try { view?.OnGUI(); }
            catch (ExitGUIException) { throw; }
            catch (Exception error) { Error = error.GetBaseException().Message; Dispose(); }
        }
        public void Dispose()
        {
            var previous = view; view = null;
            Root?.RemoveFromHierarchy(); Root = null;
            try { previous?.OnClose(); } catch (Exception error) { Error = error.GetBaseException().Message; }
        }
    }

    public sealed class ModuleHostPanel : IDisposable
    {
        public static string AreaName(FeatureArea area) => area == FeatureArea.Common ? "Unity Utils" : area == FeatureArea.Avatar ? "Avatar Utils" : "World Utils";
        public VisualElement Root { get; } = new VisualElement();
        private readonly EditorModuleRegistry registry;
        private readonly IProjectContextService context;
        private readonly CompatibilityService compatibility = new CompatibilityService();
        private readonly FeatureViewSession session = new FeatureViewSession();
        private readonly VisualElement content = new VisualElement();
        private readonly Action repaint;
        private FeatureArea area;
        private RegisteredFeature active;
        private bool opened;
        private bool contextInvalidated;
        public ModuleHostPanel(Action repaint = null, EditorModuleRegistry registry = null, IProjectContextService context = null)
        {
            this.repaint = repaint; this.registry = registry ?? EditorModuleRegistry.Default; this.context = context ?? ProjectContextService.Default;
            Root.style.flexGrow = 1;
            var scroll = new ScrollView(); scroll.style.flexGrow = 1; Root.Add(scroll);
            scroll.Add(new IMGUIContainer(DrawCatalog));
            content.style.flexGrow = 1; content.style.paddingTop = 8;
            scroll.Add(content);
        }
        public void Open()
        {
            if (opened) return; opened = true;
            registry.Changed += Invalidated; context.Changed += Invalidated;
            Selection.selectionChanged += SelectionChanged;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            if (registry.Modules.Count == 0) registry.Refresh();
        }
        private void Invalidated() { contextInvalidated = true; CloseView(); repaint?.Invoke(); }
        private void SelectionChanged() => repaint?.Invoke();
        private void PlayModeChanged(PlayModeStateChange state) { CloseView(); repaint?.Invoke(); }
        private void Refresh() { if (!opened) return; context.Refresh(); registry.Refresh(); }
        private void CloseView() { active = null; session.Dispose(); content.Clear(); }
        public void SelectArea(FeatureArea value) { if (area != value) { area = value; CloseView(); } repaint?.Invoke(); }
        public bool OpenFeature(RegisteredModule module, RegisteredFeature feature)
        {
            CloseView();
            if (module.State != ModuleState.Loaded || feature.State != ModuleState.Loaded || !compatibility.Check(feature.Definition, context.Current).Available) return false;
            if (!session.Open(feature.Definition)) { repaint?.Invoke(); return false; }
            active = feature; content.Add(session.Root); repaint?.Invoke(); return true;
        }
        private void DrawCatalog()
        {
            using (new EditorGUILayout.HorizontalScope())
                foreach (FeatureArea value in Enum.GetValues(typeof(FeatureArea)))
                    if (GUILayout.Toggle(area == value, AreaName(value), EditorStyles.toolbarButton)) SelectArea(value);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"SDK: {context.Current.State}  Avatar {context.Current.AvatarSdkVersion ?? "なし"} / Worlds {context.Current.WorldsSdkVersion ?? "なし"}", EditorStyles.miniLabel);
                if (GUILayout.Button("再検出", GUILayout.Width(70))) { EditorApplication.delayCall -= Refresh; EditorApplication.delayCall += Refresh; }
                if (GUILayout.Button("診断をコピー", GUILayout.Width(100))) EditorGUIUtility.systemCopyBuffer = Diagnostics();
            }
            if (contextInvalidated) { contextInvalidated = false; EditorGUILayout.HelpBox("環境または登録内容を更新しました。機能を選択してください。", MessageType.Info); }
            if (!string.IsNullOrEmpty(session.Error)) EditorGUILayout.HelpBox(session.Error, MessageType.Error);
            bool any = false;
            foreach (var module in registry.Modules.Where(module => (module.Descriptor?.Area ?? FeatureArea.Common) == area))
            {
                any = true;
                EditorGUILayout.LabelField(module.Descriptor?.DisplayName ?? module.SourceType, EditorStyles.boldLabel);
                if (module.State != ModuleState.Loaded) { EditorGUILayout.HelpBox(module.State + ": " + module.Reason, MessageType.Warning); continue; }
                foreach (var feature in module.Features)
                {
                    var check = feature.State == ModuleState.Loaded ? compatibility.Check(feature.Definition, context.Current) : new CompatibilityResult(false, feature.State, feature.Reason);
                    using (new EditorGUI.DisabledScope(!check.Available))
                        if (GUILayout.Button(feature.DisplayName)) OpenFeature(module, feature);
                    if (!check.Available) EditorGUILayout.LabelField(check.Reason, EditorStyles.wordWrappedMiniLabel);
                }
            }
            if (!any) EditorGUILayout.HelpBox("この分類に導入済みの追加モジュールはありません。", MessageType.Info);
            if (active != null && !compatibility.Check(active.Definition, context.Current).Available) CloseView();
            // Legacy interactive views are blocked while Unity cannot safely edit the scene.
            content.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling || active?.Definition is IReadOnlyFeature);
        }
        public string Diagnostics()
        {
            var text = new StringBuilder($"Module API {ModuleApi.MajorVersion}\nUnity {Application.unityVersion} / {Application.platform}\nContext: {context.Current.State}\nAvatar SDK: {context.Current.AvatarSdkVersion ?? "none"}\nWorlds SDK: {context.Current.WorldsSdkVersion ?? "none"}\n");
            foreach (var module in registry.Modules) text.AppendLine($"{module.Descriptor?.Id ?? module.SourceType} {module.Descriptor?.Version} {module.State}: {module.Reason}");
            foreach (var feature in registry.Modules.SelectMany(module => module.Features))
            {
                var check = feature.State == ModuleState.Loaded ? compatibility.Check(feature.Definition, context.Current) : new CompatibilityResult(false, feature.State, feature.Reason);
                text.AppendLine($"  {feature.Id}: {check.State} {check.Reason}");
            }
            return Regex.Replace(text.ToString(), @"(?:[A-Za-z]:[\\/]|/Users/|/home/)[^\r\n]*", "[local path removed]");
        }
        public void Dispose()
        {
            if (!opened) return; opened = false;
            registry.Changed -= Invalidated; context.Changed -= Invalidated;
            Selection.selectionChanged -= SelectionChanged;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            EditorApplication.delayCall -= Refresh;
            CloseView(); Root.RemoveFromHierarchy();
        }
    }
}
