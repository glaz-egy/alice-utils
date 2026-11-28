using UnityEditor;
using UnityEngine;
using network.alicelab.unityutils.editor.api;

namespace network.alicelab.unityutils.editor.diagnostics
{
    internal sealed class SelectObjectAction : IAvatarFixAction
    {
        private readonly Object _target;
        public string Label => "選択";
        public FixRisk Risk => FixRisk.Safe;
        public SelectObjectAction(Object target) => _target = target;
        public void Execute()
        {
            Selection.activeObject = _target;
            EditorGUIUtility.PingObject(_target);
        }
    }
}
