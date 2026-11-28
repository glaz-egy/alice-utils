using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor.extensions
{
    /// <summary>Legacy compatibility adapter. New UI is supplied by the Texture module.</summary>
    [System.Obsolete("Use the Texture module.")]
    public sealed class AliceTextureCompressorExtension : IUnityUtilsExtension
    {
        public string Id => "network.alice-lab.unity-utils.texture-compressor";
        public string DisplayName => "ATC Alice Texture Compressor";
        public string Description => "Legacy adapter";
        public string Version => "1.0.0";
        public UnityUtilsExtensionSource Source => UnityUtilsExtensionSource.BuiltIn;
        public Component GetConfiguration(GameObject avatarRoot) => avatarRoot == null ? null : avatarRoot.GetComponent<AliceTextureCompressor>();
        public Component AddConfiguration(GameObject avatarRoot) => avatarRoot == null ? null : Undo.AddComponent<AliceTextureCompressor>(avatarRoot);
    }
}
