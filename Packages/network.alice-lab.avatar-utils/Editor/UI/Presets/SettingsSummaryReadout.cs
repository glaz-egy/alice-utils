using UnityEditor;

namespace network.alicelab.unityutils.editor
{
    internal static class SettingsSummaryReadout
    {
        public static void DrawReadOnlyBox(TextureCompressorPreset preset)
        {
            string description = string.IsNullOrEmpty(preset.Description) ? "(説明なし)" : preset.Description;
            EditorGUILayout.HelpBox(
                $"{description}\n\nResize: {preset.ResizeMode} / MaxSize: {preset.MaxSize} / Percentage: {preset.ResizePercentage}% / 並列数: {preset.MaxConcurrentResizeJobs}\n"
                    + $"非圧縮GPU圧縮: {preset.CompressUncompressedTextures} / 未使用参照除去: {preset.DetectUnusedTextures} / lilToon焼き込み: {preset.BakeLilToonTextures}",
                MessageType.None
            );
        }
    }
}
