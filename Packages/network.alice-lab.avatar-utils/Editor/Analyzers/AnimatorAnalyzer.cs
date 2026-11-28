using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using network.alicelab.unityutils.editor.api;
using network.alicelab.unityutils.editor.diagnostics;

namespace network.alicelab.unityutils.editor.analyzers
{
    public sealed class AnimatorAnalyzer : IAvatarAnalyzer
    {
        public string Id => "network.alice-lab.unity-utils.animator";
        public IEnumerable<AvatarIssue> Analyze(AvatarContext context)
        {
            var checkedControllers = new HashSet<RuntimeAnimatorController>();
            foreach (var runtime in context.AnimatorControllers)
            {
                var source = runtime;
                while (source is AnimatorOverrideController overrides && checkedControllers.Add(source))
                    source = overrides.runtimeAnimatorController;
                if (!(source is AnimatorController controller) || !checkedControllers.Add(controller)) continue;
                if (controller.layers.Length == 0) yield return Issue("empty-controller", "空のAnimator Controller", $"{controller.name} にLayerがありません。", IssueSeverity.Warning, controller);
                var parameters = controller.parameters.ToLookup(p => p.name);
                foreach (var group in parameters.Where(group => group.Count() > 1))
                    yield return Issue("duplicate-parameter." + group.Key, "重複Animator Parameter", $"{controller.name} / Parameters / '{group.Key}' が重複しています。", IssueSeverity.Warning, controller);
                foreach (var layer in controller.layers)
                {
                    if (layer.syncedLayerIndex >= 0) continue;
                    string layerPath = $"{controller.name}/{layer.name}";
                    if (layer.stateMachine == null)
                    {
                        yield return Issue("missing-machine." + layer.name, "LayerのStateMachineが未設定", layerPath, IssueSeverity.Warning, controller);
                        continue;
                    }
                    var states = new List<(AnimatorState State, string Path)>();
                    var visited = new HashSet<AnimatorStateMachine>();
                    foreach (var issue in Inspect(layer.stateMachine, layerPath)) yield return issue;
                    var on = states.FirstOrDefault(s => s.State.writeDefaultValues);
                    var off = states.FirstOrDefault(s => !s.State.writeDefaultValues);
                    if (on.State != null && off.State != null)
                        yield return Issue("mixed-write-defaults", "Write Defaultsの混在",
                            $"同じLayerに異なる設定があります。ON: {on.Path} / OFF: {off.Path}。両Stateの Write Defaults を確認してください。", IssueSeverity.Warning, off.State);

                    IEnumerable<AvatarIssue> Inspect(AnimatorStateMachine machine, string path)
                    {
                        if (!visited.Add(machine)) yield break;
                        var children = machine.stateMachines;
                        var direct = machine.states;
                        if (direct.Length == 0 && children.Length == 0)
                            yield return Issue("empty-machine", machine == layer.stateMachine ? "空のAnimator Layer" : "空のサブStateMachine", $"{path} にStateがありません。", IssueSeverity.Warning, machine);
                        if (direct.Length > 0 && machine.defaultState == null)
                            yield return Issue("missing-default", "Default Stateが未設定", $"{path} / Entry のDefault Stateを確認してください。", IssueSeverity.Warning, machine);
                        foreach (var issue in Transitions(machine.entryTransitions, path + "/Entry", machine, parameters)) yield return issue;
                        foreach (var issue in Transitions(machine.anyStateTransitions, path + "/Any State", machine, parameters)) yield return issue;
                        for (int i = 0; i < direct.Length; i++)
                        {
                            var state = direct[i].state;
                            if (state == null)
                            {
                                yield return Issue("missing-state." + i, "State参照が未設定", $"{path} / States[{i}]", IssueSeverity.Error, machine);
                                continue;
                            }
                            string statePath = path + "/" + state.name;
                            states.Add((state, statePath));
                            foreach (var issue in Transitions(state.transitions, statePath, state, parameters)) yield return issue;
                        }
                        for (int i = 0; i < children.Length; i++)
                        {
                            var child = children[i].stateMachine;
                            if (child == null)
                            {
                                yield return Issue("missing-child." + i, "サブStateMachine参照が未設定", $"{path} / StateMachines[{i}]", IssueSeverity.Error, machine);
                                continue;
                            }
                            string childPath = path + "/" + child.name;
                            foreach (var issue in Transitions(machine.GetStateMachineTransitions(child), childPath, child, parameters)) yield return issue;
                            foreach (var issue in Inspect(child, childPath)) yield return issue;
                        }
                    }
                }
            }
        }

        private static IEnumerable<AvatarIssue> Transitions(AnimatorTransitionBase[] transitions, string path, Object owner,
            ILookup<string, AnimatorControllerParameter> parameters)
        {
            for (int i = 0; i < transitions.Length; i++)
            {
                var transition = transitions[i];
                string location = $"{path} / Transitions[{i}]";
                if (transition == null || (!transition.isExit && transition.destinationState == null && transition.destinationStateMachine == null))
                    yield return Issue("missing-transition." + location, "Transitionの参照先が未設定", location + " の遷移先を確認してください。",
                        IssueSeverity.Error, transition != null ? (Object)transition : owner);
                if (transition == null) continue;
                var conditions = transition.conditions;
                for (int c = 0; c < conditions.Length; c++)
                    if (!parameters.Contains(conditions[c].parameter))
                        yield return Issue("condition." + c, "TransitionのParameterが未定義",
                            $"{location} / Conditions[{c}] の '{conditions[c].parameter}' をControllerのParametersと照合してください。", IssueSeverity.Warning, transition);
            }
        }

        private static AvatarIssue Issue(string suffix, string title, string description, IssueSeverity severity, Object target) => new AvatarIssue
        {
            Id = "network.alice-lab.unity-utils.animator." + suffix + "." + target.GetInstanceID(), Title = title, Description = description,
            Severity = severity, Target = target, ModuleId = "animator", FixAction = new SelectObjectAction(target)
        };
    }
}
