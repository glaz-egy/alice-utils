using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    // Persists encoded (DDS/ASTC) output across Editor sessions and domain reloads, keyed by the source
    // texture's content and every setting that affects the encode. Unlike PreviewResultCache (in-memory,
    // low-stakes, FNV-1a is fine), a wrong cache hit here would silently ship a stale/incorrect texture, so a
    // collision-safe hash (SHA-256) is used for the key.
    internal static class CompressionResultCache
    {
        private static string _cacheDirectory;

        private static string CacheDirectory
        {
            get
            {
                if (_cacheDirectory == null)
                {
                    string projectRoot = Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));
                    _cacheDirectory = Path.Combine(projectRoot, "Library", "ATC_Cache");
                }

                return _cacheDirectory;
            }
        }

        public static string ComputeKey(string textureGuid, string contentHash, string signature)
        {
            if (string.IsNullOrEmpty(textureGuid) || string.IsNullOrEmpty(contentHash))
            {
                return null;
            }

            return Sha256Hex(textureGuid + "|" + contentHash + "|" + signature);
        }

        public static bool TryGetCachedPath(string key, string extension, out string path)
        {
            if (string.IsNullOrEmpty(key))
            {
                path = null;
                return false;
            }

            string candidate = Path.Combine(CacheDirectory, key + extension);
            if (File.Exists(candidate))
            {
                path = candidate;
                return true;
            }

            path = null;
            return false;
        }

        public static string CommitToCache(string key, string extension, string sourceFilePath)
        {
            Directory.CreateDirectory(CacheDirectory);
            string dest = Path.Combine(CacheDirectory, key + extension);
            File.Copy(sourceFilePath, dest, true);
            return dest;
        }

        private static string Sha256Hex(string s)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }

            return sb.ToString();
        }
    }
}
