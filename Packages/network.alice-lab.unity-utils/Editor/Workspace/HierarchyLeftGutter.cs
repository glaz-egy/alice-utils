using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.workspace
{
    internal sealed class HierarchyLeftGutter : IDisposable
    {
        internal const float Width = 42;
        private static readonly Dictionary<string, Action<int, Rect>> Drawers = new Dictionary<string, Action<int, Rect>>();
        private static readonly Dictionary<EditorWindow, HierarchyLeftGutter> Windows = new Dictionary<EditorWindow, HierarchyLeftGutter>();
        private static Hook recording;
        private readonly EditorWindow window;
        private readonly VisualElement root;
        private readonly IMGUIContainer gutter;
        private readonly StyleLength previousPadding;
        private readonly List<Hook> hooks = new List<Hook>();
        private readonly List<Row> rows = new List<Row>();
        private int drawnRows;
        private struct Row { internal int Id; internal Rect Rect; }
        private sealed class Hook
        {
            internal IMGUIContainer Container;
            internal Action Original, Wrapper;
            internal readonly List<Row> Captured = new List<Row>();
            internal Vector2 ScreenOrigin;
            internal bool SuppliesRows;
            internal bool Sibling, Reserved;
            internal StyleLength Left, Right, Width;
            internal StyleEnum<Position> Position;
        }

        internal HierarchyLeftGutter(EditorWindow window)
        {
            this.window = window;
            root = window.rootVisualElement;
            previousPadding = root.style.paddingLeft;
            float padding = root.resolvedStyle.paddingLeft;
            root.style.paddingLeft = (float.IsNaN(padding) ? 0 : padding) + Width;
            gutter = new IMGUIContainer(Draw) { name = "alice-hierarchy-left-gutter", focusable = false };
            gutter.style.position = Position.Absolute;
            gutter.style.left = 0; gutter.style.top = 0; gutter.style.bottom = 0; gutter.style.width = Width;
            root.Add(gutter);
            HookContainers();
        }
        private void HookContainers()
        {
            var containers = root.Query<IMGUIContainer>().ToList();
            if (root.parent != null)
                foreach (var child in root.parent.Children())
                    if (child is IMGUIContainer sibling && !containers.Contains(sibling)) containers.Add(sibling);
            foreach (var container in containers)
            {
                if (container == gutter || container is EditorAppearanceLayer || container.onGUIHandler == null || hooks.Exists(x => x.Container == container)) continue;
                var hook = new Hook { Container = container, Original = container.onGUIHandler };
                hook.Sibling = container.parent == root.parent;
                hook.Left = container.style.left; hook.Right = container.style.right; hook.Width = container.style.width; hook.Position = container.style.position;
                Reserve(hook);
                hook.Wrapper = () =>
                {
                    Reserve(hook);
                    bool repaint = Event.current.type == EventType.Repaint;
                    var prior = recording;
                    if (repaint)
                    {
                        hook.Captured.Clear();
                        hook.ScreenOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero) - container.worldBound.position;
                        recording = hook;
                    }
                    try { hook.Original(); }
                    finally
                    {
                        recording = prior;
                        if (repaint && (hook.SuppliesRows || hook.Captured.Count > 0))
                        {
                            hook.SuppliesRows = true;
                            UpdateRows(hook.Captured);
                        }
                    }
                };
                hooks.Add(hook);
                container.onGUIHandler = hook.Wrapper;
            }
        }
        private void Reserve(Hook hook)
        {
            if (!hook.Sibling) return;
            bool visible = root.parent != null && root.parent == hook.Container.parent;
            if (visible)
            {
                hook.Container.style.position = Position.Absolute;
                hook.Container.style.left = Width;
                hook.Container.style.right = 0;
                hook.Container.style.width = StyleKeyword.Auto;
                hook.Reserved = true;
            }
            else Restore(hook);
        }
        private static void Restore(Hook hook)
        {
            if (!hook.Reserved) return;
            hook.Container.style.left = hook.Left; hook.Container.style.right = hook.Right;
            hook.Container.style.width = hook.Width; hook.Container.style.position = hook.Position;
            hook.Reserved = false;
        }
        private static void Capture(int id, Rect row)
        {
            if (recording == null || Event.current.type != EventType.Repaint) return;
            var point = GUIUtility.GUIToScreenPoint(row.position) - recording.ScreenOrigin;
            recording.Captured.Add(new Row { Id = id, Rect = new Rect(point,row.size) });
        }
        private void UpdateRows(List<Row> captured)
        {
            bool changed = rows.Count != captured.Count;
            if (!changed)
                for (int i = 0; i < rows.Count; i++)
                    if (rows[i].Id != captured[i].Id || rows[i].Rect != captured[i].Rect) { changed = true; break; }
            if (!changed) return;
            rows.Clear(); rows.AddRange(captured);
            gutter.MarkDirtyRepaint();
        }
        private void Draw()
        {
            if (Event.current.type == EventType.Repaint) drawnRows = 0;
            foreach (var row in rows)
            {
                float y = gutter.WorldToLocal(row.Rect.position).y;
                var rect = new Rect(0,y,Width,row.Rect.height);
                if (rect.yMax <= 0 || rect.yMin >= gutter.contentRect.height) continue;
                foreach (var drawer in Drawers.Values) drawer(row.Id,rect);
                if (Event.current.type == EventType.Repaint && EditorUtility.InstanceIDToObject(row.Id) is GameObject) drawnRows++;
            }
        }
        public void Dispose()
        {
            foreach (var hook in hooks)
            {
                Restore(hook);
                if (hook.Container.onGUIHandler == hook.Wrapper) hook.Container.onGUIHandler = hook.Original;
            }
            hooks.Clear(); rows.Clear();
            gutter.RemoveFromHierarchy();
            root.style.paddingLeft = previousPadding;
            if (window) window.Repaint();
        }
        internal static void Register(string id, Action<int, Rect> draw)
        {
            bool first = Drawers.Count == 0;
            Drawers[id] = draw;
            if (first)
            {
                EditorApplication.hierarchyWindowItemOnGUI += Capture;
                EditorApplication.update += FollowWindows;
                AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
                EditorApplication.quitting += Shutdown;
                foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>()) Attach(window);
            }
            EditorApplication.RepaintHierarchyWindow();
        }
        internal static void Unregister(string id)
        {
            Drawers.Remove(id);
            if (Drawers.Count == 0) Shutdown();
            EditorApplication.RepaintHierarchyWindow();
        }
        private static void Attach(EditorWindow window)
        {
            if (!window || window.GetType().FullName != "UnityEditor.SceneHierarchyWindow" || Windows.ContainsKey(window)) return;
            Windows.Add(window,new HierarchyLeftGutter(window));
        }
        private static double nextCheck;
        internal static string DiagnosticSnapshot()
        {
            var lines = new List<string>();
            lines.Add("drawers=" + string.Join(",",Drawers.Keys));
            foreach (var feature in WorkspaceRegistry.All) lines.Add("feature=" + feature.Id + " running=" + WorkspaceRegistry.IsRunning(feature.Id) + " enabled=" + WorkspaceSettings.IsEnabled(feature.Id));
            foreach (var error in WorkspaceRegistry.Diagnostics) lines.Add("error=" + error);
            foreach (var candidate in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (candidate.GetType().FullName == "UnityEditor.SceneHierarchyWindow")
                {
                    var candidateRoot = candidate.rootVisualElement;
                    for (int depth = 0; candidateRoot != null && depth < 3; depth++, candidateRoot = candidateRoot.parent)
                    {
                        lines.Add("hierarchy ancestor=" + depth + " " + candidateRoot.GetType().Name + " name=" + candidateRoot.name + " bounds=" + candidateRoot.worldBound);
                        foreach (var child in candidateRoot.Children()) lines.Add(" child=" + child.GetType().Name + " name=" + child.name + " bounds=" + child.worldBound);
                    }
                }
            foreach (var pair in Windows)
            {
                var surface = pair.Value;
                lines.Add("window=" + (pair.Key ? pair.Key.position.ToString() : "closed") + " root=" + surface.root.worldBound + " gutter=" + surface.gutter.worldBound + " content=" + surface.gutter.contentRect + " rows=" + surface.rows.Count + " drawnRows=" + surface.drawnRows + " hooks=" + surface.hooks.Count);
                var parent = surface.root;
                for (int depth = 0; parent != null && depth < 3; depth++, parent = parent.parent)
                {
                    lines.Add("ancestor=" + depth + " " + parent.GetType().Name + " name=" + parent.name + " bounds=" + parent.worldBound);
                    foreach (var child in parent.Children()) lines.Add(" child=" + child.GetType().Name + " name=" + child.name + " bounds=" + child.worldBound);
                }
                if (surface.rows.Count > 0) lines.Add("firstRow=" + surface.rows[0].Rect + " local=" + surface.gutter.WorldToLocal(surface.rows[0].Rect.position));
                foreach (var hook in surface.hooks)
                    lines.Add("container=" + hook.Container.worldBound + " wrapped=" + (hook.Container.onGUIHandler == hook.Wrapper) + " suppliesRows=" + hook.SuppliesRows + " captured=" + hook.Captured.Count);
            }
            return string.Join("\n",lines);
        }
        internal static bool HasDrawnRows => System.Linq.Enumerable.Any(Windows.Values, x => x.root.parent != null && x.rows.Count > 0 && x.drawnRows > 0);
        private static void FollowWindows()
        {
            foreach (var surface in Windows.Values)
                for (int i = surface.hooks.Count - 1; i >= 0; i--)
                {
                    var hook = surface.hooks[i];
                    if (!hook.Sibling || surface.root.parent == hook.Container.parent) continue;
                    Restore(hook);
                    if (hook.Container.onGUIHandler == hook.Wrapper) hook.Container.onGUIHandler = hook.Original;
                    surface.hooks.RemoveAt(i);
                    surface.rows.Clear(); surface.drawnRows = 0;
                }
            Attach(EditorWindow.focusedWindow); Attach(EditorWindow.mouseOverWindow);
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + .5;
            var closed = new List<EditorWindow>();
            foreach (var pair in Windows)
                if (!pair.Key) { pair.Value.Dispose(); closed.Add(pair.Key); }
                else pair.Value.HookContainers();
            foreach (var window in closed) Windows.Remove(window);
        }
        private static void Shutdown()
        {
            EditorApplication.hierarchyWindowItemOnGUI -= Capture;
            EditorApplication.update -= FollowWindows;
            AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
            EditorApplication.quitting -= Shutdown;
            foreach (var gutter in Windows.Values) gutter.Dispose();
            Windows.Clear(); Drawers.Clear();
        }
    }
}
