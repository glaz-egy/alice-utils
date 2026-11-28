using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;

namespace network.alicelab.unityutils.editor.analyzers
{
    public sealed class MaterialAnalyzer : IAvatarAnalyzer
    {
        public string Id => "network.alice-lab.unity-utils.materials";
        public IEnumerable<AvatarIssue> Analyze(AvatarContext context)
        {
            foreach (var material in context.Materials)
            {
                if (material.shader == null) yield return Issue("missing-shader", "Shaderが見つかりません", $"{material.name} のShader参照が失われています。", IssueSeverity.Error, material);
                foreach (var property in material.GetTexturePropertyNames())
                    if (material.GetTexture(property) == null) yield return Issue("missing-texture", "Textureが未設定", $"{material.name} の '{property}' にTextureが設定されていません。", IssueSeverity.Info, material);
            }
            foreach (var group in context.Materials.GroupBy(MaterialSignature).Where(group => group.Count() > 1))
            {
                var candidates = string.Join(", ", group.Select(material => material.name));
                yield return Issue("identical-candidate", "同じShader・Texture構成のMaterial候補", $"候補: {candidates}。色・数値・Keywordなどの一致は検査していません。統合する場合は各設定を確認してください。", IssueSeverity.Suggestion, group.First());
            }
        }

        private static string MaterialSignature(Material material) => material.shader.name + "|" + string.Join("|", material.GetTexturePropertyNames().OrderBy(name => name).Select(name => material.GetTexture(name)?.GetInstanceID().ToString() ?? "null"));
        private static AvatarIssue Issue(string suffix, string title, string description, IssueSeverity severity, Object target) => new AvatarIssue
        {
            Id = "network.alice-lab.unity-utils.materials." + suffix + "." + target.GetInstanceID(), Title = title, Description = description,
            Severity = severity, Target = target, ModuleId = "materials", FixAction = new SelectObjectAction(target)
        };
    }
}
