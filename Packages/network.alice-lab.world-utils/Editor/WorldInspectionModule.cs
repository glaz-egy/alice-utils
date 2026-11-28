using System.Collections.Generic;
using network.alicelab.unityutils.modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace network.alicelab.worldutils.editor
{
    public sealed class WorldInspectionModule : IEditorModule
    {
        public ModuleDescriptor Descriptor => new ModuleDescriptor("network.alice-lab.world-utils",
            "Alice World Utils", "1.0.0", FeatureArea.World);

        public IReadOnlyList<IFeatureDefinition> GetFeatures() => new[] { new InspectionFeature() };

        private sealed class InspectionFeature : IFeatureDefinition, IReadOnlyFeature
        {
            public string Id => "network.alice-lab.world-utils.inspection";
            public string DisplayName => "ワールド点検";
            public int SortOrder => 0;
            public bool IsAvailable(IProjectContext context) => true;
            public IFeatureView CreateView() => new WorldInspectionView();
        }
    }

    internal sealed class WorldInspectionView : IUIToolkitFeatureView
    {
        private readonly Label sceneName = new Label();
        private readonly Label status = new Label();
        private readonly FloatField distance = new FloatField("床の検査距離 (m)") { value = 2f };
        private readonly LayerMaskField layers = new LayerMaskField("床の対象レイヤー", Physics.DefaultRaycastLayers);
        private List<InspectionFinding> findings = new List<InspectionFinding>();
        private readonly ListView results = new ListView();
        private Scene scene;

        public void OnOpen() => EditorSceneManager.activeSceneChangedInEditMode += SceneChanged;
        public void OnClose() => EditorSceneManager.activeSceneChangedInEditMode -= SceneChanged;
        public void OnGUI() { }

        public VisualElement CreateRoot()
        {
            var root = new VisualElement();
            root.Add(sceneName);
            if (WorldInspection.CheckSpawns != null)
            {
                root.Add(distance);
                root.Add(layers);
                distance.RegisterValueChangedCallback(_ => ClearResults());
                layers.RegisterValueChangedCallback(_ => ClearResults());
            }

            root.Add(new Button(Inspect) { text = "点検" });
            root.Add(status);
            results.selectionType = SelectionType.None;
            results.fixedItemHeight = 46;
            results.makeItem = MakeRow;
            results.bindItem = (element, index) =>
            {
                var row = (Button)element;
                var finding = findings[index];
                row.userData = finding;
                row.text = finding.Path + "\n" + finding.Detail;
                row.tooltip = row.text;
            };
            root.Add(results);
            SceneChanged(default, SceneManager.GetActiveScene());
            return root;
        }

        private Button MakeRow()
        {
            var row = new Button();
            row.style.unityTextAlign = TextAnchor.MiddleLeft;
            row.clicked += () =>
            {
                if (row.userData is InspectionFinding finding && !finding.SelectInScene(scene))
                    status.text = "対象が移動または削除されました。もう一度点検してください。";
            };
            return row;
        }

        private void SceneChanged(Scene previous, Scene next)
        {
            scene = next;
            sceneName.text = "対象シーン　" + (string.IsNullOrEmpty(scene.name) ? "無題" : scene.name);
            ClearResults();
        }

        private void ClearResults()
        {
            findings.Clear();
            ShowResults();
            status.text = "未点検";
        }

        private void Inspect()
        {
            if (WorldInspection.CheckSpawns != null && (!(distance.value > 0) || float.IsInfinity(distance.value)))
            {
                status.text = "床の検査距離には 0 より大きい有限の値を指定してください。";
                return;
            }

            findings = WorldInspection.Scan(scene, distance.value, layers.value);
            status.text = $"点検結果　{findings.Count} 件";
            ShowResults();
        }

        private void ShowResults()
        {
            results.itemsSource = findings;
            results.style.height = Mathf.Min(findings.Count, 8) * results.fixedItemHeight;
            results.RefreshItems();
        }
    }
}
