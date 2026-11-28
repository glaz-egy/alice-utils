using System.IO;
using UnityEditor;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal sealed class PresetSection
    {
        public bool IsEditable(AliceTextureCompressor component)
        {
            if (component.LinkedPreset == null)
            {
                return true;
            }

            return PresetRestrictionResolver.IsEditable(PresetRestrictionResolver.Classify(component.LinkedPreset));
        }

        public void DrawGUI(AliceTextureCompressor component)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("プリセット", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                var newPreset = (TextureCompressorPreset)
                    EditorGUILayout.ObjectField("Linked Preset", component.LinkedPreset, typeof(TextureCompressorPreset), false);

                if (newPreset != component.LinkedPreset)
                {
                    Undo.RecordObject(component, "Assign ATC Preset");
                    component.LinkedPreset = newPreset;
                    if (newPreset != null)
                    {
                        CopyPresetIntoComponent(newPreset, component);
                    }
                }

                if (GUILayout.Button("Browse…", GUILayout.Width(70)))
                {
                    PresetScanner
                        .BuildAssignMenu(preset =>
                        {
                            Undo.RecordObject(component, "Assign ATC Preset");
                            component.LinkedPreset = preset;
                            CopyPresetIntoComponent(preset, component);
                        })
                        .ShowAsContext();
                }
            }

            if (component.LinkedPreset == null)
            {
                return;
            }

            var level = PresetRestrictionResolver.Classify(component.LinkedPreset);
            bool editable = PresetRestrictionResolver.IsEditable(level);

            if (!editable)
            {
                SettingsSummaryReadout.DrawReadOnlyBox(component.LinkedPreset);

                string reason = level switch
                {
                    PresetRestrictionLevel.BuiltIn => "同梱プリセット",
                    PresetRestrictionLevel.FromPackage => "パッケージ内アセット",
                    _ => "ロック済み",
                };

                EditorGUILayout.LabelField($"このプリセットは{reason}のため直接編集できません。", EditorStyles.miniLabel);

                if (GUILayout.Button("編集(アンリンクして続行)"))
                {
                    bool proceed = EditorUtility.DisplayDialog(
                        "プリセットをアンリンクしますか？",
                        $"'{component.LinkedPreset.name}' は{reason}のため直接編集できません。\n"
                            + "このコンポーネントをプリセットから切り離し、現在の値をそのまま個別設定として編集を続けます(プリセット自体は変更されません)。",
                        "続行",
                        "キャンセル"
                    );

                    if (proceed)
                    {
                        Undo.RecordObject(component, "Unlink ATC Preset");
                        component.LinkedPreset = null;
                    }
                }

                return;
            }

            if (PresetEditState.SettingsDiffer(component))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("プリセットへ保存"))
                    {
                        CopyComponentIntoPreset(component, component.LinkedPreset);
                        EditorUtility.SetDirty(component.LinkedPreset);
                        AssetDatabase.SaveAssets();
                    }

                    if (GUILayout.Button("破棄して再読込"))
                    {
                        Undo.RecordObject(component, "Reload ATC Preset");
                        CopyPresetIntoComponent(component.LinkedPreset, component);
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("新規プリセットとして保存…"))
                {
                    CreateNewPreset(component);
                }

                if (GUILayout.Button("アンリンク"))
                {
                    Undo.RecordObject(component, "Unlink ATC Preset");
                    component.LinkedPreset = null;
                }
            }
        }

        private static void CreateNewPreset(AliceTextureCompressor component)
        {
            string path = EditorUtility.SaveFilePanelInProject("新規プリセットを作成", "New ATC Preset", "asset", "保存先を選択してください");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var preset = ScriptableObject.CreateInstance<TextureCompressorPreset>();
            CopyComponentIntoPreset(component, preset);
            preset.MenuPath = Path.GetFileNameWithoutExtension(path);

            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(component, "Link New ATC Preset");
            component.LinkedPreset = preset;
        }

        private static void CopyPresetIntoComponent(TextureCompressorPreset preset, AliceTextureCompressor component)
        {
            component.Preset = preset.Preset;
            component.GenerateMipmaps = preset.GenerateMipmaps;
            component.MaxSize = preset.MaxSize;
            component.ResizeMode = preset.ResizeMode;
            component.ResizePercentage = preset.ResizePercentage;
            component.CompressUncompressedTextures = preset.CompressUncompressedTextures;
            component.DetectUnusedTextures = preset.DetectUnusedTextures;
            component.BakeLilToonTextures = preset.BakeLilToonTextures;
            component.MaxConcurrentResizeJobs = preset.MaxConcurrentResizeJobs;
            component.Analysis = JsonUtility.FromJson<AnalysisSettings>(JsonUtility.ToJson(preset.Analysis));
        }

        private static void CopyComponentIntoPreset(AliceTextureCompressor component, TextureCompressorPreset preset)
        {
            preset.Preset = component.Preset;
            preset.GenerateMipmaps = component.GenerateMipmaps;
            preset.MaxSize = component.MaxSize;
            preset.ResizeMode = component.ResizeMode;
            preset.ResizePercentage = component.ResizePercentage;
            preset.CompressUncompressedTextures = component.CompressUncompressedTextures;
            preset.DetectUnusedTextures = component.DetectUnusedTextures;
            preset.BakeLilToonTextures = component.BakeLilToonTextures;
            preset.MaxConcurrentResizeJobs = component.MaxConcurrentResizeJobs;
            preset.Analysis = JsonUtility.FromJson<AnalysisSettings>(JsonUtility.ToJson(component.Analysis));
        }
    }
}
