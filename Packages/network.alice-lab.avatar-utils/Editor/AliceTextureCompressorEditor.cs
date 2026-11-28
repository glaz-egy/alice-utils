using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    [CustomEditor(typeof(AliceTextureCompressor))]
    internal sealed class AliceTextureCompressorEditor : Editor
    {
        private SerializedProperty _maxSize;
        private SerializedProperty _maxConcurrentResizeJobs;
        private SerializedProperty _excludedTextures;
        private SerializedProperty _excludedPaths;
        private SerializedProperty _resizeMode;
        private SerializedProperty _resizePercentage;
        private SerializedProperty _frozenOverrides;
        private SerializedProperty _compressUncompressed;
        private SerializedProperty _detectUnused;
        private SerializedProperty _bakeLilToon;

        private readonly PreviewSection _previewSection = new PreviewSection();
        private readonly PresetSection _presetSection = new PresetSection();

        private void OnEnable()
        {
            _maxSize = serializedObject.FindProperty(nameof(AliceTextureCompressor.MaxSize));
            _maxConcurrentResizeJobs = serializedObject.FindProperty(nameof(AliceTextureCompressor.MaxConcurrentResizeJobs));
            _excludedTextures = serializedObject.FindProperty(nameof(AliceTextureCompressor.ExcludedTextures));
            _excludedPaths = serializedObject.FindProperty(nameof(AliceTextureCompressor.ExcludedPaths));
            _resizeMode = serializedObject.FindProperty(nameof(AliceTextureCompressor.ResizeMode));
            _resizePercentage = serializedObject.FindProperty(nameof(AliceTextureCompressor.ResizePercentage));
            _frozenOverrides = serializedObject.FindProperty(nameof(AliceTextureCompressor.FrozenOverrides));
            _compressUncompressed = serializedObject.FindProperty(nameof(AliceTextureCompressor.CompressUncompressedTextures));
            _detectUnused = serializedObject.FindProperty(nameof(AliceTextureCompressor.DetectUnusedTextures));
            _bakeLilToon = serializedObject.FindProperty(nameof(AliceTextureCompressor.BakeLilToonTextures));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "NDMFビルド時に、このGameObject以下のRendererが参照するテクスチャを縮小・最適化します。"
                    + "元のアセットは変更せず、ミップマップ・色空間・サンプリング設定を引き継ぎます。"
                    + "画像リサイズにはWindows PowerShellを使用します。Unlimitedでも、有効なGPU圧縮やlilToonの最適化は適用します。",
                MessageType.Info
            );

            var component = (AliceTextureCompressor)target;
            _presetSection.DrawGUI(component);
            bool editable = _presetSection.IsEditable(component);

            using (new EditorGUI.DisabledScope(!editable))
            {
                EditorGUILayout.Space();
                _resizeMode.enumValueIndex = EditorGUILayout.Popup("縮小方法", _resizeMode.enumValueIndex,
                    new[] { "指定解像度以下（長辺）", "指定割合以下（幅・高さ）" });
                if ((TextureResizeMode)_resizeMode.enumValueIndex == TextureResizeMode.Percentage)
                    EditorGUILayout.PropertyField(_resizePercentage, new GUIContent("元のサイズに対する割合 (%)"));
                else
                    EditorGUILayout.PropertyField(_maxSize, new GUIContent("長辺の上限"));

                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(_maxConcurrentResizeJobs, new GUIContent("リサイズの並列数"));
                EditorGUILayout.Space();
                EditorGUILayout.PropertyField(_compressUncompressed, new GUIContent("非圧縮テクスチャをGPU圧縮"));
                EditorGUILayout.PropertyField(_detectUnused, new GUIContent("未使用テクスチャ参照を除去"));
                EditorGUILayout.PropertyField(_bakeLilToon, new GUIContent("lilToonテクスチャを焼き込み"));
                EditorGUILayout.PropertyField(_excludedTextures, true);
                EditorGUILayout.PropertyField(_excludedPaths, true);
                EditorGUILayout.PropertyField(_frozenOverrides, true);
            }

            serializedObject.ApplyModifiedProperties();

            _previewSection.DrawGUI(component);
        }
    }
}
