using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;

[assembly: ExportsPlugin(typeof(network.alicelab.unityutils.editor.AliceTextureCompressorPlugin))]

namespace network.alicelab.unityutils.editor
{
    internal sealed class AliceTextureCompressorPlugin : Plugin<AliceTextureCompressorPlugin>
    {
        public override string DisplayName => "ATC Alice Texture Compressor";

        public override string QualifiedName => "network.alice-lab.unity-utils.texture-compressor";

        protected override void Configure()
        {
            // NDMF treats these plugin IDs as optional ordering constraints, not package dependencies.
            InPhase(BuildPhase.Optimizing)
                .AfterPlugin("nadena.dev.modular-avatar")
                .AfterPlugin("net.rs64.tex-trans-tool")
                .BeforePlugin("com.anatawa12.avatar-optimizer")
                .WithRequiredExtensions(
                    new[] { typeof(AnimatorServicesContext) },
                    sequence => { sequence.Run(AliceTextureCompressorPass.Instance); }
                );
        }
    }
}
