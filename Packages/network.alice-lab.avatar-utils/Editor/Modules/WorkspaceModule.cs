using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.workspace;
using UnityEngine.UIElements;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor.modules
{
    public sealed class ModuleCatalogFeature : IWorkspaceReadOnlyPage
    {
        public string Id => "modules";
        public string DisplayName => "拡張モジュール";
        public void Start() { }
        public void Stop() { }
        public void DrawSettings()
        {
            EditorGUILayout.HelpBox("導入済みのモジュールで使える機能を表示します。設定や実行は各モジュールの専用画面・Inspectorで行ってください。",MessageType.Info);
            if (GUILayout.Button("一覧を更新")) ModuleRegistry.Refresh();
            foreach (var module in ModuleRegistry.Modules.Where(IsFunctionalModule))
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    bool texture = module.Id == "network.alice-lab.unity-utils.texture";
                    EditorGUILayout.LabelField(texture ? "Texture Compression" : module.DisplayName,EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(texture ? "テクスチャの圧縮設定。Alice Texture CompressorのInspectorで設定します。" : module.Description,EditorStyles.wordWrappedLabel);
                }
            if (!ModuleRegistry.Modules.Any(module => module.Category == AvatarToolCategory.Extension))
                EditorGUILayout.LabelField("追加の拡張モジュールは導入されていません。",EditorStyles.wordWrappedLabel);
        }
        public static bool IsFunctionalModule(IAvatarToolModule module) =>
            module.Category == AvatarToolCategory.Extension || module.Category == AvatarToolCategory.Optimization;
    }
    public sealed class WorkspaceModule : IAvatarToolModule
    {
        public string Id => "network.alice-lab.unity-utils.workspace";
        public string DisplayName => WorkspaceText.Get("title");
        public string Description => "Hierarchy / Project / Assets History / Appearance";
        public int Order => 110;
        public AvatarToolCategory Category => AvatarToolCategory.Utility;
        public bool IsAvailable(AvatarContext context) => true;
        public VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = new VisualElement();
            root.Add(new Label(WorkspaceText.Get("workspaceDescription")));
            root.Add(new Button(WorkspaceWindow.Open) { text = WorkspaceText.Get("workspaceOpen") });
            return root;
        }
    }
}
