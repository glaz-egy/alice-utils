using System;

namespace network.alicelab.unityutils.editor
{
    internal readonly struct PreviewCacheKey : IEquatable<PreviewCacheKey>
    {
        public readonly string TextureGuid;
        public readonly string ContentHash;
        public readonly string SettingsHash;

        public PreviewCacheKey(string textureGuid, string contentHash, string settingsHash)
        {
            TextureGuid = textureGuid;
            ContentHash = contentHash;
            SettingsHash = settingsHash;
        }

        public bool Equals(PreviewCacheKey other)
        {
            return TextureGuid == other.TextureGuid && ContentHash == other.ContentHash && SettingsHash == other.SettingsHash;
        }

        public override bool Equals(object obj)
        {
            return obj is PreviewCacheKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + (TextureGuid?.GetHashCode() ?? 0);
                hash = hash * 31 + (ContentHash?.GetHashCode() ?? 0);
                hash = hash * 31 + (SettingsHash?.GetHashCode() ?? 0);
                return hash;
            }
        }
    }
}
