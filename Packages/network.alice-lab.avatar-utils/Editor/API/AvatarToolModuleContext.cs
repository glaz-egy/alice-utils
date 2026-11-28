using System;
using System.Collections.Generic;
using UnityEditor;
using network.alicelab.unityutils.editor;

namespace network.alicelab.unityutils.editor.api
{
    public sealed class AvatarToolModuleContext
    {
        public AvatarContext Avatar { get; }
        public IReadOnlyList<AvatarIssue> Issues { get; }
        public Action Refresh { get; }

        internal AvatarToolModuleContext(AvatarContext avatar, IReadOnlyList<AvatarIssue> issues, Action refresh)
        {
            Avatar = avatar;
            Issues = issues;
            Refresh = refresh;
        }

        public void Select(UnityEngine.Object target)
        {
            Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        }
    }
}
