using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.workspace
{
    internal sealed class EditorAppearanceLayer : IMGUIContainer
    {
        internal const string ElementName = "alice-avatar-workspace-appearance";
        internal EditorAppearanceLayer()
        {
            name = ElementName;
            pickingMode = PickingMode.Ignore;
            focusable = false;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            onGUIHandler = Draw;
        }
        private Rect lastCanvas, lastWindow;
        internal void UpdateGeometry(Rect canvas, Rect window)
        {
            if (canvas == lastCanvas && window == lastWindow) return;
            lastCanvas = canvas; lastWindow = window;
            MarkDirtyRepaint();
        }
        internal static float ImageOpacity(PersonalWorkspaceSettings settings) =>
            Mathf.Clamp01(settings.opacity) * (1 - Mathf.Clamp01(settings.darkness));
        private void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            var rect = new Rect(Vector2.zero,contentRect.size);
            if (rect.width <= 0 || rect.height <= 0) return;
            var settings = WorkspaceSettings.Personal;
            if (settings.theme != 0)
            {
                var tint = settings.theme == 2 ? new Color(.15f,.45f,.8f) : settings.theme == 3 ? settings.accent : Color.black;
                EditorGUI.DrawRect(rect,new Color(tint.r,tint.g,tint.b,Mathf.Clamp01(settings.editorOverlayOpacity)));
            }
            if (!AppearanceFeature.Wallpaper || !string.IsNullOrEmpty(AppearanceFeature.Diagnostic)) return;
            var image = AppearanceFeature.Wallpaper;
            var viewport = new Rect(GUIUtility.GUIToScreenPoint(Vector2.zero),rect.size);
            if (!SharedImageGeometry(EditorGUIUtility.GetMainWindowPosition(),viewport,new Vector2(image.width,image.height),settings.scaleMode,settings.alignment,out var destination,out var uv)) return;
            var priorColor = GUI.color;
            try
            {
                GUI.color = new Color(1,1,1,ImageOpacity(settings));
                GUI.DrawTextureWithTexCoords(destination,image,uv,true);
            }
            finally { GUI.color = priorColor; }
        }
        internal static bool SharedImageGeometry(Rect canvas, Rect viewport, Vector2 imageSize, int mode, Vector2 alignment, out Rect destination, out Rect uv)
        {
            destination = default; uv = default;
            if (canvas.width <= 0 || canvas.height <= 0 || imageSize.x <= 0 || imageSize.y <= 0) return false;
            ImageGeometry(canvas,imageSize,mode,alignment,out var whole,out var wholeUv);
            float left = Mathf.Max(whole.xMin,viewport.xMin), right = Mathf.Min(whole.xMax,viewport.xMax);
            float top = Mathf.Max(whole.yMin,viewport.yMin), bottom = Mathf.Min(whole.yMax,viewport.yMax);
            if (right <= left || bottom <= top) return false;
            destination = new Rect(left-viewport.x,top-viewport.y,right-left,bottom-top);
            uv = new Rect(wholeUv.x+(left-whole.x)/whole.width*wholeUv.width,
                wholeUv.y+(whole.yMax-bottom)/whole.height*wholeUv.height,
                destination.width/whole.width*wholeUv.width,destination.height/whole.height*wholeUv.height);
            return true;
        }
        internal static void ImageGeometry(Rect bounds, Vector2 imageSize, int mode, Vector2 alignment, out Rect destination, out Rect uv)
        {
            alignment = new Vector2(Mathf.Clamp01(alignment.x),Mathf.Clamp01(alignment.y));
            destination = bounds;
            uv = new Rect(0,0,1,1);
            if (mode == 2) return;
            float ratio = mode == 0 ? Mathf.Max(bounds.width/imageSize.x,bounds.height/imageSize.y) : Mathf.Min(bounds.width/imageSize.x,bounds.height/imageSize.y);
            var scaled = imageSize * ratio;
            if (mode == 1)
                destination = new Rect(bounds.x + (bounds.width-scaled.x)*alignment.x,bounds.y + (bounds.height-scaled.y)*alignment.y,scaled.x,scaled.y);
            else
                uv = new Rect((scaled.x-bounds.width)/scaled.x*alignment.x,(scaled.y-bounds.height)/scaled.y*(1-alignment.y),bounds.width/scaled.x,bounds.height/scaled.y);
        }
    }

    internal static class EditorAppearanceLayers
    {
        private static readonly Dictionary<EditorWindow, EditorAppearanceLayer> Layers = new Dictionary<EditorWindow, EditorAppearanceLayer>();
        private static readonly List<EditorWindow> ClosedWindows = new List<EditorWindow>();
        private static EditorWindow priorFocus, priorHover;
        private static bool active;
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
            foreach (var layer in Layers.Values) layer.RemoveFromHierarchy();
            Layers.Clear();
            priorFocus = null; priorHover = null;
        }
        internal static void Refresh()
        {
            if (!active) return;
            Prune();
            if (WorkspaceSettings.Personal.appearanceScope != WorkspaceAppearanceScope.EditorWindows)
            {
                foreach (var layer in Layers.Values) layer.RemoveFromHierarchy();
                Layers.Clear();
                return;
            }
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>()) Attach(window);
            foreach (var layer in Layers.Values) layer.MarkDirtyRepaint();
        }
        private static void FollowWindows()
        {
            if (WorkspaceSettings.Personal.appearanceScope != WorkspaceAppearanceScope.EditorWindows) return;
            var canvas = EditorGUIUtility.GetMainWindowPosition();
            foreach (var pair in Layers) if (pair.Key) pair.Value.UpdateGeometry(canvas,pair.Key.position);
            var focus = EditorWindow.focusedWindow;
            var hover = EditorWindow.mouseOverWindow;
            if (focus != priorFocus || NeedsAttach(focus)) { priorFocus = focus; Prune(); Attach(focus); }
            if (hover != priorHover || NeedsAttach(hover)) { priorHover = hover; Prune(); Attach(hover); }
        }
        private static bool NeedsAttach(EditorWindow window)
        {
            if (!window || ExcludedWindowType(window.GetType())) return false;
            if (!Layers.TryGetValue(window,out var layer)) return true;
            var root = window.rootVisualElement;
            return layer.parent != root || root.childCount == 0 || root[root.childCount-1] != layer;
        }
        private static void Prune()
        {
            foreach (var pair in Layers) if (!pair.Key) ClosedWindows.Add(pair.Key);
            foreach (var window in ClosedWindows) { Layers[window].RemoveFromHierarchy(); Layers.Remove(window); }
            ClosedWindows.Clear();
        }
        internal static bool ExcludedWindowType(System.Type type)
        {
            if (typeof(WorkspaceWindow).IsAssignableFrom(type) || typeof(SceneView).IsAssignableFrom(type)) return true;
            for (var current = type; current != null && current != typeof(EditorWindow); current = current.BaseType)
                if (current.FullName == "UnityEditor.GameView" || current.FullName == "UnityEditor.PlayModeView" || current.FullName == "network.alicelab.unityutils.editor.window.UnityUtilsWindow") return true;
            return false;
        }
        internal static void Attach(EditorWindow window)
        {
            if (!window || ExcludedWindowType(window.GetType()) || !active) return;
            var root = window.rootVisualElement;
            if (!Layers.TryGetValue(window,out var layer))
            {
                layer = new EditorAppearanceLayer();
                Layers.Add(window,layer);
            }
            if (layer.parent != root) root.Add(layer);
            layer.BringToFront();
            layer.MarkDirtyRepaint();
        }
    }
}
