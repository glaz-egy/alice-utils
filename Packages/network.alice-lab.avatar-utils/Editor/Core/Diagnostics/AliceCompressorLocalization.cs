using System.Collections.Generic;
using nadena.dev.ndmf.localization;

namespace network.alicelab.unityutils.editor
{
    internal static class AliceCompressorLocalization
    {
        private static readonly Dictionary<string, string> Strings = new Dictionary<string, string>
        {
            ["atc.compress-failed"] = "Failed to compress texture '{0}'.",
            ["atc.compress-failed:description"] = "{1}",
            ["atc.compress-failed:hint"] = "Check that the texture is a valid image and that no antivirus software is blocking the bundled compressor executables. The original (uncompressed) texture is used for this one texture.",
            ["atc.load-failed"] = "Failed to load the compressed result for texture '{0}'.",
            ["atc.load-failed:description"] = "{1}",
            ["atc.build-summary"] = "ATC compressed {0} texture(s), saving approximately {1}.",
        };

        public static readonly Localizer L = new Localizer(
            "en-US",
            () => new List<(string, System.Func<string, string>)> { ("en-US", key => Strings.TryGetValue(key, out var v) ? v : null) }
        );
    }
}
