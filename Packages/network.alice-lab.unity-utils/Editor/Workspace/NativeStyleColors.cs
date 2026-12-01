using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    internal sealed class NativeStyleColors : IDisposable
    {
        private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Assembly EditorAssembly = typeof(EditorGUI).Assembly;
        private static readonly Type Painter = EditorAssembly.GetType("UnityEditor.StyleSheets.StylePainter");
        private static readonly Type StyleBlock = EditorAssembly.GetType("UnityEditor.StyleSheets.StyleBlock");
        private static readonly Type Keywords = EditorAssembly.GetType("UnityEditor.StyleSheets.StyleCatalogKeyword");
        private static readonly Type StyleValue = EditorAssembly.GetType("UnityEditor.StyleSheets.StyleValue");
        private static readonly FieldInfo DrawHandler = typeof(GUIStyle).GetField("onDraw", StaticMembers);
        private static readonly Type DrawStates = DrawHandler?.FieldType.GetMethod("Invoke")?.GetParameters()[3].ParameterType;
        private static readonly FieldInfo On = DrawStates?.GetField("on", InstanceMembers);
        private static readonly FieldInfo Hover = DrawStates?.GetField("isHover", InstanceMembers);
        private static readonly MethodInfo FindBlock = Painter?.GetMethod("FindBlock", StaticMembers);
        private static readonly MethodInfo DrawBlock = Painter?.GetMethod("DrawBlock", StaticMembers);
        private static readonly MethodInfo BlockName = EditorAssembly.GetType("UnityEditor.StyleSheets.GUIStyleExtensions")
            ?.GetMethod("StyleNameToBlockName", StaticMembers, null, new[] { typeof(string), typeof(bool) }, null);
        private static readonly MethodInfo IsValid = StyleBlock?.GetMethod("IsValid", InstanceMembers);
        private static readonly FieldInfo BlockValues = StyleBlock?.GetField("values", InstanceMembers);
        private static readonly FieldInfo BlockStates = StyleBlock?.GetField("states", InstanceMembers);
        private static readonly FieldInfo BlockCatalog = StyleBlock?.GetField("catalog", InstanceMembers);
        private static readonly FieldInfo CatalogBuffers = BlockCatalog?.FieldType.GetField("<buffers>k__BackingField", InstanceMembers);
        private static readonly FieldInfo BufferColors = CatalogBuffers?.FieldType.GetField("colors", InstanceMembers);
        private static readonly FieldInfo ValueKey = StyleValue?.GetField("key", InstanceMembers);
        private static readonly FieldInfo ValueType = StyleValue?.GetField("type", InstanceMembers);
        private static readonly object ColorValue = ValueType?.FieldType.GetField("Color", StaticMembers)?.GetValue(null);
        private static readonly FieldInfo ValueIndex = StyleValue?.GetField("index", InstanceMembers);
        private static readonly ConstructorInfo BlockConstructor = BlockValues == null || BlockStates == null || BlockCatalog == null ? null
            : StyleBlock.GetConstructor(InstanceMembers, null, new[] { typeof(int), BlockStates.FieldType, BlockValues.FieldType, BlockCatalog.FieldType }, null);
        private static readonly int? BackgroundKey = Keyword("backgroundColor");
        private static readonly HashSet<int> BorderKeys = new HashSet<int>();
        private static readonly Dictionary<string, int?> BlockIds = new Dictionary<string, int?>();
        private static readonly Dictionary<(Array values, Array states, object catalog, Color32 color, bool opaque), object> TintedBlocks =
            new Dictionary<(Array, Array, object, Color32, bool), object>();
        private static readonly object DefaultState = DrawStates == null ? null : Activator.CreateInstance(DrawStates);

        private readonly Dictionary<GUIStyle, (int id, Color normal, Color selected, bool interactive)> styles =
            new Dictionary<GUIStyle, (int, Color, Color, bool)>();
        private Delegate previous, wrapper;

        static NativeStyleColors()
        {
            foreach (var name in new[] { "borderColor", "borderLeftColor", "borderTopColor", "borderRightColor", "borderBottomColor" })
                if (Keyword(name) is int key) BorderKeys.Add(key);
        }

        private static int? Keyword(string name) => (int?)Keywords?.GetField(name, StaticMembers)?.GetValue(null);

        internal bool Register(GUIStyle style, Color normal, Color selected, bool interactive)
        {
            if ((normal.a <= 0 && selected.a <= 0) || style.normal.background || string.IsNullOrEmpty(style.name) ||
                FindBlock == null || DrawBlock == null || BlockName == null || IsValid == null || BlockConstructor == null ||
                CatalogBuffers == null || BufferColors == null || ValueKey == null || ColorValue == null || ValueIndex == null ||
                !BackgroundKey.HasValue || On == null) return false;

            if (!BlockIds.TryGetValue(style.name, out var id))
            {
                int hash = ((string)BlockName.Invoke(null, new object[] { style.name, false })).GetHashCode();
                var block = FindBlock.Invoke(null, new[] { (object)hash, DefaultState });
                id = (bool)IsValid.Invoke(block, null) ? hash : (int?)null;
                BlockIds.Add(style.name, id);
            }
            if (!id.HasValue) return false;
            if (wrapper == null)
            {
                previous = DrawHandler.GetValue(null) as Delegate;
                if (previous?.Method.DeclaringType != Painter || previous.GetInvocationList().Length != 1) return false;
                wrapper = (Delegate)GetType().GetMethod(nameof(CreateHandler), InstanceMembers)
                    .MakeGenericMethod(DrawStates).Invoke(this, null);
                DrawHandler.SetValue(null, wrapper);
            }
            styles[style] = (id.Value, normal, selected, interactive);
            return true;
        }

        private Delegate CreateHandler<T>() where T : struct
        {
            var drawNative = (Func<GUIStyle, Rect, GUIContent, T, bool>)previous.Method.CreateDelegate(
                typeof(Func<GUIStyle, Rect, GUIContent, T, bool>), previous.Target);
            Func<GUIStyle, Rect, GUIContent, T, bool> draw = (style, rect, content, state) =>
            {
                if (!styles.TryGetValue(style, out var tint) || style.normal.background)
                    return drawNative(style, rect, content, state);
                object boxedState = state;
                var color = (bool)On.GetValue(boxedState) ? tint.selected : tint.normal;
                if (color.a <= 0) return drawNative(style, rect, content, state);
                if (tint.interactive && Hover?.GetValue(boxedState) is true) color = HoverColor(color);

                var block = FindBlock.Invoke(null, new[] { (object)tint.id, boxedState });
                if (!(bool)IsValid.Invoke(block, null)) return drawNative(style, rect, content, state);
                var tinted = TintBlock(tint.id, block, color, tint.interactive);
                if (tinted == null) return drawNative(style, rect, content, state);
                DrawBlock.Invoke(null, new[] { style, tinted, rect, content, boxedState });
                return true;
            };
            return draw.Method.CreateDelegate(DrawHandler.FieldType, draw.Target);
        }

        private static object TintBlock(int id, object block, Color32 tint, bool opaque)
        {
            var values = (Array)BlockValues.GetValue(block);
            var states = (Array)BlockStates.GetValue(block);
            var catalog = BlockCatalog.GetValue(block);
            var cacheKey = (values, states, catalog, tint, opaque);
            if (TintedBlocks.TryGetValue(cacheKey, out var cached)) return cached;

            var buffers = CatalogBuffers.GetValue(catalog);
            var nativeColors = (Color[])BufferColors.GetValue(buffers);
            var colors = new List<Color>(nativeColors);
            var recolored = (Array)values.Clone();
            Color target = tint;
            for (int i = 0; i < recolored.Length; ++i)
            {
                var value = recolored.GetValue(i);
                if (!Equals(ValueType.GetValue(value), ColorValue)) continue;
                int key = (int)ValueKey.GetValue(value);
                if (key != BackgroundKey && !BorderKeys.Contains(key)) continue;
                var original = nativeColors[(int)ValueIndex.GetValue(value)];
                bool background = key == BackgroundKey;
                if (original.a <= 0 && !(opaque && background)) continue;
                var color = background ? target : DarkerBorder(target);
                color = Color.Lerp(original.a > 0 ? original : WorkspaceWindow.BackgroundColor(EditorGUIUtility.isProSkin), color, target.a);
                color.a = opaque && background ? 1 : original.a;
                ValueIndex.SetValue(value, colors.Count);
                recolored.SetValue(value, i);
                colors.Add(color);
            }

            object result = null;
            if (colors.Count != nativeColors.Length)
            {
                // Keep the original block's positions, borders, and artwork. Only its color indices use our copy.
                var scopedCatalog = Activator.CreateInstance(BlockCatalog.FieldType, true);
                BufferColors.SetValue(buffers, colors.ToArray());
                CatalogBuffers.SetValue(scopedCatalog, buffers);
                result = BlockConstructor.Invoke(new[] { (object)id, states, recolored, scopedCatalog });
            }
            TintedBlocks.Add(cacheKey, result);
            return result;
        }

        internal static Color DarkerBorder(Color tint) => new Color(tint.r * .74f, tint.g * .74f, tint.b * .74f, tint.a);

        internal static Color HoverColor(Color tint)
        {
            var shade = tint.grayscale < .55f ? Color.white : Color.black;
            var color = Color.Lerp(tint, shade, .12f);
            color.a = tint.a;
            return color;
        }

        internal static void Clear()
        {
            TintedBlocks.Clear();
            BlockIds.Clear();
        }

        public void Dispose()
        {
            if (wrapper != null && ReferenceEquals(DrawHandler.GetValue(null), wrapper))
                DrawHandler.SetValue(null, previous);
        }
    }
}
