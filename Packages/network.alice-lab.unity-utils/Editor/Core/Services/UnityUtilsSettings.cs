using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace network.alicelab.unityutils.editor.services
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils.editor.services", "network.alice-lab.avatar-utils.editor", "AvatarUtilsSettings")]
    internal sealed class UnityUtilsSettings : ScriptableObject
    {
        private const string ProjectPath = "ProjectSettings/UnityUtilsSettings.asset";
        private const string LegacyPath = "ProjectSettings/AvatarUtilsSettings.asset";
        internal static readonly string SavePath = UnityUtilsPreferences.PathFor("UnityUtilsSettings.asset");
        private static UnityUtilsSettings current;
        private static bool reload = true;

        [InitializeOnLoadMethod]
        private static void RefreshOnFocus()
        {
            if (!AssetDatabase.IsAssetImportWorkerProcess())
                EditorApplication.focusChanged += focused => reload |= focused;
        }

        public static UnityUtilsSettings instance
        {
            get
            {
                if (!reload && current) return current;
                var previous = current;
                current = LoadSettings();
                reload = false;
                if (previous) DestroyImmediate(previous);
                return current;
            }
        }

        public string GeneratedAssetPath = "Assets/AliceUnityUtils/Generated";
        public string EffectiveGeneratedAssetPath => GeneratedAssetPath == "Assets/AliceAvatarUtils/Generated" ? "Assets/AliceUnityUtils/Generated" : GeneratedAssetPath;
        public bool AutoCreateSnapshot = true;
        public bool ConfirmBeforeApply = true;
        public bool DiagnosticsAutoRefresh;
        public bool ShowAdvancedInformation;
        public void SaveSettings()
        {
            if (SavePath == null) throw new InvalidOperationException("ユーザー共通の設定フォルダーを取得できませんでした。");
            WriteSettings(this, replace: true);
        }

        private static UnityUtilsSettings LoadSettings()
        {
            if (File.Exists(SavePath)) return ReadSettings(SavePath);
            var legacy = File.Exists(ProjectPath) ? ProjectPath : LegacyPath;
            if (!File.Exists(legacy)) return CreateInstance<UnityUtilsSettings>();

            var settings = ReadSettings(legacy);
            if (SavePath == null || AssetDatabase.IsAssetImportWorkerProcess()) return settings;
            try
            {
                WriteSettings(settings, replace: false);
                return settings;
            }
            catch (IOException) when (File.Exists(SavePath))
            {
                DestroyImmediate(settings);
                return ReadSettings(SavePath);
            }
            catch
            {
                DestroyImmediate(settings);
                throw;
            }
        }

        private static UnityUtilsSettings ReadSettings(string path)
        {
            var objects = InternalEditorUtility.LoadSerializedFileAndForget(path);
            if (objects?.Length == 1 && objects[0] is UnityUtilsSettings settings) return settings;
            throw new InvalidDataException($"{path} を UnityUtils の設定として読み込めませんでした。");
        }

        private static void WriteSettings(UnityUtilsSettings settings, bool replace) =>
            UnityUtilsPreferences.WriteFile(SavePath, temp => InternalEditorUtility.SaveToSerializedFileAndForget(new[] { settings }, temp, true), replace);
    }
}
