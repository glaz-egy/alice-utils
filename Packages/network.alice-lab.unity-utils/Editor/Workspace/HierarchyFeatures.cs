using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    internal static class HierarchyTargets
    {
        internal static GameObject[] For(GameObject clicked) => Selection.gameObjects.Contains(clicked) ? Selection.gameObjects : new[] { clicked };
        internal static bool Editable(GameObject obj) => obj && !EditorUtility.IsPersistent(obj) &&
            obj.scene.IsValid() && StageUtility.GetStageHandle(obj) == StageUtility.GetCurrentStageHandle() &&
            (obj.hideFlags & HideFlags.NotEditable) == 0 && !EditorApplication.isPlayingOrWillChangePlaymode;
    }
    public sealed class HierarchyTagsFeature : IWorkspaceFeature
    {
        public string Id => "hierarchyTags";
        public string DisplayName => WorkspaceText.Get("ja_edda01ff101e");
        public void Start() { Stop(); HierarchyLeftGutter.Register(Id, Draw); }
        public void Stop() { HierarchyLeftGutter.Unregister(Id); }
        public void DrawSettings()
        {
            WorkspaceSettings.Personal.confirmTags = EditorGUILayout.Toggle(WorkspaceText.Get("ja_088e50bfead7"), WorkspaceSettings.Personal.confirmTags);
            EditorGUILayout.HelpBox(WorkspaceText.Get("ja_1dea04c61557"), MessageType.Info);
        }
        private static void Draw(int id, Rect row)
        {
            var obj = EditorUtility.InstanceIDToObject(id) as GameObject;
            if (!obj) return;
            var rect = new Rect(row.xMin, row.y, 21, row.height);
            var targets = HierarchyTargets.For(obj);
            bool mixed = targets.Any(x => x && x.tag != obj.tag);
            var label = mixed ? "M" : obj.CompareTag("EditorOnly") ? "E" : obj.CompareTag("Untagged") ? "U" : "-";
            using (new EditorGUI.DisabledScope(!HierarchyTargets.Editable(obj)))
                if (GUI.Button(rect, new GUIContent(label, WorkspaceText.Get("ja_76709733de76")), EditorStyles.miniButton)) Toggle(obj);
        }
        public static void Toggle(GameObject clicked)
        {
            if (!clicked) return;
            var all = HierarchyTargets.For(clicked);
            var targets = all.Where(x => HierarchyTargets.Editable(x) && (x.CompareTag("Untagged") || x.CompareTag("EditorOnly"))).ToArray();
            if (targets.Length == 0) return;
            bool mark = !clicked.CompareTag("EditorOnly");
            if (WorkspaceSettings.Personal.confirmTags && !EditorUtility.DisplayDialog(WorkspaceText.Get("tagTitle"), WorkspaceText.Format("tagDialog", targets.Length, mark ? "EditorOnly" : "Untagged", all.Length - targets.Length), WorkspaceText.Get("apply"), WorkspaceText.Get("cancel"))) return;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Toggle EditorOnly Tag");
            foreach (var obj in targets)
            {
                Undo.RecordObject(obj, "Toggle EditorOnly Tag");
                obj.tag = mark ? "EditorOnly" : "Untagged";
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                EditorSceneManager.MarkSceneDirty(obj.scene);
            }
            Undo.CollapseUndoOperations(group);
            Debug.Log(WorkspaceText.Format("tagResult", targets.Length, all.Length - targets.Length));
            EditorApplication.RepaintHierarchyWindow();
        }
    }
    public sealed class SceneVisibilityFeature : IWorkspaceFeature
    {
        public string Id => "sceneVisibility";
        public string DisplayName => WorkspaceText.Get("ja_f74b8e18700e");
        public void Start() { Stop(); HierarchyLeftGutter.Register(Id, Draw); SceneVisibilityManager.visibilityChanged += Repaint; }
        public void Stop() { HierarchyLeftGutter.Unregister(Id); SceneVisibilityManager.visibilityChanged -= Repaint; }
        private static void Repaint() => EditorApplication.RepaintHierarchyWindow();
        public void DrawSettings()
        {
            WorkspaceSettings.Personal.includeDescendants = EditorGUILayout.Toggle(WorkspaceText.Get("ja_1349b09ee063"), WorkspaceSettings.Personal.includeDescendants);
            EditorGUILayout.HelpBox(WorkspaceText.Get("ja_91b4a136e75d"), MessageType.Info);
        }
        private static void Draw(int id, Rect row)
        {
            var obj = EditorUtility.InstanceIDToObject(id) as GameObject;
            if (!obj) return;
            bool hidden = SceneVisibilityManager.instance.IsHidden(obj);
            using (new EditorGUI.DisabledScope(!HierarchyTargets.Editable(obj)))
                if (GUI.Button(new Rect(row.xMin + 21, row.y, 21, row.height), new GUIContent(hidden ? "H" : "V", WorkspaceText.Get("ja_a5973a5776bb")), EditorStyles.miniButton)) Toggle(obj);
        }
        public static void Toggle(GameObject clicked)
        {
            if (!clicked) return;
            bool hidden = SceneVisibilityManager.instance.IsHidden(clicked);
            foreach (var obj in HierarchyTargets.For(clicked).Where(HierarchyTargets.Editable))
                if (hidden) SceneVisibilityManager.instance.Show(obj, WorkspaceSettings.Personal.includeDescendants);
                else SceneVisibilityManager.instance.Hide(obj, WorkspaceSettings.Personal.includeDescendants);
            Repaint();
        }
    }
}
