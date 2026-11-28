using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class MetricBounds
    {
        public const float EdgeMin = 0f;
        public const float EdgeMax = 0.35f;

        public const float FrequencyStepMin = 0f;
        public const float FrequencyStepMax = 0.25f;

        public const float ColorVarianceMin = 0f;
        public const float ColorVarianceMax = 0.08f;

        public const float DctHighFrequencyMin = 0f;
        public const float DctHighFrequencyMax = 0.6f;

        public const float GlcmContrastMin = 0f;
        public const float GlcmContrastMax = 40f;

        public const float GlcmHomogeneityMin = 0.02f;
        public const float GlcmHomogeneityMax = 1f;

        public const float GlcmEnergyMin = 0f;
        public const float GlcmEnergyMax = 1f;

        public const float LuminanceEntropyMin = 0f;
        public const float LuminanceEntropyMax = 8f;

        public const float BlockVarianceMin = 0f;
        public const float BlockVarianceMax = 0.05f;

        public const float EdgeDensityMin = 0f;
        public const float EdgeDensityMax = 0.5f;

        public const float NormalMapVariationMin = 0f;
        public const float NormalMapVariationMax = 0.15f;

        public static float Normalize01(float raw, float min, float max)
        {
            if (Mathf.Approximately(max, min))
            {
                return 0f;
            }

            return Mathf.Clamp01((raw - min) / (max - min));
        }
    }
}
