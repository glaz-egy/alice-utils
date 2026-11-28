using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class TextureUsage
    {
        public Material Material;
        public string PropertyName;

        public TextureUsage(Material material, string propertyName)
        {
            Material = material;
            PropertyName = propertyName;
        }
    }
}
