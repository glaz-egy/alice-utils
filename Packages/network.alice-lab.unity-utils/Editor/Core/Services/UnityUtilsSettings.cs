using System;
using System.IO;
using UnityEditor;

namespace network.alicelab.unityutils.editor.services
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils.editor.services", "network.alice-lab.avatar-utils.editor", "AvatarUtilsSettings")]
    [FilePath("ProjectSettings/UnityUtilsSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class UnityUtilsSettings : ScriptableSingleton<UnityUtilsSettings>
    {
        internal const string SavePath = "ProjectSettings/UnityUtilsSettings.asset";
        internal const string LegacyPath = "ProjectSettings/AvatarUtilsSettings.asset";
        internal static bool LegacyCopyRequired => !File.Exists(SavePath) && File.Exists(LegacyPath);
        public string GeneratedAssetPath = "Assets/AliceUnityUtils/Generated";
        public string EffectiveGeneratedAssetPath => GeneratedAssetPath == "Assets/AliceAvatarUtils/Generated" ? "Assets/AliceUnityUtils/Generated" : GeneratedAssetPath;
        public bool AutoCreateSnapshot = true;
        public bool ConfirmBeforeApply = true;
        public bool DiagnosticsAutoRefresh;
        public bool ShowAdvancedInformation;
        public void SaveSettings() => Save(true);
        internal static void CopyLegacySettings()
        {
            if (!LegacyCopyRequired) throw new InvalidOperationException("旧設定がないか、新しい設定が既に存在します。");
            File.Copy(LegacyPath,SavePath,false);
            EditorUtility.RequestScriptReload();
        }
    }
}
