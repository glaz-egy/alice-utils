using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class MaterialSlotReducer
    {
        public static Mesh GetMesh(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            return renderer is MeshRenderer ? renderer.GetComponent<MeshFilter>()?.sharedMesh : null;
        }

        public static int Reduce(Renderer renderer, bool animated) => Reduce(renderer, animated, out _);

        public static int Reduce(Renderer renderer, bool animated, out string reason)
        {
            var source = GetMesh(renderer);
            var materials = renderer.sharedMaterials;
            if (animated) reason = "Material・Mesh がアニメーション対象";
            else if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) reason = "対象外の Renderer";
            else if (source == null) reason = "Mesh が未設定";
            else if (!source.isReadable) reason = "Mesh が読み取り不可";
            else if (materials.Length != source.subMeshCount) reason = "スロット数とサブメッシュ数が不一致";
            else reason = null;
            if (reason != null) return 0;
            var keptMaterials = new List<Material>();
            var indices = new List<List<int>>();
            for (int slot = 0; slot < source.subMeshCount; slot++)
            {
                if (source.GetTopology(slot) != MeshTopology.Triangles)
                {
                    reason = "三角形以外のサブメッシュを含む";
                    return 0;
                }
                var triangles = source.GetIndices(slot, true);
                if (triangles.Length == 0) continue;
                if (keptMaterials.Count == 0 || keptMaterials[keptMaterials.Count - 1] != materials[slot])
                {
                    keptMaterials.Add(materials[slot]);
                    indices.Add(new List<int>());
                }
                indices[indices.Count - 1].AddRange(triangles);
            }
            int removed = materials.Length - keptMaterials.Count;
            if (keptMaterials.Count == 0 || removed == 0)
            {
                reason = keptMaterials.Count == 0 ? "全サブメッシュが空" : "空・結合可能な連続スロットがない";
                return 0;
            }
            var clone = Object.Instantiate(source);
            clone.name = source.name + " (Alice Reduced Slots)";
            clone.subMeshCount = indices.Count;
            for (int slot = 0; slot < indices.Count; slot++)
                clone.SetIndices(indices[slot].ToArray(), MeshTopology.Triangles, slot, false);
            clone.bounds = source.bounds;
            if (renderer is SkinnedMeshRenderer skinned) skinned.sharedMesh = clone;
            else renderer.GetComponent<MeshFilter>().sharedMesh = clone;
            renderer.sharedMaterials = keptMaterials.ToArray();
            return removed;
        }
    }
}
