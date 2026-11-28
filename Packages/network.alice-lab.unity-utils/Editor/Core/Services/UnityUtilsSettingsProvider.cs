using UnityEditor;

namespace network.alicelab.unityutils.editor.services
{
    internal static class UnityUtilsSettingsProvider
    {
        [SettingsProvider]
        private static SettingsProvider CreateProvider()
        {
            return new SettingsProvider("Project/Alice Unity Utils", SettingsScope.Project)
            {
                guiHandler = _ =>
                {
                    if (UnityUtilsSettings.LegacyCopyRequired)
                    {
                        EditorGUILayout.HelpBox("旧Core設定が見つかりました。元ファイルを残したまま新保存先へコピーすると引き継げます。コピー後はスクリプトを再読み込みします。", MessageType.Info);
                        if (UnityEngine.GUILayout.Button("旧Core設定を新しい保存先へコピー")) UnityUtilsSettings.CopyLegacySettings();
                        return;
                    }
                    var settings = UnityUtilsSettings.instance;
                    EditorGUI.BeginChangeCheck();
                    settings.GeneratedAssetPath = EditorGUILayout.TextField("Generated Asset Path", settings.EffectiveGeneratedAssetPath);
                    if (EditorGUI.EndChangeCheck()) settings.SaveSettings();
                },
                keywords = new System.Collections.Generic.HashSet<string>(new[] { "generated", "assets", "output" })
            };
        }
    }
}
