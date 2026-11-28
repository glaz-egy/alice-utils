using System.Linq;
using network.alicelab.unityutils.editor.api;
using UnityEditor;
using UnityEngine.UIElements;

namespace network.alicelab.unityutils.editor.modules
{
    [AvatarToolModule("network.alice-lab.avatar-utils.optimization-report")]
    internal sealed class OptimizationReportModule : CoreModuleBase
    {
        public override string Id => "network.alice-lab.avatar-utils.optimization-report";
        public override string DisplayName => "最適化の前後レポート";
        public override string Description => "直近のNDMFビルドで実行したATCとスロット削減の結果";
        public override int Order => 26;
        public override AvatarToolCategory Category => AvatarToolCategory.Optimization;
        public override bool IsAvailable(AvatarContext context) => true;

        public override VisualElement CreateGUI(AvatarToolModuleContext context)
        {
            var root = Header(DisplayName, "このEditorセッションで最後に完了したAliceの最適化処理を表示します。");
            var report = OptimizationReport.Latest();
            if (report == null)
            {
                root.Add(Text("ATCまたはマテリアルスロット削減を設定してNDMFビルドを実行し、「更新」を押してください。"));
                return root;
            }
            root.Add(Text($"{report.Avatar}  ·  {report.Target}  ·  {report.Time}"));
            var textures = new Foldout { text = $"ATC テクスチャ（{report.Textures.Count} 行）", value = true };
            root.Add(textures);
            if (report.Textures.Count == 0)
                textures.Add(Text(report.HasAtc ? "対象のTexture2Dはありません。" : "ATCは未設定です。"));
            else
            {
                textures.Add(Text($"推定GPUメモリ（ミップを含む、共有Textureは一度だけ集計）: {EditorUtility.FormatBytes(report.BeforeBytes)} → {EditorUtility.FormatBytes(report.AfterBytes)}"));
                foreach (var group in report.Textures.GroupBy(row => row.Scope))
                {
                    var scope = new Foldout { text = $"ATC設定: {group.Key}", value = true };
                    textures.Add(scope);
                    foreach (var row in group.OrderBy(row => row.Before.Name))
                    {
                        var name = string.IsNullOrEmpty(row.Before.Name) ? "(無名のTexture)" : row.Before.Name;
                        var output = row.After.Width == 0 ? "対象内の参照なし" : Format(row.After);
                        if (row.After.Width != 0 && row.After.Name != row.Before.Name) name += $" → {row.After.Name}";
                        var entry = Text($"{name}\n{Format(row.Before)} → {output}");
                        entry.tooltip = row.AssetPath;
                        scope.Add(entry);
                    }
                }
            }
            var slots = new Foldout { text = $"マテリアルスロット（合計 {report.Renderers.Sum(row => row.Before - row.After)} 個削減）", value = true };
            root.Add(slots);
            if (report.Renderers.Count == 0)
                slots.Add(Text(report.HasReducer ? "設定の対象階層にRendererがありません。" : "スロット削減は未設定です。"));
            foreach (var row in report.Renderers.OrderBy(row => row.Path))
            {
                string result = $"{row.Before - row.After} 個削減";
                if (row.Before == row.After) result += $"（スキップ: {row.Reason}）";
                slots.Add(Text($"{row.Path}（{row.Type}）\n{row.Before} → {row.After} スロット  ·  {result}"));
            }
            return root;
        }

        private static string Format(OptimizationReport.TextureData data) =>
            $"{data.Width}×{data.Height}  {data.Format}  {EditorUtility.FormatBytes(data.Bytes)}";
    }
}
