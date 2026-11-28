using System;
using UnityEngine;

namespace network.alicelab.unityutils
{
    [Serializable]
    public sealed class FrozenTextureOverride
    {
        public Texture2D Texture;

        [Tooltip("このテクスチャをATCの処理対象から除外します。")]
        public bool Skip;

        [Tooltip("有効にすると、有限のForced Sizeを共通設定より優先する長辺の上限として使用します。")]
        public bool OverrideResolution;
        [Tooltip("個別の長辺の上限です。Unlimitedの場合は共通の縮小設定に従います。")]
        public MaxTextureSize ForcedSize = MaxTextureSize.Unlimited;

        [HideInInspector] public bool OverrideFormat;
        [HideInInspector] public ForcedTextureFormat ForcedFormat = ForcedTextureFormat.Auto;
    }
}
