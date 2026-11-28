using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;

namespace network.alicelab.unityutils.editor.analyzers
{
    public sealed class ExpressionAnalyzer : IAvatarAnalyzer
    {
        public string Id => "network.alice-lab.unity-utils.expressions";
        public IEnumerable<AvatarIssue> Analyze(AvatarContext context)
        {
            var menu = context.ExpressionsMenu as VRCExpressionsMenu;
            var parameters = context.ExpressionParameters as VRCExpressionParameters;
            if (parameters == null)
            {
                if (menu != null)
                    yield return Issue("missing-parameters", "Expression Parameters未設定",
                        "Menuが参照するExpression ParametersをDescriptorに設定してください。", IssueSeverity.Warning, context.Descriptor);
                yield break;
            }

            var definitions = (parameters.parameters ?? System.Array.Empty<VRCExpressionParameters.Parameter>())
                .Where(p => p != null && !string.IsNullOrEmpty(p.name)).ToLookup(p => p.name);
            foreach (var group in definitions.Where(group => group.Count() > 1))
                yield return Issue("duplicate-parameter." + group.Key, "重複Expression Parameter",
                    $"Expression Parameters に '{group.Key}' が重複しています。", IssueSeverity.Warning, parameters);

            if (menu == null)
                yield return Issue("missing-menu", "Expression Menu未設定", "Expression Parametersは設定されていますがExpression Menuが未設定です。", IssueSeverity.Warning, context.Descriptor);
            else
                foreach (var issue in CheckMenu(menu, "", new HashSet<VRCExpressionsMenu>(), definitions))
                    yield return issue;

            int cost = parameters.CalcTotalCost();
            if (cost > VRCExpressionParameters.MAX_PARAMETER_COST)
                yield return Issue("parameter-cost", "同期Parameterの上限超過",
                    $"{cost} / {VRCExpressionParameters.MAX_PARAMETER_COST} bit", IssueSeverity.Error, parameters);

            var descriptor = context.Descriptor as VRCAvatarDescriptor;
            if (descriptor == null || !descriptor.customizeAnimationLayers || descriptor.baseAnimationLayers == null) yield break;
            foreach (var layer in descriptor.baseAnimationLayers)
            {
                if (layer.type != VRCAvatarDescriptor.AnimLayerType.FX || layer.isDefault) continue;
                var runtime = layer.animatorController;
                while (runtime is AnimatorOverrideController overrides) runtime = overrides.runtimeAnimatorController;
                if (!(runtime is AnimatorController fx)) continue;
                foreach (var fxParameter in fx.parameters)
                {
                    var definition = definitions[fxParameter.name].FirstOrDefault();
                    if (definition == null || definition.valueType.ToString() == fxParameter.type.ToString()) continue;
                    yield return Issue("fx-type." + fxParameter.name, "FX Parameterの型不一致",
                        $"'{fxParameter.name}' は {parameters.name} で {definition.valueType}、FX の {fx.name} で {fxParameter.type} です。",
                        IssueSeverity.Warning, fx);
                }
            }
        }

        private static IEnumerable<AvatarIssue> CheckMenu(VRCExpressionsMenu menu, string parentPath,
            HashSet<VRCExpressionsMenu> visited, ILookup<string, VRCExpressionParameters.Parameter> definitions)
        {
            if (!visited.Add(menu) || menu.controls == null) yield break;
            for (int index = 0; index < menu.controls.Count; index++)
            {
                var control = menu.controls[index];
                if (control == null) continue;
                var label = string.IsNullOrEmpty(control.name) ? $"Control {index + 1}" : control.name;
                var path = string.IsNullOrEmpty(parentPath) ? label : parentPath + " > " + label;
                var references = new[] { control.parameter }.Concat(control.subParameters ?? System.Array.Empty<VRCExpressionsMenu.Control.Parameter>());
                foreach (var name in references.Where(p => p != null).Select(p => p.name).Distinct())
                {
                    if (string.IsNullOrEmpty(name) || definitions.Contains(name)) continue;
                    yield return Issue($"undefined.{index}.{name}", "MenuのParameterが未定義",
                        $"{path} が参照する '{name}' がExpression Parametersにありません。Menu「{menu.name}」の参照名を確認してください。",
                        IssueSeverity.Warning, menu);
                }
                if (control.type == VRCExpressionsMenu.Control.ControlType.SubMenu && control.subMenu != null)
                    foreach (var issue in CheckMenu(control.subMenu, path, visited, definitions))
                        yield return issue;
            }
        }

        private static AvatarIssue Issue(string suffix, string title, string description, IssueSeverity severity, Object target) => new AvatarIssue
        {
            Id = "network.alice-lab.unity-utils.expressions." + suffix + "." + target.GetInstanceID(), Title = title, Description = description,
            Severity = severity, Target = target, ModuleId = "expressions", FixAction = new SelectObjectAction(target)
        };
    }
}
