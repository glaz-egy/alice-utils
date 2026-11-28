using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class PresetEditState
    {
        public static bool SettingsDiffer(AliceTextureCompressor component)
        {
            var preset = component.LinkedPreset;
            if (preset == null)
            {
                return false;
            }

            return preset.Preset != component.Preset
                || preset.MaxSize != component.MaxSize
                || preset.ResizeMode != component.ResizeMode
                || preset.ResizePercentage != component.ResizePercentage
                || preset.CompressUncompressedTextures != component.CompressUncompressedTextures
                || preset.DetectUnusedTextures != component.DetectUnusedTextures
                || preset.BakeLilToonTextures != component.BakeLilToonTextures
                || preset.MaxConcurrentResizeJobs != component.MaxConcurrentResizeJobs
                || JsonUtility.ToJson(preset.Analysis) != JsonUtility.ToJson(component.Analysis);
        }
    }
}
