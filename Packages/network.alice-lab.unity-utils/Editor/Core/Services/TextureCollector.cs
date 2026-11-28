using System.Collections.Generic;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class TextureCollector
    {
        public static Dictionary<Texture2D, List<TextureUsage>> Collect(IEnumerable<Material> materials)
        {
            var map = new Dictionary<Texture2D, List<TextureUsage>>();

            foreach (var material in materials)
            {
                if (material == null || material.shader == null)
                {
                    continue;
                }

                foreach (var propertyName in material.GetTexturePropertyNames())
                {
                    if (material.GetTexture(propertyName) is Texture2D texture)
                    {
                        if (!map.TryGetValue(texture, out var usages))
                        {
                            usages = new List<TextureUsage>();
                            map[texture] = usages;
                        }

                        usages.Add(new TextureUsage(material, propertyName));
                    }
                }
            }

            return map;
        }
    }
}
