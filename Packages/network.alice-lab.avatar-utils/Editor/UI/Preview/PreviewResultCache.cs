using System.Collections.Generic;

namespace network.alicelab.unityutils.editor
{
    // A plain, hand-rolled LRU cache. Being a static field, it is naturally cleared on domain reload.
    internal static class PreviewResultCache
    {
        private const int Capacity = 512;

        private static readonly Dictionary<PreviewCacheKey, LinkedListNode<KeyValuePair<PreviewCacheKey, TexturePreviewEntry>>> Map =
            new Dictionary<PreviewCacheKey, LinkedListNode<KeyValuePair<PreviewCacheKey, TexturePreviewEntry>>>();

        private static readonly LinkedList<KeyValuePair<PreviewCacheKey, TexturePreviewEntry>> Order =
            new LinkedList<KeyValuePair<PreviewCacheKey, TexturePreviewEntry>>();

        public static bool TryGet(PreviewCacheKey key, out TexturePreviewEntry entry)
        {
            if (Map.TryGetValue(key, out var node))
            {
                Order.Remove(node);
                Order.AddFirst(node);
                entry = node.Value.Value;
                return true;
            }

            entry = null;
            return false;
        }

        public static void Set(PreviewCacheKey key, TexturePreviewEntry entry)
        {
            if (Map.TryGetValue(key, out var existing))
            {
                Order.Remove(existing);
            }

            var node = Order.AddFirst(new KeyValuePair<PreviewCacheKey, TexturePreviewEntry>(key, entry));
            Map[key] = node;

            while (Map.Count > Capacity)
            {
                var last = Order.Last;
                Order.RemoveLast();
                Map.Remove(last.Value.Key);
            }
        }

        public static void Clear()
        {
            Map.Clear();
            Order.Clear();
        }
    }
}
