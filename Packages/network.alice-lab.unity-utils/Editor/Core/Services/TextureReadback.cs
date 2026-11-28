using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEditor;
using UnityEngine.Experimental.Rendering;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureReadback
    {
        public static Texture2D LoadResizedTexture(Texture2D source, int width, int height, string tempDirectory)
        {
            string path = ExportToPng(source, width, height, tempDirectory);
            return LoadResizedPng(source, width, height, path);
        }

        internal static Texture2D LoadResizedPng(Texture2D source, int width, int height, string path,
            TextureFormat? targetFormat = null)
        {
            int mipCount = TextureStorage.GetMipCount(source.mipmapCount, width, height);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipCount, !source.isDataSRGB);
            try
            {
                var decoded = new Texture2D(width, height, TextureFormat.RGBA32, false, !source.isDataSRGB);
                try
                {
                    if (!decoded.LoadImage(File.ReadAllBytes(path)))
                        throw new InvalidDataException("ATC could not load the resized PNG.");
                    if (decoded.width != width || decoded.height != height)
                        throw new InvalidDataException("ATC resized PNG dimensions do not match the requested size.");
                    // LoadImage resets mip counts. Copy pixels at the same resolution into the configured texture.
                    texture.SetPixels32(decoded.GetPixels32());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(decoded);
                }
                texture.Apply(mipCount > 1, false);
                var outputFormat = targetFormat ?? TextureStorage.GetOutputFormat(source.format, width, height);
                if (texture.format != outputFormat)
                {
                    int quality = GetCompressionQuality(source);
                    if (mipCount > 1 && (!Mathf.IsPowerOfTwo(width) || !Mathf.IsPowerOfTwo(height))
                        && RequiresSeparateMipCompression(outputFormat))
                    {
                        var compressed = CompressMipLevels(texture, outputFormat, quality);
                        UnityEngine.Object.DestroyImmediate(texture);
                        texture = compressed;
                    }
                    else EditorUtility.CompressTexture(texture, outputFormat, quality);
                }
                if (texture.format != outputFormat)
                    throw new InvalidOperationException($"ATC could not produce texture format {outputFormat} for {source.name} ({width}x{height}, actual format: {texture.format}).");
                texture.Apply(false, !source.isReadable);
                texture.name = source.name;
                texture.filterMode = source.filterMode;
                texture.wrapModeU = source.wrapModeU;
                texture.wrapModeV = source.wrapModeV;
                texture.wrapModeW = source.wrapModeW;
                texture.anisoLevel = source.anisoLevel;
                texture.mipMapBias = source.mipMapBias;
                CopyTextureSettings(source, texture);
                return texture;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw;
            }
        }

        // Unity 2022.3 can return the requested format but scramble the lower levels
        // when these encoders receive a non-power-of-two mip chain in a single call.
        private static bool RequiresSeparateMipCompression(TextureFormat format)
        {
            switch (format)
            {
                case TextureFormat.DXT1:
                case TextureFormat.DXT5:
                case TextureFormat.BC6H:
                case TextureFormat.BC7:
                case TextureFormat.ETC_RGB4:
                case TextureFormat.ETC2_RGB:
                case TextureFormat.ETC2_RGBA1:
                case TextureFormat.ETC2_RGBA8:
                case TextureFormat.EAC_R:
                case TextureFormat.EAC_RG:
                    return true;
                default:
                    return false;
            }
        }

        private static Texture2D CompressMipLevels(Texture2D rgba, TextureFormat format, int quality)
        {
            var result = new Texture2D(rgba.width, rgba.height, format, rgba.mipmapCount, !rgba.isDataSRGB);
            try
            {
                for (int mip = 0; mip < rgba.mipmapCount; mip++)
                {
                    int width = Mathf.Max(1, rgba.width >> mip);
                    int height = Mathf.Max(1, rgba.height >> mip);
                    // Encode complete 4x4 blocks. The GPU ignores padding beyond the logical mip dimensions.
                    int paddedWidth = (width + 3) / 4 * 4;
                    int paddedHeight = (height + 3) / 4 * 4;
                    var level = new Texture2D(paddedWidth, paddedHeight, TextureFormat.RGBA32, false, !rgba.isDataSRGB);
                    try
                    {
                        var pixels = rgba.GetPixelData<Color32>(mip);
                        var padded = level.GetPixelData<Color32>(0);
                        if (width == paddedWidth && height == paddedHeight) pixels.CopyTo(padded);
                        else
                        {
                            for (int y = 0; y < paddedHeight; y++)
                            {
                                int src = Mathf.Min(y, height - 1) * width;
                                int dst = y * paddedWidth;
                                NativeArray<Color32>.Copy(pixels, src, padded, dst, width);
                                for (int x = width; x < paddedWidth; x++) padded[dst + x] = pixels[src + width - 1];
                            }
                        }
                        level.Apply(false, false);
                        EditorUtility.CompressTexture(level, format, quality);
                        if (level.format != format)
                            throw new InvalidOperationException($"ATC could not compress mip {mip} to {format}.");
                        result.SetPixelData(level.GetPixelData<byte>(0), mip);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(level); }
                }
                return result;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(result);
                throw;
            }
        }

        private static int GetCompressionQuality(Texture2D source)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source)) as TextureImporter;
            if (importer == null) return (int)TextureCompressionQuality.Best;
            var group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
            string platformName = group == BuildTargetGroup.iOS ? "iPhone" : group.ToString();
            var platform = importer.GetPlatformTextureSettings(platformName);
            return platform.overridden ? platform.compressionQuality : importer.compressionQuality;
        }

        internal static void CopyTextureSettings(Texture2D source, Texture2D target)
        {
            using (var serializedSource = new SerializedObject(source))
            using (var serializedTarget = new SerializedObject(target))
            {
                foreach (var name in new[]
                {
                    "m_StreamingMipmaps", "m_StreamingMipmapsPriority",
                    "m_IgnoreMipmapLimit", "m_MipmapLimitGroupName",
                    "m_AlphaIsTransparency", "m_IsAlphaChannelOptional",
                })
                {
                    var property = serializedSource.FindProperty(name);
                    if (property != null && serializedTarget.FindProperty(name) != null)
                        serializedTarget.CopyFromSerializedProperty(property);
                }
                serializedTarget.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static string ExportToPng(
            Texture2D source,
            int targetWidth,
            int targetHeight,
            string tempDirectory
        )
        {
            bool needsResize = targetWidth != source.width || targetHeight != source.height;
            var readWrite = source.isDataSRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;

            RenderTexture previous = RenderTexture.active;
            bool previousSrgbWrite = GL.sRGBWrite;
            // Unity only reads pixels at the source resolution. All resampling happens in ResizeTexture.ps1.
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, readWrite);
            Texture2D readable = null;

            try
            {
                GL.sRGBWrite = source.isDataSRGB;
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;

                readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, !source.isDataSRGB);
                readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readable.Apply(false);

                byte[] png = readable.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(readable);
                readable = null;

                string path = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".png");
                File.WriteAllBytes(path, png);
                if (needsResize)
                {
                    string resizedPath = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".png");
                    ResizeWithPowerShell(path, resizedPath, targetWidth, targetHeight);
                    return resizedPath;
                }
                return path;
            }
            finally
            {
                if (readable != null)
                    UnityEngine.Object.DestroyImmediate(readable);
                RenderTexture.active = previous;
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        internal static void ResizeWithPowerShell(string inputPath, string outputPath, int width, int height)
        {
            RunPowerShellResize(inputPath, outputPath, width, height, GetPowerShellPath(), ToolLocator.ResizeScriptPath);
        }

        internal static void ResizeBatch(IReadOnlyList<TextureResizeRequest> requests, int maxConcurrentJobs)
        {
            if (requests.Count == 0) return;
            // Resolve Unity-dependent paths before workers start. Every request owns separate files.
            string powershell = GetPowerShellPath();
            string scriptPath = ToolLocator.ResizeScriptPath;
            Parallel.ForEach(requests,
                new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(16, maxConcurrentJobs)) },
                request => RunPowerShellResize(request.InputPath, request.OutputPath,
                    request.Width, request.Height, powershell, scriptPath));
        }

        private static string GetPowerShellPath()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor)
                throw new PlatformNotSupportedException("ATC texture resizing requires Windows PowerShell and System.Drawing.");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
        }

        private static void RunPowerShellResize(string inputPath, string outputPath, int width, int height,
            string powershell, string scriptPath)
        {
            // Paths are process arguments, never PowerShell expressions.
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = powershell,
                Arguments = $"-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{scriptPath}\""
                    + $" -InputPath \"{inputPath}\" -OutputPath \"{outputPath}\" -Width {width} -Height {height}",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var process = System.Diagnostics.Process.Start(startInfo))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(120000))
                {
                    process.Kill();
                    process.WaitForExit();
                    throw new TimeoutException("ATC PowerShell texture resize timed out.");
                }
                string error = stderr.GetAwaiter().GetResult();
                stdout.GetAwaiter().GetResult();
                if (process.ExitCode != 0 || !File.Exists(outputPath))
                    throw new InvalidOperationException($"ATC PowerShell texture resize failed ({process.ExitCode}): {error}");
            }
        }

    }
    internal readonly struct TextureResizeRequest
    {
        internal readonly string InputPath;
        internal readonly string OutputPath;
        internal readonly int Width;
        internal readonly int Height;

        internal TextureResizeRequest(string inputPath, string outputPath, int width, int height)
        {
            InputPath = inputPath;
            OutputPath = outputPath;
            Width = width;
            Height = height;
        }
    }

    internal static class TextureStorage
    {
        internal static int GetMipCount(int sourceMipCount, int width, int height)
        {
            int maximum = 1;
            for (int side = Mathf.Max(width, height); side > 1; side /= 2) maximum++;
            return Mathf.Min(sourceMipCount, maximum);
        }
        internal static (int width, int height) AlignTargetSize(int width, int height, TextureFormat sourceFormat)
        {
            if (width >= 4 && height >= 4 && GraphicsFormatUtility.IsCompressedFormat(GetOutputFormat(sourceFormat)))
                return (width / 4 * 4, height / 4 * 4);
            return (width, height);
        }

        internal static TextureFormat GetOutputFormat(TextureFormat sourceFormat, int width, int height)
        {
            var format = GetOutputFormat(sourceFormat);
            return (width < 4 || height < 4) && GraphicsFormatUtility.IsCompressedFormat(format)
                ? TextureFormat.RGBA32 : format;
        }

        internal static TextureFormat GetOutputFormat(TextureFormat sourceFormat)
        {
            switch (sourceFormat)
            {
                case TextureFormat.DXT1Crunched: return TextureFormat.DXT1;
                case TextureFormat.DXT5Crunched: return TextureFormat.DXT5;
                case TextureFormat.ETC_RGB4Crunched: return TextureFormat.ETC_RGB4;
                case TextureFormat.ETC2_RGBA8Crunched: return TextureFormat.ETC2_RGBA8;
                default: return sourceFormat;
            }
        }

        internal static long EstimateBytes(TextureFormat format, int width, int height, int mipCount)
        {
            int blockWidth = (int)GraphicsFormatUtility.GetBlockWidth(format);
            int blockHeight = (int)GraphicsFormatUtility.GetBlockHeight(format);
            int blockBytes = (int)GraphicsFormatUtility.GetBlockSize(format);
            long total = 0;
            for (int mip = 0; mip < mipCount; mip++)
            {
                total += (long)((width + blockWidth - 1) / blockWidth)
                    * ((height + blockHeight - 1) / blockHeight) * blockBytes;
                width = Mathf.Max(1, width / 2);
                height = Mathf.Max(1, height / 2);
            }
            return total;
        }

        internal static long EstimateBytes(TextureFormat format, int width, int height, bool mipmaps)
        {
            int blockWidth = (int)GraphicsFormatUtility.GetBlockWidth(format);
            int blockHeight = (int)GraphicsFormatUtility.GetBlockHeight(format);
            int blockBytes = (int)GraphicsFormatUtility.GetBlockSize(format);
            return EstimateBlockBytes(width, height, mipmaps, blockWidth, blockHeight, blockBytes);
        }

        internal static long EstimateBlockBytes(int width, int height, bool mipmaps, int blockWidth, int blockHeight, int blockBytes)
        {
            long total = 0;
            while (true)
            {
                total += (long)((width + blockWidth - 1) / blockWidth)
                    * ((height + blockHeight - 1) / blockHeight) * blockBytes;
                if (!mipmaps || (width == 1 && height == 1)) return total;
                width = Mathf.Max(1, width / 2);
                height = Mathf.Max(1, height / 2);
            }
        }
    }
}
