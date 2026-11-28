using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using network.alicelab.unityutils.editor;

namespace network.alicelab.unityutils.editor.api
{
    public enum AvatarToolCategory { Core, Diagnostics, Modification, Optimization, Utility, Extension }
    public enum IssueSeverity { Info, Suggestion, Warning, Error }
    public enum FixRisk { Safe, Moderate, Destructive }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AvatarToolModuleAttribute : Attribute
    {
        public string Id { get; }
        public AvatarToolModuleAttribute(string id) => Id = id;
    }

    public interface IAvatarToolModule
    {
        string Id { get; }
        string DisplayName { get; }
        string Description { get; }
        int Order { get; }
        AvatarToolCategory Category { get; }
        bool IsAvailable(AvatarContext context);
        VisualElement CreateGUI(AvatarToolModuleContext context);
    }

    public interface IAvatarAnalyzer
    {
        string Id { get; }
        IEnumerable<AvatarIssue> Analyze(AvatarContext context);
    }

    public interface IAvatarFixAction
    {
        string Label { get; }
        FixRisk Risk { get; }
        void Execute();
    }

    public interface IAvatarRecommendationProvider
    {
        IEnumerable<AvatarRecommendation> Analyze(AvatarContext context);
    }

    public sealed class AvatarRecommendation
    {
        public string Title;
        public string Description;
        public string ModuleId;
    }

    public sealed class AvatarIssue
    {
        public string Id;
        public string Title;
        public string Description;
        public IssueSeverity Severity;
        public UnityEngine.Object Target;
        public string ModuleId;
        public IAvatarFixAction FixAction;
    }
}
