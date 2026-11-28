using System;
using nadena.dev.ndmf;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class AliceCompressorLog
    {
        public static void CompressFailed(Texture2D texture, Exception e)
        {
            ErrorReport.ReportError(AliceCompressorError.CompressFailed(texture.name, e));
        }

        public static void LoadFailed(Texture2D texture, Exception e)
        {
            ErrorReport.ReportError(AliceCompressorError.LoadFailed(texture.name, e));
        }

        public static void Summary(int textureCount, long bytesSaved)
        {
            ErrorReport.ReportError(AliceCompressorError.BuildSummary(textureCount, FormatBytes(bytesSaved)));
        }

        public static void Exception(Exception e)
        {
            ErrorReport.ReportException(e);
        }

        public static IDisposable WithContext(UnityEngine.Object obj)
        {
            return ErrorReport.WithContextObject(obj);
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB" };
            double value = bytes;
            int unitIndex = 0;
            while (value >= 1024 && unitIndex < units.Length - 1)
            {
                value /= 1024;
                unitIndex++;
            }

            return $"{value:F1} {units[unitIndex]}";
        }
    }
}
