using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace network.alicelab.unityutils.modules
{
    public enum OperationRisk { Safe, Moderate, Destructive }
    public enum OperationUndoMode { Scene, Assets, Mixed }
    public enum OperationStatus { Succeeded, Blocked, Failed, Cancelled, RecoveryRequired }
    public enum SettingsScope { Project, User }
    public enum ModuleLogLevel { Debug, Info, Warning, Error }

    public sealed class AnalysisReport
    {
        public IReadOnlyList<string> Warnings { get; }
        public IReadOnlyList<string> Blockers { get; }
        public IReadOnlyList<string> AffectedAssets { get; }
        public IReadOnlyList<string> EstimatedEffects { get; }
        public AnalysisReport(IEnumerable<string> warnings = null, IEnumerable<string> blockers = null, IEnumerable<string> affectedAssets = null, IEnumerable<string> estimatedEffects = null)
        { Warnings = Copy(warnings); Blockers = Copy(blockers); AffectedAssets = Copy(affectedAssets); EstimatedEffects = Copy(estimatedEffects); }
        internal static IReadOnlyList<T> Copy<T>(IEnumerable<T> values) => Array.AsReadOnly((values ?? Enumerable.Empty<T>()).ToArray());
    }
    public sealed class OperationAnalysis
    {
        public AnalysisReport Report { get; }
        public string InputFingerprint { get; }
        internal string OperationId { get; }
        internal OperationAnalysis(string id, AnalysisReport report, string fingerprint) { OperationId = id; Report = report; InputFingerprint = fingerprint; }
    }
    public class OperationPlan
    {
        public string OperationId { get; }
        public string InputFingerprint { get; }
        public IReadOnlyList<string> TargetGuids { get; }
        public IReadOnlyList<string> ProposedChanges { get; }
        public IReadOnlyList<Object> SceneObjects { get; }
        public IReadOnlyList<string> AffectedAssetPaths { get; }
        public IReadOnlyList<string> OutputPaths { get; }
        public OperationRisk RiskLevel { get; }
        public OperationUndoMode UndoMode { get; }
        public bool RequiresBackup => AffectedAssetPaths.Count > 0;
        public bool RequiresExplicitConfirmation { get; }
        public OperationPlan(string operationId, string inputFingerprint, IEnumerable<string> proposedChanges,
            IEnumerable<Object> sceneObjects = null, IEnumerable<string> affectedAssetPaths = null, IEnumerable<string> outputPaths = null,
            OperationRisk riskLevel = OperationRisk.Safe, OperationUndoMode undoMode = OperationUndoMode.Scene,
            bool requiresExplicitConfirmation = false, IEnumerable<string> targetGuids = null)
        {
            OperationId = operationId; InputFingerprint = inputFingerprint;
            TargetGuids = AnalysisReport.Copy(targetGuids); ProposedChanges = AnalysisReport.Copy(proposedChanges);
            SceneObjects = AnalysisReport.Copy(sceneObjects); AffectedAssetPaths = AnalysisReport.Copy(affectedAssetPaths); OutputPaths = AnalysisReport.Copy(outputPaths);
            RiskLevel = riskLevel; UndoMode = undoMode;
            RequiresExplicitConfirmation = requiresExplicitConfirmation || RequiresBackup || riskLevel == OperationRisk.Destructive;
        }
    }
    public sealed class ValidationResult
    {
        public bool Valid { get; }
        public string Reason { get; }
        public ValidationResult(bool valid, string reason = "") { Valid = valid; Reason = reason; }
        public static ValidationResult Success => new ValidationResult(true);
    }
    public sealed class OperationResult
    {
        public OperationStatus Status { get; }
        public IReadOnlyList<Object> ChangedObjects { get; }
        public IReadOnlyList<string> CreatedAssets { get; }
        public IReadOnlyList<string> Warnings { get; }
        public string ErrorSummary { get; }
        public string RecoveryInstructions { get; }
        public OperationResult(OperationStatus status, IEnumerable<Object> changedObjects = null, IEnumerable<string> createdAssets = null,
            IEnumerable<string> warnings = null, string errorSummary = "", string recoveryInstructions = "")
        { Status = status; ChangedObjects = AnalysisReport.Copy(changedObjects); CreatedAssets = AnalysisReport.Copy(createdAssets); Warnings = AnalysisReport.Copy(warnings); ErrorSummary = errorSummary; RecoveryInstructions = recoveryInstructions; }
    }
    public interface IOperation<TTarget, TPlan> where TPlan : OperationPlan
    {
        string Id { get; }
        string GetFingerprint(TTarget target);
        AnalysisReport Analyze(TTarget target, IProjectContext context);
        TPlan BuildPlan(TTarget target, AnalysisReport analysis, IProjectContext context);
        ValidationResult ValidatePlan(TPlan plan, IProjectContext context);
        OperationResult Execute(TPlan plan, IOperationExecutionContext context);
        ValidationResult Verify(TPlan plan, IProjectContext context);
    }
    public interface IOperationExecutionContext
    {
        void ThrowIfCancellationRequested();
        void ReportProgress(float progress, string message);
        void RecordObject(Object target);
        T AddComponent<T>(GameObject target) where T : Component;
        void RegisterCreatedObject(Object target);
        void CreateAsset(Object asset, string path);
        void WriteAssetBytes(string path, byte[] bytes);
    }
    public interface IOperationService
    {
        OperationAnalysis Analyze<TTarget, TPlan>(IOperation<TTarget, TPlan> operation, TTarget target) where TPlan : OperationPlan;
        TPlan Plan<TTarget, TPlan>(IOperation<TTarget, TPlan> operation, TTarget target, OperationAnalysis analysis) where TPlan : OperationPlan;
        OperationResult Execute<TTarget, TPlan>(IOperation<TTarget, TPlan> operation, TTarget target, TPlan plan, bool confirmed = false, CancellationToken cancellation = default) where TPlan : OperationPlan;
        OperationResult Recover(string backupDirectory, bool confirmed);
    }
    public interface ISettingsService
    {
        T Get<T>(string moduleId, string key, T fallback, SettingsScope scope = SettingsScope.User);
        void Set<T>(string moduleId, string key, T value, SettingsScope scope = SettingsScope.User);
    }
    public interface ILoggingService
    {
        void Write(ModuleLogLevel level, string moduleId, string message, string featureId = "", string operationId = "");
        IReadOnlyList<string> Entries { get; }
    }
    public interface INotificationService
    {
        bool ReportProgress(string title, float progress, string message);
        void ClearProgress();
        void ShowMessage(string title, string message);
    }
    public interface ILocalizationService { string Get(string key); }
    public interface ISelectionContextService { SelectionSnapshot Capture(); }
    public sealed class SelectionSnapshot
    {
        public IReadOnlyList<Object> Objects { get; }
        public IReadOnlyList<string> AssetGuids { get; }
        public SelectionSnapshot(IEnumerable<Object> objects, IEnumerable<string> assetGuids) { Objects = AnalysisReport.Copy(objects); AssetGuids = AnalysisReport.Copy(assetGuids); }
    }
    public static class ModuleServices
    {
        public static IModuleRegistry Registry { get; internal set; }
        public static IProjectContextService Project { get; internal set; }
        public static ICompatibilityService Compatibility { get; internal set; }
        public static ISelectionContextService Selection { get; internal set; }
        public static ISettingsService Settings { get; internal set; }
        public static ILoggingService Logging { get; internal set; }
        public static INotificationService Notifications { get; internal set; }
        public static ILocalizationService Localization { get; internal set; }
        public static IOperationService Operations { get; internal set; }
    }
}
