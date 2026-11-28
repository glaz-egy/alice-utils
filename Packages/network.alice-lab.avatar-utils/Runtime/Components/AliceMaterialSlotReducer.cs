using nadena.dev.ndmf;
using UnityEngine;

namespace network.alicelab.unityutils
{
    [AddComponentMenu("Alice Avatar Utils/Material Slot Reducer")]
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "network.alicelab.unityutils", "network.alice-lab.unity-utils", "AliceMaterialSlotReducer")]
    public sealed class AliceMaterialSlotReducer : MonoBehaviour, INDMFEditorOnly
    {
        [Tooltip("ビルド時に子のRendererの空サブメッシュと、連続して同じマテリアルを使うスロットをまとめます。元のMeshは変更しません。")]
        public bool ReduceSlots = true;
    }
}
