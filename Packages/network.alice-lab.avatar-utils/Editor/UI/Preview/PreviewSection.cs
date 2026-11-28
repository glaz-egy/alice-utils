using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class PreviewSection
    {
        private List<TexturePreviewEntry> _entries;
        private PreviewGenerator.Summary _summary;
        private bool _hasResult;
        private string _searchFilter = "";
        private bool _toCompressFoldout = true;
        private bool _frozenFoldout;
        private bool _skippedFoldout;

        public void DrawGUI(AliceTextureCompressor component)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("テクスチャ最適化プレビュー", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("現在 Renderer に設定されたマテリアルの解像度・GPU圧縮の概算です。"
                + "アニメーション内の参照追加、未使用参照の除去、lilToon の焼き込みは NDMF ビルド時に評価します。", MessageType.Info);

            if (GUILayout.Button(_hasResult ? "プレビューを再生成" : "プレビューを生成"))
            {
                var (entries, summary) = PreviewGenerator.Generate(component);
                _entries = entries;
                _summary = summary;
                _hasResult = true;
            }

            if (!_hasResult || _entries == null)
            {
                return;
            }

            float savingsPercent = _summary.OriginalBytes > 0 ? 100f * (1f - _summary.PredictedBytes / (float)_summary.OriginalBytes) : 0f;
            EditorGUILayout.HelpBox(
                $"対象内のテクスチャデータ量: {FormatBytes(_summary.OriginalBytes)} → 処理後の概算: {FormatBytes(_summary.PredictedBytes)} ({(savingsPercent >= 0 ? $"{savingsPercent:F1}% 削減" : $"{-savingsPercent:F1}% 増加")})\n"
                    + $"共通設定: {_summary.ToCompressCount} / 個別解像度設定: {_summary.FrozenCount} / 対象外: {_summary.SkippedCount}\n"
                    + "非圧縮 RGB/RGBA の圧縮先は PC が BC7、Android/iOS が ASTC 6x6 です。"
                    + "Android/iOS では DXT1・DXT5・BC7 を ASTC 6x6、BC4・BC5 を EAC、DXT Crunch を ETC Crunch に変換します。"
                    + "GPU圧縮する画像は指定上限以下の 4px 単位に揃えます。新規圧縮では100%・Unlimitedでも数px縮小する場合があります。"
                    + "圧縮する画像の一辺が4px未満になる場合はRGBA32を使用します。"
                    + "表示は対象外を除く、ミップマップを含むデータ量です。PNGのファイルサイズやアバターのダウンロード容量とは異なります。",
                MessageType.Info
            );

            _searchFilter = EditorGUILayout.TextField("検索", _searchFilter);

            var toCompress = new List<TexturePreviewEntry>();
            var frozen = new List<TexturePreviewEntry>();
            var skipped = new List<TexturePreviewEntry>();

            foreach (var entry in _entries)
            {
                if (
                    !string.IsNullOrEmpty(_searchFilter)
                    && entry.Source != null
                    && entry.Source.name.IndexOf(_searchFilter, StringComparison.OrdinalIgnoreCase) < 0
                )
                {
                    continue;
                }

                if (entry.Reason != TextureExclusionResolver.ExclusionReason.None)
                {
                    skipped.Add(entry);
                }
                else if (entry.IsFrozen)
                {
                    frozen.Add(entry);
                }
                else
                {
                    toCompress.Add(entry);
                }
            }

            _toCompressFoldout = EditorGUILayout.Foldout(_toCompressFoldout, $"共通設定 ({toCompress.Count})", true);
            if (_toCompressFoldout)
            {
                foreach (var entry in toCompress)
                {
                    DrawEntry(entry, component);
                }
            }

            _frozenFoldout = EditorGUILayout.Foldout(_frozenFoldout, $"個別解像度設定 ({frozen.Count})", true);
            if (_frozenFoldout)
            {
                foreach (var entry in frozen)
                {
                    DrawEntry(entry, component);
                }
            }

            _skippedFoldout = EditorGUILayout.Foldout(_skippedFoldout, $"対象外 ({skipped.Count})", true);
            if (_skippedFoldout)
            {
                foreach (var entry in skipped)
                {
                    DrawSkippedEntry(entry);
                }
            }
        }

        private static void DrawEntry(TexturePreviewEntry entry, AliceTextureCompressor component)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var thumb = entry.Source != null ? AssetPreview.GetAssetPreview(entry.Source) ?? AssetPreview.GetMiniThumbnail(entry.Source) : null;
                if (thumb != null)
                {
                    GUILayout.Label(thumb, GUILayout.Width(32), GUILayout.Height(32));
                }

                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Label(entry.Source != null ? entry.Source.name : "(missing)", EditorStyles.boldLabel);

                    GUILayout.Label(
                        $"{entry.OriginalWidth}x{entry.OriginalHeight} → {entry.PredictedWidth}x{entry.PredictedHeight}  "
                            + $"({entry.PredictedFormat}, {FormatBytes(entry.PredictedBytes)})"
                    );
                }

                if (entry.IsFrozen)
                {
                    if (GUILayout.Button("指定解除", GUILayout.Width(70)))
                    {
                        component.FrozenOverrides.RemoveAll(f => f.Texture == entry.Source);
                    }
                }
                else
                {
                    if (GUILayout.Button("個別指定", GUILayout.Width(70)))
                    {
                        component.FrozenOverrides.Add(
                            new FrozenTextureOverride
                            {
                                Texture = entry.Source,
                                OverrideResolution = true,
                                ForcedSize = ClosestMaxTextureSize(Mathf.Max(entry.PredictedWidth, entry.PredictedHeight)),
                            }
                        );
                    }
                }
            }
        }

        private static void DrawSkippedEntry(TexturePreviewEntry entry)
        {
            EditorGUILayout.LabelField($"{(entry.Source != null ? entry.Source.name : "(missing)")}: {DescribeReason(entry.Reason)}");
        }

        private static string DescribeReason(TextureExclusionResolver.ExclusionReason reason)
        {
            switch (reason)
            {
                case TextureExclusionResolver.ExclusionReason.ExcludedTexture:
                    return "除外リストに含まれています";
                case TextureExclusionResolver.ExclusionReason.ExcludedPath:
                    return "除外パスに一致しました";
                case TextureExclusionResolver.ExclusionReason.Frozen:
                    return "個別設定のSkipで除外されています";
                default:
                    return "対象外";
            }
        }

        private static MaxTextureSize ClosestMaxTextureSize(int size)
        {
            foreach (var candidate in new[] { MaxTextureSize.Size256, MaxTextureSize.Size512, MaxTextureSize.Size1024, MaxTextureSize.Size2048, MaxTextureSize.Size4096 })
            {
                if (size <= (int)candidate)
                {
                    return candidate;
                }
            }

            return MaxTextureSize.Unlimited;
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB" };
            double value = bytes;
            int unitIndex = 0;
            while (value >= 1024 && unitIndex < units.Length - 1)
            {
                value /= 1024;
                unitIndex++;
            }

            return $"{value:F1} {units[unitIndex]}";
        }
    }
}
