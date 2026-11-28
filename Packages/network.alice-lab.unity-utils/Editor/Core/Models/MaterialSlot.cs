using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal readonly struct MaterialSlot
    {
        public readonly Renderer Renderer;
        public readonly int Index;

        public MaterialSlot(Renderer renderer, int index)
        {
            Renderer = renderer;
            Index = index;
        }
    }
}
