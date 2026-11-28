using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    /// <summary>Cached view of the selected VRChat avatar. It is rebuilt only on explicit refresh/selection changes.</summary>
    public sealed class AvatarContext
    {
        public GameObject AvatarRoot { get; }
        public Component Descriptor { get; }
        public Animator Animator { get; }
        public IReadOnlyList<SkinnedMeshRenderer> SkinnedMeshes { get; }
        public IReadOnlyList<MeshRenderer> MeshRenderers { get; }
        public IReadOnlyList<Renderer> Renderers { get; }
        public IReadOnlyList<Material> Materials { get; }
        public IReadOnlyList<Texture> Textures { get; }
        public IReadOnlyList<Component> PhysBones { get; }
        public IReadOnlyList<Component> PhysBoneColliders { get; }
        public IReadOnlyList<Component> Contacts { get; }
        public IReadOnlyList<Component> Constraints { get; }
        public IReadOnlyList<RuntimeAnimatorController> AnimatorControllers { get; }
        public Object ExpressionsMenu { get; }
        public Object ExpressionParameters { get; }

        internal AvatarContext(GameObject root, Component descriptor)
        {
            AvatarRoot = root;
            Descriptor = descriptor;
            Animator = root.GetComponentInChildren<Animator>(true);
            SkinnedMeshes = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            MeshRenderers = root.GetComponentsInChildren<MeshRenderer>(true);
            Renderers = root.GetComponentsInChildren<Renderer>(true);
            Materials = Renderers.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct().ToArray();
            Textures = Materials.SelectMany(CollectTextures).Where(texture => texture != null).Distinct().ToArray();
            var components = root.GetComponentsInChildren<Component>(true).Where(component => component != null).ToArray();
            PhysBones = components.Where(component => IsType(component, "VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone")).ToArray();
            PhysBoneColliders = components.Where(component => IsType(component, "VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider")).ToArray();
            Contacts = components.Where(component => component.GetType().FullName != null && component.GetType().FullName.StartsWith("VRC.SDK3.Dynamics.Contact.Components.")).ToArray();
            Constraints = components.Where(component => component.GetType().FullName != null && component.GetType().FullName.StartsWith("VRC.SDK3.Dynamics.Constraint.Components.")).ToArray();
            AnimatorControllers = AvatarContextBuilder.CollectAnimatorControllers(root, descriptor);
            ExpressionsMenu = AvatarContextBuilder.GetObjectReference(descriptor, "expressionsMenu");
            ExpressionParameters = AvatarContextBuilder.GetObjectReference(descriptor, "expressionParameters");
        }

        public int TriangleCount => SkinnedMeshes.Where(renderer => renderer.sharedMesh != null).Sum(renderer => renderer.sharedMesh.triangles.Length / 3)
            + MeshRenderers.Select(renderer => renderer.GetComponent<MeshFilter>()).Where(filter => filter != null && filter.sharedMesh != null).Sum(filter => filter.sharedMesh.triangles.Length / 3);

        private static IEnumerable<Texture> CollectTextures(Material material)
        {
            foreach (var propertyName in material.GetTexturePropertyNames())
            {
                if (material.GetTexture(propertyName) is Texture texture) yield return texture;
            }
        }

        private static bool IsType(Component component, string fullName) => component.GetType().FullName == fullName;
    }
}
