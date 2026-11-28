using UnityEngine.UIElements;
using VRC.SDK3.Avatars.ScriptableObjects;
using network.alicelab.unityutils.editor.api;

namespace network.alicelab.unityutils.editor.modules
{
    internal abstract class IssueCategoryModule : CoreModuleBase
    {
        protected abstract string IssueModuleId { get; }
        public override AvatarToolCategory Category => AvatarToolCategory.Diagnostics;
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header(DisplayName, Description);
            if (context.Avatar == null) { root.Add(Text("対象アバターを選択してください。")); return root; }
            foreach (var issue in context.Issues)
            {
                if (issue.ModuleId != IssueModuleId) continue;
                root.Add(new Label($"[{issue.Severity}] {issue.Title}"));
                root.Add(Text(issue.Description));
                if (issue.Target != null) root.Add(new Button(() => context.Select(issue.Target)) { text = "対象を選択" });
            }
            if (root.contentContainer.childCount == 0) root.Add(Text("現在の検査範囲では問題は検出されませんでした。"));
            return root;
        }
    }

    [AvatarToolModule("network.alice-lab.unity-utils.physbone-module")]
    internal sealed class PhysBoneModule : IssueCategoryModule
    {
        public override string Id => "network.alice-lab.unity-utils.physbone-module";
        public override string DisplayName => "PhysBone";
        public override string Description => "PhysBoneのRoot、有効状態、Colliders・Ignore Transformsの要素と参照先を確認";
        public override int Order => 30;
        protected override string IssueModuleId => "physbone";
    }
    [AvatarToolModule("network.alice-lab.unity-utils.animator-module")]
    internal sealed class AnimatorModule : IssueCategoryModule
    {
        public override string Id => "network.alice-lab.unity-utils.animator-module";
        public override string DisplayName => "Animator";
        public override string Description => "サブStateMachineまでたどり、空の階層、Write Defaultsの混在、遷移先と条件のParameterを確認";
        public override int Order => 40;
        protected override string IssueModuleId => "animator";
    }
    [AvatarToolModule("network.alice-lab.unity-utils.expressions-module")]
    internal sealed class ExpressionsModule : IssueCategoryModule
    {
        public override string Id => "network.alice-lab.unity-utils.expressions-module";
        public override string DisplayName => "Expressions";
        public override string Description => "編集シーンのMenu・Parameters・FXの参照と型を確認します。ビルド時に生成される設定は検査対象外です。";
        public override int Order => 50;
        protected override string IssueModuleId => "expressions";
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = base.CreateGUI(context);
            if (context.Avatar?.ExpressionParameters is VRCExpressionParameters parameters)
                root.Insert(0, Text($"同期Parameter使用量: {parameters.CalcTotalCost()} / {VRCExpressionParameters.MAX_PARAMETER_COST} bit"));
            return root;
        }
    }
    [AvatarToolModule("network.alice-lab.unity-utils.materials-module")]
    internal sealed class MaterialsModule : IssueCategoryModule
    {
        public override string Id => "network.alice-lab.unity-utils.materials-module";
        public override string DisplayName => "Materials";
        public override string Description => "Shader欠損、Textureの未設定、ShaderとTexture構成が同じMaterial候補を確認";
        public override int Order => 60;
        protected override string IssueModuleId => "materials";
    }
}
