using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using network.alicelab.unityutils.workspace;
using UnityEditor.UIElements;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;

namespace network.alicelab.unityutils.editor.window
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils.editor.window", "network.alice-lab.avatar-utils.editor", "AvatarUtilsWindow")]
    public sealed class UnityUtilsWindow : EditorWindow
    {
        [SerializeField] private GameObject avatarRoot;
        [SerializeField] private string selectedModule = "network.alice-lab.unity-utils.dashboard";

        [MenuItem("Tools/Alice Avatar Utils/Open")]
        public static void Open() => GetWindow<UnityUtilsWindow>("Alice Avatar Utils");
        private void OnEnable()
        {
            Selection.selectionChanged += SelectionChanged;
            if (avatarRoot == null) SelectionChanged();
        }
        private void OnDisable() => Selection.selectionChanged -= SelectionChanged;
        private void SelectionChanged()
        {
            var descriptors = AvatarContextBuilder.FindDescriptors(Selection.activeGameObject);
            if (descriptors.Count != 1) return;
            avatarRoot = descriptors[0].gameObject;
            CreateGUI();
        }

        private void CreateGUI()
        {
            rootVisualElement.Clear();
            var toolbar = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var avatarField = new ObjectField("対象アバター") { objectType = typeof(GameObject), allowSceneObjects = true, value = avatarRoot };
            avatarField.style.flexGrow = 1;
            avatarField.RegisterValueChangedCallback(evt => { avatarRoot = evt.newValue as GameObject; CreateGUI(); });
            toolbar.Add(avatarField);
            toolbar.Add(new Button(() => { ModuleRegistry.Refresh(); CreateGUI(); }) { text = "更新" });
            toolbar.Add(new Button(WorkspaceWindow.Open) { text = "作業環境" });
            rootVisualElement.Add(toolbar);
            var descriptors = AvatarContextBuilder.FindDescriptors(avatarRoot);
            var avatar = descriptors.Count == 1 ? AvatarContextBuilder.Build(descriptors[0]) : null;
            if (avatar == null)
                rootVisualElement.Add(new HelpBox("Avatar Descriptorのあるアバターを指定してください。作業環境はアバター未選択でも利用できます。", HelpBoxMessageType.Info));
            var body = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };
            var navigation = new ScrollView { style = { width = 180 } };
            var content = new ScrollView { style = { flexGrow = 1, paddingLeft = 12 } };
            var context = new AvatarToolModuleContext(avatar, new AvatarAnalyzerRunner().Analyze(avatar), CreateGUI);
            var modules = ModuleRegistry.Modules;
            foreach (var module in modules)
            {
                var button = new Button(() => { selectedModule = module.Id; CreateGUI(); }) { text = module.DisplayName };
                button.SetEnabled(module.IsAvailable(avatar));
                navigation.Add(button);
            }
            var active = modules.FirstOrDefault(module => module.Id == selectedModule);
            if (active != null && active.IsAvailable(avatar)) content.Add(active.CreateGUI(context));
            body.Add(navigation);
            body.Add(content);
            rootVisualElement.Add(body);
        }
    }
}
