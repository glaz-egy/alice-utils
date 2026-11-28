using UnityEngine;

namespace network.alicelab.unityutils.editor.extensions
{
    /// <summary>Legacy v0.x registration contract retained only so existing source integrations continue compiling.</summary>
    [System.Obsolete("Use network.alicelab.unityutils.editor.api.IAvatarToolModule.")]
    public interface IUnityUtilsExtension
    {
        string Id { get; }
        string DisplayName { get; }
        string Description { get; }
        string Version { get; }
        UnityUtilsExtensionSource Source { get; }
        Component GetConfiguration(GameObject avatarRoot);
        Component AddConfiguration(GameObject avatarRoot);
    }

    public enum UnityUtilsExtensionSource { BuiltIn, External }
}
