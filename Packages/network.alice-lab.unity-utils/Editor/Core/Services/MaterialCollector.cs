using System.Collections.Generic;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class MaterialCollector
    {
        public static List<MaterialSlot> CollectSlots(IEnumerable<Renderer> renderers)
        {
            var slots = new List<MaterialSlot>();

            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null)
                    {
                        slots.Add(new MaterialSlot(renderer, i));
                    }
                }
            }

            return slots;
        }
    }
}
