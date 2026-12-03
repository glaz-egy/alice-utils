using System;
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
                    EditorGUILayout.HelpBox("この設定は同じユーザーの Unity プロジェクト間で共有されます。", MessageType.Info);
                    try
                    {
                        var settings = UnityUtilsSettings.instance;
                        EditorGUI.BeginChangeCheck();
                        var path = EditorGUILayout.TextField("Generated Asset Path", settings.EffectiveGeneratedAssetPath);
                        if (!EditorGUI.EndChangeCheck()) return;

                        var previous = settings.GeneratedAssetPath;
                        settings.GeneratedAssetPath = path;
                        try { settings.SaveSettings(); }
                        catch { settings.GeneratedAssetPath = previous; throw; }
                    }
                    catch (Exception e) { EditorGUILayout.HelpBox(e.Message, MessageType.Error); }
                },
                keywords = new System.Collections.Generic.HashSet<string>(new[] { "generated", "assets", "output" })
            };
        }
    }
}
