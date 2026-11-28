using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEngine;

namespace network.alicelab.unityutils
{
    [AddComponentMenu("Alice Avatar Utils/ATC Alice Texture Compressor")]
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.unityutils", "network.alice-lab.unity-utils", "AliceTextureCompressor")]
    public sealed class AliceTextureCompressor : MonoBehaviour, INDMFEditorOnly
    {
        [Tooltip("旧設定の保存用です。現在の処理では使用しません。")]
        [HideInInspector]
        public CompressionPreset Preset = CompressionPreset.Balanced;

        [Tooltip("旧設定の保存用です。ミップマップは元テクスチャの設定を引き継ぎます。")]
        [HideInInspector]
        public bool GenerateMipmaps = true;

        [Tooltip("解像度方式で使う長辺の上限です。Unlimited は上限を設けません。GPU圧縮のサイズ制約により数px縮小する場合があります。")]
        public MaxTextureSize MaxSize = MaxTextureSize.Unlimited;

        [Tooltip("解像度の上限、または元の幅・高さに対する割合で縮小します。")]
        public TextureResizeMode ResizeMode = TextureResizeMode.MaxResolution;

        [Tooltip("元の幅・高さに対する割合 (%)。50 なら各辺を半分にします。")]
        [Range(1f, 100f)]
        public float ResizePercentage = 50f;

        [Tooltip("非圧縮の RGB/RGBA テクスチャを PC では BC7、Android/iOS では ASTC 6x6 に圧縮します。")]
        public bool CompressUncompressedTextures = true;

        [Tooltip("アニメーションと除外設定を保護し、lilToon が未使用と判断したテクスチャ参照を除去します。")]
        public bool DetectUnusedTextures = true;

        [Tooltip("アニメーションされていない lilToon の色調整・対応レイヤー・アルファマスクを同じ解像度で焼き込みます。")]
        public bool BakeLilToonTextures = true;

        [Tooltip("圧縮対象から除外するテクスチャ。")]
        public List<Texture2D> ExcludedTextures = new List<Texture2D>();

        [Tooltip("アセットパスにこの文字列を含むテクスチャは圧縮対象から除外します。")]
        public List<string> ExcludedPaths = new List<string>();

        [Tooltip("割り当て時に設定をコピーするプリセットです。変更後は保存・再読込で同期します。ビルドはこのコンポーネントの値を使用します。")]
        public TextureCompressorPreset LinkedPreset;

        [HideInInspector] // Retained for existing serialized presets; resizing uses ResizeMode.
        public AnalysisSettings Analysis = new AnalysisSettings();

        [Tooltip("テクスチャごとの除外と解像度上限の設定です。共通プリセットには保存しません。")]
        public List<FrozenTextureOverride> FrozenOverrides = new List<FrozenTextureOverride>();

        [Tooltip("PowerShell リサイズの最大同時実行数。1 は逐次実行です。CPU とメモリの使用量に応じて調整してください。")]
        [Range(1, 16)]
        [UnityEngine.Serialization.FormerlySerializedAs("MaxConcurrentCompressionJobs")]
        public int MaxConcurrentResizeJobs = 4;
    }
}
