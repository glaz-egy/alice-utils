using System;
using nadena.dev.ndmf;
using nadena.dev.ndmf.localization;

namespace network.alicelab.unityutils.editor
{
    internal sealed class AliceCompressorError : SimpleError
    {
        public override Localizer Localizer => AliceCompressorLocalization.L;
        public override string TitleKey { get; }
        public override string[] TitleSubst { get; }
        public override string[] DetailsSubst { get; }
        public override ErrorSeverity Severity { get; }

        private AliceCompressorError(string titleKey, ErrorSeverity severity, string[] titleSubst, string[] detailsSubst)
        {
            TitleKey = titleKey;
            Severity = severity;
            TitleSubst = titleSubst;
            DetailsSubst = detailsSubst;
        }

        public static AliceCompressorError CompressFailed(string textureName, Exception e)
        {
            return new AliceCompressorError("atc.compress-failed", ErrorSeverity.NonFatal, new[] { textureName }, new[] { textureName, e.Message });
        }

        public static AliceCompressorError LoadFailed(string textureName, Exception e)
        {
            return new AliceCompressorError("atc.load-failed", ErrorSeverity.NonFatal, new[] { textureName }, new[] { textureName, e.Message });
        }

        public static AliceCompressorError BuildSummary(int textureCount, string bytesSavedFormatted)
        {
            return new AliceCompressorError(
                "atc.build-summary",
                ErrorSeverity.Information,
                new[] { textureCount.ToString(), bytesSavedFormatted },
                Array.Empty<string>()
            );
        }
    }
}
