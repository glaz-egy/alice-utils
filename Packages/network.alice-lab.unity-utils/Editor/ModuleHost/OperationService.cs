using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace network.alicelab.unityutils.modules.editor
{
    [InitializeOnLoad]
    public sealed class OperationService : IOperationService
    {
        private static readonly int MainThreadId;
        private static bool executing;
        private readonly IProjectContextService project;
        private readonly ILoggingService log;
        private readonly INotificationService notifications;
        private readonly Func<bool> canEdit;
        static OperationService() => MainThreadId = Thread.CurrentThread.ManagedThreadId;
        public OperationService(IProjectContextService project, ILoggingService log = null, INotificationService notifications = null, Func<bool> canEdit = null)
        {
            this.project = project; this.log = log ?? new ModuleLoggingService(); this.notifications = notifications ?? new ModuleNotificationService();
            this.canEdit = canEdit ?? (() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating);
        }
        private static void RequireMainThread() { if (Thread.CurrentThread.ManagedThreadId != MainThreadId) throw new InvalidOperationException("Operation PipelineはEditorメインスレッドから使用してください。"); }
        private static string Fingerprint<TTarget,TPlan>(IOperation<TTarget,TPlan> operation, TTarget target) where TPlan : OperationPlan
        {
            string fingerprint = operation.GetFingerprint(target);
            if (string.IsNullOrEmpty(fingerprint)) throw new InvalidOperationException("入力fingerprintが必要です。");
            return fingerprint;
        }
        public OperationAnalysis Analyze<TTarget,TPlan>(IOperation<TTarget,TPlan> operation, TTarget target) where TPlan : OperationPlan
        {
            RequireMainThread();
            string fingerprint = Fingerprint(operation,target);
            var report = operation.Analyze(target, project.Current) ?? throw new InvalidOperationException("Analyze returned null");
            if (Fingerprint(operation,target) != fingerprint) throw new InvalidOperationException("Analyze中に対象が変わりました。再解析してください。");
            return new OperationAnalysis(operation.Id, report, fingerprint);
        }
        public TPlan Plan<TTarget,TPlan>(IOperation<TTarget,TPlan> operation, TTarget target, OperationAnalysis analysis) where TPlan : OperationPlan
        {
            RequireMainThread();
            if (analysis.OperationId != operation.Id || analysis.Report.Blockers.Count > 0 || Fingerprint(operation,target) != analysis.InputFingerprint)
                throw new InvalidOperationException("解析結果を使用できません。対象とblockerを確認して再解析してください。");
            var plan = operation.BuildPlan(target, analysis.Report, project.Current) ?? throw new InvalidOperationException("BuildPlan returned null");
            if (plan.OperationId != operation.Id || plan.InputFingerprint != analysis.InputFingerprint || Fingerprint(operation,target) != analysis.InputFingerprint)
                throw new InvalidOperationException("計画の入力が一致しません。再解析してください。");
            var valid = operation.ValidatePlan(plan, project.Current);
            if (valid == null || !valid.Valid) throw new InvalidOperationException(valid?.Reason ?? "ValidatePlan returned null");
            return plan;
        }
        public OperationResult Execute<TTarget,TPlan>(IOperation<TTarget,TPlan> operation, TTarget target, TPlan plan, bool confirmed = false, CancellationToken cancellation = default) where TPlan : OperationPlan
        {
            RequireMainThread();
            if (executing || !canEdit()) return Blocked("Play Mode・コンパイル・更新中または別の操作の実行中です。");
            if (plan == null || plan.OperationId != operation.Id || !ModuleIdentity.IsId(operation.Id)) return Blocked("操作IDが一致しません。");
            if (plan.RequiresExplicitConfirmation && !confirmed) return Blocked("差分とバックアップ対象を確認してから実行してください。");
            AssetRecovery recovery = null;
            int undoGroup = -1;
            bool applying = false;
            executing = true;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                if (Fingerprint(operation,target) != plan.InputFingerprint) return Blocked("対象が更新されています。古い計画は実行できません。");
                var valid = operation.ValidatePlan(plan, project.Current);
                if (valid == null || !valid.Valid) return Blocked(valid?.Reason ?? "ValidatePlan returned null");
                if (!Enum.IsDefined(typeof(OperationRisk),plan.RiskLevel) || !Enum.IsDefined(typeof(OperationUndoMode),plan.UndoMode)) return Blocked("操作の危険度・Undo方式が無効です。");
                if ((plan.AffectedAssetPaths.Count > 0 || plan.OutputPaths.Count > 0) && plan.UndoMode == OperationUndoMode.Scene) return Blocked("Asset変更をScene Undoだけで扱う計画は実行できません。");
                if (plan.SceneObjects.Count > 0 && plan.UndoMode == OperationUndoMode.Assets) return Blocked("Scene変更を含む計画はSceneまたはMixedとして宣言してください。");
                foreach (var obj in plan.SceneObjects) if (!obj || EditorUtility.IsPersistent(obj)) return Blocked("Scene対象が削除済み、またはAssetをScene対象として指定しています。");
                AssetRecovery.ValidatePlanPaths(plan);
                cancellation.ThrowIfCancellationRequested();
                recovery = AssetRecovery.Prepare(plan);
                // Validation/backup can take time; recheck immediately before mutation.
                if (!canEdit() || Fingerprint(operation,target) != plan.InputFingerprint) return Blocked("実行直前に対象またはEditor状態が変わりました。再解析してください。");
                cancellation.ThrowIfCancellationRequested();
                Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(plan.OperationId);
                foreach (var obj in plan.SceneObjects) Undo.RegisterCompleteObjectUndo(obj, plan.OperationId);
                applying = true;
                var execution = new ExecutionContext(plan, recovery, notifications, cancellation);
                var result = operation.Execute(plan, execution) ?? throw new InvalidOperationException("Execute returned null");
                execution.ThrowIfCancellationRequested();
                if (result.Status != OperationStatus.Succeeded) throw new InvalidOperationException(result.ErrorSummary);
                var verified = operation.Verify(plan, project.Current);
                if (verified == null || !verified.Valid) throw new InvalidOperationException(verified?.Reason ?? "Verify returned null");
                foreach (var obj in plan.SceneObjects) if (obj && PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(undoGroup);
                recovery.Complete();
                log.Write(ModuleLogLevel.Info, "network.alice-lab.unity-utils", "操作を完了しました。", operationId: plan.OperationId);
                return new OperationResult(OperationStatus.Succeeded, plan.SceneObjects.Concat(result.ChangedObjects).Where(obj => obj).Distinct(), recovery.CreatedPaths, result.Warnings, recoveryInstructions: recovery.Instructions);
            }
            catch (Exception error)
            {
                var failures = new List<string>();
                if (applying)
                {
                    try { Undo.FlushUndoRecordObjects(); Undo.RevertAllDownToGroup(undoGroup); } catch (Exception undoError) { failures.Add(undoError.Message); }
                    try { recovery?.Restore(false); } catch (Exception restoreError) { failures.Add(restoreError.Message); }
                }
                var status = failures.Count > 0 ? OperationStatus.RecoveryRequired : error is OperationCanceledException ? OperationStatus.Cancelled : OperationStatus.Failed;
                log.Write(ModuleLogLevel.Error, "network.alice-lab.unity-utils", error.GetBaseException().Message, operationId: plan.OperationId);
                return new OperationResult(status, errorSummary: error.GetBaseException().Message,
                    recoveryInstructions: failures.Count > 0 ? (recovery?.Instructions ?? "バックアップを確認してください。") + "\n" + string.Join("\n", failures) : "可能な変更を復旧しました。" + (recovery?.Instructions ?? ""));
            }
            finally { executing = false; notifications.ClearProgress(); }
        }
        private static OperationResult Blocked(string reason) => new OperationResult(OperationStatus.Blocked, errorSummary: reason);
        public OperationResult Recover(string backupDirectory, bool confirmed)
        {
            RequireMainThread();
            if (!confirmed || executing || !canEdit()) return Blocked("復旧対象の確認と編集可能なEditor状態が必要です。");
            executing = true;
            AssetRecovery rescue = null;
            try
            {
                var recovery = AssetRecovery.Load(backupDirectory);
                recovery.ValidateRecoveryOutputs();
                rescue = recovery.BackupCurrentState();
                recovery.Restore(true);
                rescue.Complete();
                return new OperationResult(OperationStatus.Succeeded, recoveryInstructions: rescue.Instructions);
            }
            catch (Exception error)
            {
                string recoveryError = "";
                try { rescue?.Restore(false); } catch (Exception failure) { recoveryError = " 復旧前の状態への戻しにも失敗しました: " + failure.Message; }
                return new OperationResult(OperationStatus.RecoveryRequired, errorSummary: error.Message,
                    recoveryInstructions: "バックアップと現在のAssetを確認して手動復旧してください。元バックアップは保持されています。" + (rescue?.Instructions ?? "") + recoveryError);
            }
            finally { executing = false; notifications.ClearProgress(); }
        }

        private sealed class ExecutionContext : IOperationExecutionContext
        {
            private readonly OperationPlan plan;
            private readonly AssetRecovery recovery;
            private readonly INotificationService notifications;
            private readonly CancellationToken cancellation;
            public ExecutionContext(OperationPlan plan, AssetRecovery recovery, INotificationService notifications, CancellationToken cancellation)
            { this.plan=plan; this.recovery=recovery; this.notifications=notifications; this.cancellation=cancellation; }
            public void ThrowIfCancellationRequested() => cancellation.ThrowIfCancellationRequested();
            public void ReportProgress(float progress, string message)
            { ThrowIfCancellationRequested(); if (notifications.ReportProgress(plan.OperationId, progress, message)) throw new OperationCanceledException(); }
            private void RequireSceneObject(Object target)
            {
                if (!target || !plan.SceneObjects.Any(obj => obj == target || obj is Component component && component.gameObject == target)) throw new InvalidOperationException("Scene変更の対象を計画に宣言してください。");
            }
            public void RecordObject(Object target) { RequireSceneObject(target); Undo.RecordObject(target, plan.OperationId); }
            public T AddComponent<T>(GameObject target) where T : Component { RequireSceneObject(target); return Undo.AddComponent<T>(target); }
            public void RegisterCreatedObject(Object target)
            { if (!target || EditorUtility.IsPersistent(target)) throw new InvalidOperationException("新しいSceneオブジェクトだけを登録できます。"); Undo.RegisterCreatedObjectUndo(target, plan.OperationId); }
            private void RequireAssetPath(string path)
            {
                if (!plan.OutputPaths.Contains(path) && !plan.AffectedAssetPaths.Contains(path)) throw new InvalidOperationException("Asset変更先を計画に宣言してください。");
                AssetRecovery.ValidateAssetPath(path);
            }
            public void CreateAsset(Object asset, string path)
            {
                ThrowIfCancellationRequested(); RequireAssetPath(path);
                if (!plan.OutputPaths.Contains(path) || File.Exists(path)) throw new IOException("生成先が既に存在するか、生成対象として宣言されていません。");
                if (!Directory.Exists(Path.GetDirectoryName(path))) throw new DirectoryNotFoundException("生成先フォルダーを先に用意してください。");
                recovery.ClaimCreated(path);
                AssetDatabase.StartAssetEditing();
                try { AssetDatabase.CreateAsset(asset,path); AssetDatabase.SaveAssetIfDirty(asset); }
                finally { AssetDatabase.StopAssetEditing(); }
                recovery.TrackCreated(path);
            }
            public void WriteAssetBytes(string path, byte[] bytes)
            {
                ThrowIfCancellationRequested(); RequireAssetPath(path);
                if (!Directory.Exists(Path.GetDirectoryName(path))) throw new DirectoryNotFoundException("生成先フォルダーを先に用意してください。");
                if (plan.OutputPaths.Contains(path))
                {
                    if (File.Exists(path) && !recovery.CreatedPaths.Contains(path)) throw new IOException("生成先が他の処理で作成されています。");
                    recovery.ClaimCreated(path);
                }
                File.WriteAllBytes(path,bytes);
                if (plan.OutputPaths.Contains(path)) recovery.TrackCreated(path);
                AssetDatabase.ImportAsset(path);
                if (plan.OutputPaths.Contains(path)) recovery.TrackCreated(path);
            }
        }
    }

    internal sealed class AssetRecovery
    {
        [Serializable] private sealed class Entry { public string path; public string file; public string meta; }
        [Serializable] private sealed class Created { public string path; public string hash; public string metaHash; }
        [Serializable] private sealed class Manifest
        {
            public int schemaVersion = 1;
            public string operationId;
            public bool completed;
            public List<Entry> entries = new List<Entry>();
            public List<Created> created = new List<Created>();
        }
        private const string BackupRoot = "Library/AliceUnityUtils/OperationBackups";
        private readonly string directory;
        private readonly Manifest manifest;
        public IEnumerable<string> CreatedPaths => manifest.created.Select(item => item.path);
        public string Instructions => manifest.entries.Count + manifest.created.Count == 0 ? "" : "復旧記録: " + directory.Replace('\\','/') + "/manifest.json。ModuleServices.Operations.Recoverで対象確認後に復旧できます。";
        private AssetRecovery(string directory, Manifest manifest) { this.directory=directory; this.manifest=manifest; }
        public static void ValidateAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || path.Contains('\\') || path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) throw new IOException("Assets配下のAssetパスを指定してください。");
            var parts = path.Split('/');
            if (parts.Any(part => part.Length == 0 || part == "." || part == ".." || part.TrimEnd(' ','.') != part || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Regex.IsMatch(part.Split('.')[0],@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",RegexOptions.IgnoreCase))) throw new IOException("Assetパスに不正な要素があります。");
            string full = Path.GetFullPath(path), assets = Path.GetFullPath("Assets") + Path.DirectorySeparatorChar;
            if (!full.StartsWith(assets, StringComparison.OrdinalIgnoreCase) || Directory.Exists(full)) throw new IOException("Assetファイルだけを指定してください。");
            foreach (string file in new[] { full,full+".meta" })
                if (File.Exists(file) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) throw new IOException("リンクされたAssetファイルへの書き込みは扱えません。");
            for (var cursor = new DirectoryInfo(Path.GetDirectoryName(full)); cursor != null && cursor.FullName.Length >= assets.Length - 1; cursor = cursor.Parent)
                if (cursor.Exists && (cursor.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("リンクされたフォルダーへの書き込みは扱えません。");
        }
        public static void ValidatePlanPaths(OperationPlan plan)
        {
            var paths = plan.AffectedAssetPaths.Concat(plan.OutputPaths).ToArray();
            if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length) throw new IOException("Assetパスが重複しています。");
            foreach (string path in paths)
            {
                ValidateAssetPath(path);
                if (File.Exists(path) && ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0 || !AssetDatabase.IsOpenForEdit(path))) throw new IOException("書き込みできないAssetです。");
                if (File.Exists(path+".meta") && (File.GetAttributes(path+".meta") & FileAttributes.ReadOnly) != 0) throw new IOException("書き込みできないmetaファイルです。");
                if (!Directory.Exists(Path.GetDirectoryName(path))) throw new DirectoryNotFoundException("生成先の既存フォルダーを指定してください。");
            }
            foreach (string path in plan.AffectedAssetPaths) if (!File.Exists(path)) throw new FileNotFoundException("変更対象Assetが見つかりません。",path);
            foreach (string path in plan.OutputPaths) if (File.Exists(path) || File.Exists(path+".meta")) throw new IOException("生成先が既に存在します。");
        }
        public static AssetRecovery Prepare(OperationPlan plan)
        {
            string directory = BackupRoot + "/" + Guid.NewGuid().ToString("N");
            var manifest = new Manifest { operationId=plan.OperationId };
            var recovery = new AssetRecovery(directory,manifest);
            if (plan.RequiresBackup || plan.OutputPaths.Count > 0)
            {
                Directory.CreateDirectory(directory);
                int index=0;
                foreach (string path in plan.AffectedAssetPaths)
                {
                    var entry = new Entry { path=path, file=(index++)+".asset" };
                    File.Copy(path,Path.Combine(directory,entry.file));
                    if (File.Exists(path+".meta")) { entry.meta=entry.file+".meta"; File.Copy(path+".meta",Path.Combine(directory,entry.meta)); }
                    manifest.entries.Add(entry);
                }
                recovery.Save();
            }
            return recovery;
        }
        private void Save()
        {
            string path=Path.Combine(directory,"manifest.json"), temporary=path+".tmp";
            File.WriteAllText(temporary,JsonUtility.ToJson(manifest,true));
            if (File.Exists(path)) File.Replace(temporary,path,null); else File.Move(temporary,path);
        }
        public void TrackCreated(string path)
        {
            manifest.created.RemoveAll(item => item.path == path);
            manifest.created.Add(new Created { path=path, hash=File.Exists(path)?Hash(path):null, metaHash=File.Exists(path+".meta")?Hash(path+".meta"):null }); Save();
        }
        public void ClaimCreated(string path)
        {
            if (manifest.created.Any(item => item.path == path)) return;
            manifest.created.Add(new Created { path=path }); Save();
        }
        public void ValidateRecoveryOutputs()
        {
            foreach (var item in manifest.created)
                if (File.Exists(item.path+".meta") && Hash(item.path+".meta") != item.metaHash || !File.Exists(item.path+".meta") && item.metaHash != null)
                    throw new IOException("Generated asset metadata changed; recover manually to preserve importer settings and GUIDs.");
            foreach (var item in manifest.created) if (File.Exists(item.path) && Hash(item.path) != item.hash) throw new IOException("生成後に編集されたAssetがあります。自動削除せず手動復旧してください。");
        }
        public AssetRecovery BackupCurrentState()
        {
            var paths = manifest.entries.Select(item => item.path).Concat(manifest.created.Select(item => item.path)).Distinct().ToArray();
            var plan = new OperationPlan("network.alice-lab.unity-utils.recovery", "manual", new[] { "確認済みのバックアップを復旧" },
                affectedAssetPaths: paths.Where(File.Exists), outputPaths: paths.Where(path => !File.Exists(path)), undoMode: OperationUndoMode.Assets);
            ValidatePlanPaths(plan);
            var rescue = Prepare(plan);
            foreach (var path in plan.OutputPaths) rescue.ClaimCreated(path);
            return rescue;
        }
        public void Complete()
        {
            foreach (string path in CreatedPaths.ToArray()) TrackCreated(path);
            manifest.completed=true; if (Directory.Exists(directory)) Save();
        }
        private static string Hash(string path) { using (var sha=SHA256.Create()) using (var stream=File.OpenRead(path)) return Convert.ToBase64String(sha.ComputeHash(stream)); }
        public static AssetRecovery Load(string directory)
        {
            string full=Path.GetFullPath(directory), root=Path.GetFullPath(BackupRoot)+Path.DirectorySeparatorChar;
            if (!full.StartsWith(root,StringComparison.OrdinalIgnoreCase)) throw new IOException("操作バックアップの保存先を指定してください。");
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(full,"manifest.json")));
            if (manifest == null || manifest.schemaVersion != 1 || manifest.entries == null || manifest.created == null) throw new InvalidDataException("復旧記録の形式を確認してください。");
            foreach (var entry in manifest.entries)
            {
                ValidateAssetPath(entry.path);
                foreach (var name in new[] {entry.file,entry.meta}.Where(name => name != null))
                    if (name != Path.GetFileName(name) || !File.Exists(Path.Combine(full,name))) throw new IOException("バックアップファイルが不正または不足しています。");
            }
            foreach (var item in manifest.created) ValidateAssetPath(item.path);
            return new AssetRecovery(directory,manifest);
        }
        public void Restore(bool protectEditedOutputs)
        {
            // Check all generated outputs before deleting any of them during later recovery.
            if (protectEditedOutputs) ValidateRecoveryOutputs();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var item in manifest.created)
                {
                    ValidateAssetPath(item.path);
                    if (File.Exists(item.path) && !AssetDatabase.DeleteAsset(item.path)) { File.Delete(item.path); if (File.Exists(item.path+".meta")) File.Delete(item.path+".meta"); }
                    if (!File.Exists(item.path) && File.Exists(item.path+".meta")) File.Delete(item.path+".meta");
                }
                foreach (var entry in manifest.entries)
                {
                    ValidateAssetPath(entry.path);
                    File.Copy(Path.Combine(directory,entry.file),entry.path,true);
                    if (entry.meta != null) File.Copy(Path.Combine(directory,entry.meta),entry.path+".meta",true);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
        }
    }
}
