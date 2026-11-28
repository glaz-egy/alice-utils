using UnityEngine;

namespace network.alicelab.unityutils
{
    [CreateAssetMenu(fileName = "New ATC Preset", menuName = "Alice Unity Utils/ATC Compression Preset")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.avatarutils", "network.alice-lab.avatar-utils", "TextureCompressorPreset")]
    public sealed class TextureCompressorPreset : ScriptableObject
    {
        [HideInInspector]
        public CompressionPreset Preset = CompressionPreset.Balanced;
        [HideInInspector]
        public bool GenerateMipmaps = true;
        public MaxTextureSize MaxSize = MaxTextureSize.Unlimited;
        public TextureResizeMode ResizeMode = TextureResizeMode.MaxResolution;
        [Range(1f, 100f)]
        public float ResizePercentage = 50f;
        public bool CompressUncompressedTextures = true;
        public bool DetectUnusedTextures = true;
        public bool BakeLilToonTextures = true;
        [HideInInspector]
        public AnalysisSettings Analysis = new AnalysisSettings();

        [Tooltip("PowerShell リサイズの最大同時実行数。1 は逐次実行です。CPU とメモリの使用量に応じて調整してください。")]
        [Range(1, 16)]
        [UnityEngine.Serialization.FormerlySerializedAs("MaxConcurrentCompressionJobs")]
        public int MaxConcurrentResizeJobs = 4;

        [Tooltip("有効にすると、このプリセットをコンポーネントに割り当てたユーザーは直接編集できなくなります。")]
        public bool Lock;

        [TextArea]
        public string Description;

        [Tooltip("プリセット選択メニューでの表示パス(\"/\" 区切り)。空の場合はメニューに表示されません。")]
        public string MenuPath;

        public int MenuOrder;
    }
}
