using network.alicelab.unityutils.editor.api;
using UnityEditor;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.editor.modules
{
    [AvatarToolModule("network.alice-lab.avatar-utils.material-slots")]
    internal sealed class MaterialSlotModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.avatar-utils.material-slots";
        public override string DisplayName => "マテリアルスロット削減";
        public override string Description => "空サブメッシュと同じマテリアルの連続スロットをビルド時に整理";
        public override int Order => 25;
        public override AvatarToolCategory Category => AvatarToolCategory.Optimization;
        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header(DisplayName, "元のMeshを変更せず、ビルド時に空サブメッシュを除去し、同じマテリアルが連続するスロットを結合します。Renderer同士の結合やテクスチャのアトラス化は行いません。");
            root.Add(Text("マテリアルやMeshをアニメーションで操作するRenderer、Meshとスロット数が異なるRenderer、読み取り不可のMeshは維持します。"));
            if (context.Avatar == null) return root;
            var component = context.Avatar.AvatarRoot.GetComponent<AliceMaterialSlotReducer>();
            root.Add(new Button(() =>
            {
                if (component == null) component = Undo.AddComponent<AliceMaterialSlotReducer>(context.Avatar.AvatarRoot);
                context.Select(component);
                context.Refresh();
            }) { text = component == null ? "スロット削減を有効にする" : "スロット削減の設定を開く" });
            return root;
        }
    }
}
