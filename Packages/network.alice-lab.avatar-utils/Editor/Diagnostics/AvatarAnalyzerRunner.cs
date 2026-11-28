using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using network.alicelab.unityutils.editor.api;

namespace network.alicelab.unityutils.editor.diagnostics
{
    public sealed class AvatarAnalyzerRunner
    {
        public IReadOnlyList<AvatarIssue> Analyze(AvatarContext context)
        {
            if (context == null) return new AvatarIssue[0];
            var results = new List<AvatarIssue>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<IAvatarAnalyzer>())
            {
                if (type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null) continue;
                try
                {
                    results.AddRange(((IAvatarAnalyzer)Activator.CreateInstance(type)).Analyze(context) ?? Enumerable.Empty<AvatarIssue>());
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[AvatarTools] 解析器 '{type.FullName}' は失敗しました: {exception.Message}");
                }
            }
            return results.OrderByDescending(issue => issue.Severity).ThenBy(issue => issue.Title, StringComparer.Ordinal).ToArray();
        }
    }
}
