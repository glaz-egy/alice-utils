using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class MaterialCloner
    {
        public static Dictionary<Material, Material> CloneAndAssign(List<MaterialSlot> slots)
        {
            var cloneMap = new Dictionary<Material, Material>();
            var materialsByRenderer = new Dictionary<Renderer, Material[]>();

            foreach (var slot in slots)
            {
                if (!materialsByRenderer.TryGetValue(slot.Renderer, out var materials))
                {
                    materials = slot.Renderer.sharedMaterials;
                    materialsByRenderer[slot.Renderer] = materials;
                }

                var original = materials[slot.Index];
                if (original == null)
                {
                    continue;
                }

                if (!cloneMap.TryGetValue(original, out var clone))
                {
                    clone = Object.Instantiate(original);
                    clone.name = original.name + " (ATC)";
                    ObjectRegistry.RegisterReplacedObject(original, clone);
                    cloneMap[original] = clone;
                }

                materials[slot.Index] = clone;
            }

            foreach (var kvp in materialsByRenderer)
            {
                kvp.Key.sharedMaterials = kvp.Value;
            }

            return cloneMap;
        }

        internal static void AddAnimationMaterials(Dictionary<Material, Material> cloneMap,
            IEnumerable<Material> materials)
        {
            foreach (var original in materials)
            {
                if (original == null || cloneMap.ContainsKey(original)) continue;
                var clone = Object.Instantiate(original);
                clone.name = original.name + " (ATC)";
                ObjectRegistry.RegisterReplacedObject(original, clone);
                cloneMap.Add(original, clone);
            }
        }
    }
}
