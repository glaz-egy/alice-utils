using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace network.alicelab.unityutils.editor
{
    [Serializable]
    internal sealed class OptimizationReport
    {
        internal const string SessionKey = "network.alice-lab.avatar-utils.optimization-report.v1";
        public string Avatar, Target, Time;
        public bool HasAtc, HasReducer;
        public List<TextureRow> Textures = new List<TextureRow>();
        public List<RendererRow> Renderers = new List<RendererRow>();
        public long BeforeBytes, AfterBytes;
        private readonly HashSet<int> countedInputs = new HashSet<int>();
        private readonly HashSet<int> countedOutputs = new HashSet<int>();

        [Serializable]
        internal struct TextureData
        {
            public string Name, Format;
            public int Width, Height;
            public long Bytes;
            public TextureData(Texture2D texture)
            {
                Name = texture.name;
                Width = texture.width;
                Height = texture.height;
                Format = texture.format.ToString();
                Bytes = GraphicsFormatUtility.ComputeMipChainSize(Width, Height, texture.graphicsFormat, texture.mipmapCount);
            }
        }

        [Serializable]
        internal struct TextureRow
        {
            public string Scope, AssetPath;
            public TextureData Before, After;
        }

        [Serializable]
        internal struct RendererRow
        {
            public string Path, Type, Reason;
            public int Before, After;
        }

        internal void RecordTexture(string scope, Texture2D input, Texture2D output)
        {
            var row = new TextureRow { Scope = scope, AssetPath = AssetDatabase.GetAssetPath(input),
                Before = new TextureData(input), After = output != null ? new TextureData(output) : default };
            Textures.Add(row);
            if (countedInputs.Add(input.GetInstanceID())) BeforeBytes += row.Before.Bytes;
            if (output != null && countedOutputs.Add(output.GetInstanceID())) AfterBytes += row.After.Bytes;
        }

        internal static string PathOf(Transform transform, Transform root) =>
            transform == root ? "(ルート)" : AnimationUtility.CalculateTransformPath(transform, root);

        internal void Publish(GameObject root)
        {
            if (!HasAtc && !HasReducer) return;
            Avatar = root.name;
            Target = EditorUserBuildSettings.activeBuildTarget.ToString();
            Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            SessionState.SetString(SessionKey, JsonUtility.ToJson(this));
        }

        internal static OptimizationReport Latest()
        {
            var json = SessionState.GetString(SessionKey, "");
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<OptimizationReport>(json);
        }
    }
}
