using System.Runtime.Versioning;
using XRatio.Core.Platform;

namespace XRatio.Desktop.Platform;

[SupportedOSPlatform("windows")]
internal sealed class WindowsCertificateAuthorityService : CertificateAuthorityService
{
    public WindowsCertificateAuthorityService(string profileDirectory)
        : this(profileDirectory, new WindowsCertificateStore())
    {
    }

    internal WindowsCertificateAuthorityService(
        string profileDirectory,
        ICertificateTrustStore certificateStore,
        TimeProvider? timeProvider = null)
        : base(
            profileDirectory,
            certificateStore,
            new PlatformCapability(
                true,
                "Windows CurrentUser certificate stores; trust is installed only after explicit confirmation."),
            timeProvider)
    {
    }
}
