using System;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class GpuFeatureSupport
    {
        private static readonly string[] KnownSoftwareRasterizers = { "WARP", "Microsoft Basic Render", "llvmpipe", "SwiftShader" };

        private static bool? _computeAvailable;

        public static bool IsComputeAvailable()
        {
            if (_computeAvailable.HasValue)
            {
                return _computeAvailable.Value;
            }

            bool available = SystemInfo.supportsComputeShaders && !IsKnownSoftwareRasterizer(SystemInfo.graphicsDeviceName);
            _computeAvailable = available;
            return available;
        }

        private static bool IsKnownSoftwareRasterizer(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName))
            {
                return false;
            }

            foreach (var name in KnownSoftwareRasterizers)
            {
                if (deviceName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
