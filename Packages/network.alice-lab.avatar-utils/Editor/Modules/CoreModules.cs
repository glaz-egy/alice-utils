using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.services;
using network.alicelab.unityutils.workspace;

namespace network.alicelab.unityutils.editor.modules
{
    internal abstract class CoreModuleBase : IAvatarToolModule
    {
        public abstract string Id { get; }
        public abstract string DisplayName { get; }
        public abstract string Description { get; }
        public abstract int Order { get; }
        public virtual AvatarToolCategory Category => AvatarToolCategory.Core;
        public virtual bool IsAvailable(AvatarContext context) => context != null;
        public abstract VisualElement CreateGUI(AvatarToolModuleContext context);
        protected static Label Text(string value) => new Label(value) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 6 } };
        protected static VisualElement Header(string title, string description) => new AvatarModulePage(title, description);
    }

    internal sealed class AvatarModulePage : VisualElement
    {
        private readonly VisualElement card;
        public override VisualElement contentContainer => card;

        internal AvatarModulePage(string title, string description)
        {
            hierarchy.Add(new Label(title) { style =
            {
                unityFontStyleAndWeight = FontStyle.Bold, fontSize = WorkspaceWindow.PageTitleSize, marginBottom = 4
            } });
            hierarchy.Add(new Label(description) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 12 } });
            var padding = WorkspaceWindow.CardPadding;
            var border = WorkspaceWindow.SeparatorColor(EditorGUIUtility.isProSkin);
            card = new VisualElement { name = "avatar-page-card", style =
            {
                backgroundColor = WorkspaceWindow.NavigationColor(EditorGUIUtility.isProSkin),
                paddingLeft = padding.left, paddingRight = padding.right,
                paddingTop = padding.top, paddingBottom = padding.bottom,
                borderLeftWidth = 1, borderRightWidth = 1, borderTopWidth = 1, borderBottomWidth = 1,
                borderLeftColor = border, borderRightColor = border, borderTopColor = border, borderBottomColor = border,
                borderTopLeftRadius = 3, borderTopRightRadius = 3, borderBottomLeftRadius = 3, borderBottomRightRadius = 3
            } };
            hierarchy.Add(card);
        }
    }

    [AvatarToolModule("network.alice-lab.unity-utils.dashboard")]
    internal sealed class DashboardModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.unity-utils.dashboard";
        public override string DisplayName => "ダッシュボード";
        public override string Description => "選択中アバターの概要と診断結果";
        public override int Order => 0;
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header("ダッシュボード", "編集シーンのアバターを集計した参考値です。VRChatのPerformance Rankやビルド後の結果とは異なります。");
            if (context.Avatar == null) { root.Add(Text("対象アバターを選択してください。")); return root; }
            var errors = context.Issues.Count(issue => issue.Severity == IssueSeverity.Error);
            var warnings = context.Issues.Count(issue => issue.Severity == IssueSeverity.Warning);
            var suggestions = context.Issues.Count(issue => issue.Severity == IssueSeverity.Suggestion);
            root.Add(Text($"{context.Avatar.AvatarRoot.name}\nエラー {errors} / 警告 {warnings} / 提案 {suggestions}"));
            root.Add(Text($"Skinned Meshes: {context.Avatar.SkinnedMeshes.Count}\nTriangles: {context.Avatar.TriangleCount:N0}\nMaterial Slots: {context.Avatar.Renderers.Sum(renderer => renderer.sharedMaterials.Length)}\nTextures: {context.Avatar.Textures.Count}\nPhysBones: {context.Avatar.PhysBones.Count}\nPhysBone Colliders: {context.Avatar.PhysBoneColliders.Count}\nContacts: {context.Avatar.Contacts.Count}\nConstraints: {context.Avatar.Constraints.Count}\nAnimator Controllers: {context.Avatar.AnimatorControllers.Count}"));
            return root;
        }
    }

    [AvatarToolModule("network.alice-lab.unity-utils.diagnostics")]
    internal sealed class DiagnosticsModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.unity-utils.diagnostics";
        public override string DisplayName => "診断";
        public override string Description => "参照・PhysBone・Animator・Expression・Materialを確認";
        public override int Order => 10;
        public override AvatarToolCategory Category => AvatarToolCategory.Diagnostics;
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header("診断", "検出した項目の対象を選択し、Inspectorで設定を確認できます。自動修正は行いません。");
            if (context.Avatar == null) { root.Add(Text("対象アバターを選択してください。")); return root; }
            if (context.Issues.Count == 0) { root.Add(Text("現在の検査範囲では問題は検出されませんでした。")); return root; }
            foreach (var issue in context.Issues)
            {
                var row = new VisualElement { style = { marginBottom = 8, paddingLeft = 8, paddingTop = 6, paddingBottom = 6, borderBottomWidth = 1, borderBottomColor = WorkspaceWindow.SeparatorColor(EditorGUIUtility.isProSkin) } };
                row.Add(new Label($"[{issue.Severity}] {issue.Title}") { style = { unityFontStyleAndWeight = FontStyle.Bold } });
                row.Add(Text(issue.Description));
                if (issue.Target != null) row.Add(new Button(() => context.Select(issue.Target)) { text = "対象を選択" });
                root.Add(row);
            }
            return root;
        }
    }

    [AvatarToolModule("network.alice-lab.unity-utils.texture")]
    internal sealed class TextureModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.unity-utils.texture";
        public override string DisplayName => "Texture";
        public override string Description => "ATC Alice Texture Compressorへの入口";
        public override int Order => 20;
        public override AvatarToolCategory Category => AvatarToolCategory.Optimization;
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header("Texture Compressor", "ATCはNDMFビルド中のみTextureを置換し、元Assetを変更しません。");
            if (context.Avatar == null) { root.Add(Text("対象アバターを選択してください。")); return root; }
            var component = context.Avatar.AvatarRoot.GetComponent<AliceTextureCompressor>();
            if (component == null) root.Add(new Button(() => { component = Undo.AddComponent<AliceTextureCompressor>(context.Avatar.AvatarRoot); Selection.activeObject = component; }) { text = "ATCをアバタールートへ追加" });
            else root.Add(new Button(() => context.Select(component)) { text = "ATC設定を開く" });
            return root;
        }
    }

    [AvatarToolModule("network.alice-lab.unity-utils.extensions")]
    internal sealed class ExtensionsModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.unity-utils.extensions";
        public override string DisplayName => "Extensions";
        public override string Description => "導入済みの外部Extension";
        public override int Order => 100;
        public override AvatarToolCategory Category => AvatarToolCategory.Utility;
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header("Extensions", "導入済みの拡張を表示します。選択中のアバターで利用できる機能はサイドバーから開けます。");
            foreach (var module in ModuleRegistry.Modules.Where(module => module.Category == AvatarToolCategory.Extension)) root.Add(Text($"{module.DisplayName}\n{module.Description}"));
            if (!ModuleRegistry.LoadErrors.Any()) return root;
            root.Add(new HelpBox("一部Extensionを読み込めませんでした。Consoleと詳細情報を確認してください。", HelpBoxMessageType.Warning));
            foreach (var error in ModuleRegistry.LoadErrors) root.Add(Text(error));
            return root;
        }
    }
}
