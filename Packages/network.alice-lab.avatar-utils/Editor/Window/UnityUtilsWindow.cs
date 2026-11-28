using System;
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
        private const string WindowTitle = "Alice Avatar Utils";
        [SerializeField] private GameObject avatarRoot;
        [SerializeField] private string selectedModule = "network.alice-lab.unity-utils.dashboard";
        private ObjectField avatarField;
        private ScrollView navigation;
        private ScrollView content;
        private AvatarToolModuleContext moduleContext;
        private bool darkSkin;

        [MenuItem("Tools/Alice Avatar Utils/Open")]
        public static void Open() => GetWindow<UnityUtilsWindow>(WindowTitle);

        private void OnEnable()
        {
            minSize = WorkspaceWindow.MinimumSize;
            titleContent = new GUIContent(WindowTitle);
            Selection.selectionChanged += SelectionChanged;
            if (avatarRoot == null) SelectionChanged();
        }

        private void OnDisable() => Selection.selectionChanged -= SelectionChanged;

        private void OnInspectorUpdate()
        {
            if (content != null && darkSkin != EditorGUIUtility.isProSkin) CreateGUI();
        }

        private void SelectionChanged()
        {
            var descriptors = AvatarContextBuilder.FindDescriptors(Selection.activeGameObject);
            if (descriptors.Count != 1) return;
            avatarRoot = descriptors[0].gameObject;
            if (avatarField == null) return;
            avatarField.SetValueWithoutNotify(avatarRoot);
            RefreshAvatar();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            darkSkin = EditorGUIUtility.isProSkin;
            root.style.backgroundColor = WorkspaceWindow.BackgroundColor(darkSkin);
            root.Add(CreateHeader());

            var body = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1, minHeight = 0 } };
            var sidebar = new VisualElement { style =
            {
                width = WorkspaceWindow.NavigationWidth, flexShrink = 0,
                backgroundColor = WorkspaceWindow.NavigationColor(darkSkin)
            } };
            sidebar.Add(new Label(WorkspaceText.Get("workspaceFeatures")) { style =
            {
                fontSize = 10, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 14, marginLeft = 14, marginBottom = 4
            } });
            navigation = new ScrollView { name = "avatar-navigation", style = { flexGrow = 1, minHeight = 0 } };
            sidebar.Add(navigation);
            body.Add(sidebar);

            content = new ScrollView { name = "avatar-content", style = { flexGrow = 1, minWidth = 0, minHeight = 0 } };
            content.contentContainer.style.paddingLeft = WorkspaceWindow.ContentInset;
            content.contentContainer.style.paddingRight = WorkspaceWindow.ContentInset;
            content.contentContainer.style.paddingTop = WorkspaceWindow.ContentTop;
            content.contentContainer.style.paddingBottom = WorkspaceWindow.ContentTop;
            body.Add(content);
            root.Add(body);
            RefreshAvatar();
        }

        private VisualElement CreateHeader()
        {
            var header = new VisualElement { name = "avatar-header", style =
            {
                height = WorkspaceWindow.HeaderHeight + 1, flexShrink = 0,
                flexDirection = FlexDirection.Row, alignItems = Align.Center,
                paddingLeft = 22, paddingRight = WorkspaceWindow.ContentInset,
                borderBottomWidth = 1, borderBottomColor = WorkspaceWindow.SeparatorColor(darkSkin)
            } };
            var heading = new VisualElement { style = { flexGrow = 1 } };
            heading.Add(new Label(WindowTitle) { style = { fontSize = 10 } });
            heading.Add(new Label("アバター") { style = { fontSize = WorkspaceWindow.TitleSize, unityFontStyleAndWeight = FontStyle.Bold } });
            header.Add(heading);
            var controls = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, width = Length.Percent(62) } };
            avatarField = new ObjectField("対象アバター") { objectType = typeof(GameObject), allowSceneObjects = true, value = avatarRoot };
            avatarField.style.flexGrow = 1;
            avatarField.style.minWidth = 0;
            avatarField.labelElement.style.minWidth = 0;
            avatarField.labelElement.style.width = StyleKeyword.Auto;
            avatarField.RegisterValueChangedCallback(evt => { avatarRoot = evt.newValue as GameObject; RefreshAvatar(); });
            controls.Add(avatarField);
            controls.Add(new Button(() => { ModuleRegistry.Refresh(); RefreshAvatar(); }) { text = "更新", style = { height = 26, flexShrink = 0 } });
            controls.Add(new Button(WorkspaceWindow.Open) { text = WorkspaceText.Get("title"), style = { height = 26, flexShrink = 0 } });
            header.Add(controls);
            return header;
        }

        private void RefreshAvatar()
        {
            UpdateContext();
            var modules = ModuleRegistry.Modules;
            var active = modules.FirstOrDefault(module => module.Id == selectedModule) ?? modules.FirstOrDefault();
            if (active != null) selectedModule = active.Id;
            navigation.Clear();
            foreach (var module in modules) navigation.Add(CreateNavigationButton(module));
            ShowPage(active);
        }

        private void UpdateContext()
        {
            var descriptors = AvatarContextBuilder.FindDescriptors(avatarRoot);
            var avatar = descriptors.Count == 1 ? AvatarContextBuilder.Build(descriptors[0]) : null;
            moduleContext = new AvatarToolModuleContext(avatar, new AvatarAnalyzerRunner().Analyze(avatar), RefreshAvatar);
        }

        private Button CreateNavigationButton(IAvatarToolModule module)
        {
            var button = new Button(() => SelectModule(module)) { name = module.Id, text = module.DisplayName, userData = module };
            button.style.height = WorkspaceWindow.NavigationRowHeight;
            button.style.flexShrink = 0;
            button.style.fontSize = 12;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.overflow = Overflow.Hidden;
            button.style.textOverflow = TextOverflow.Ellipsis;
            button.style.paddingLeft = 11;
            button.style.paddingRight = 8;
            button.style.marginTop = button.style.marginBottom = button.style.marginLeft = button.style.marginRight = 0;
            button.style.borderBottomWidth = button.style.borderRightWidth = button.style.borderTopWidth = 0;
            button.style.borderLeftWidth = 3;
            button.style.borderBottomLeftRadius = button.style.borderBottomRightRadius =
                button.style.borderTopLeftRadius = button.style.borderTopRightRadius = 0;
            button.style.backgroundImage = StyleKeyword.None;
            return button;
        }

        private void SelectModule(IAvatarToolModule module)
        {
            if (selectedModule == module.Id) return;
            selectedModule = module.Id;
            content.scrollOffset = Vector2.zero;
            UpdateContext();
            ShowPage(module);
        }

        private void ShowPage(IAvatarToolModule module)
        {
            bool available = false;
            foreach (var row in navigation.Children())
            {
                bool selected = row.name == selectedModule;
                bool enabled = ((IAvatarToolModule)row.userData).IsAvailable(moduleContext.Avatar);
                row.SetEnabled(enabled);
                if (selected) available = enabled;
                row.style.backgroundColor = selected ? WorkspaceWindow.SelectedNavigationColor(darkSkin) : Color.clear;
                row.style.borderLeftColor = selected ? WorkspaceWindow.NavigationAccent : Color.clear;
            }

            content.Clear();
            if (module == null || !available)
            {
                content.Add(new HelpBox("Avatar Descriptorのあるアバターを指定してください。", HelpBoxMessageType.Info));
                return;
            }
            try { content.Add(module.CreateGUI(moduleContext)); }
            catch (Exception error)
            {
                content.Add(new HelpBox(error.GetBaseException().Message, HelpBoxMessageType.Error));
                Debug.LogException(error);
            }
        }
    }
}
