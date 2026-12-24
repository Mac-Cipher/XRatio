using System.Runtime.Versioning;
using XRatio.Core.Platform;

namespace XRatio.Desktop.Platform;

[SupportedOSPlatform("linux")]
internal sealed class LinuxCertificateAuthorityService : CertificateAuthorityService
{
    public LinuxCertificateAuthorityService(string profileDirectory, LinuxTrustLayout layout)
        : this(profileDirectory, new LinuxCertificateStore(profileDirectory, layout, LinuxCertificateStore.ChangeSystemTrust))
    {
    }

    internal LinuxCertificateAuthorityService(string profileDirectory, ICertificateTrustStore certificateStore)
        : base(
            profileDirectory,
            certificateStore,
            new PlatformCapability(
                true,
                "Linux system certificate store; trust is installed only after explicit confirmation and an administrator password."),
            timeProvider: null)
    {
    }

    // The administrator prompt blocks its caller until the user answers, so it
    // must never run on the interface thread.
    public override Task RequestTrustAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => base.RequestTrustAsync(cancellationToken), cancellationToken);

    public override Task RemoveTrustAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => base.RemoveTrustAsync(cancellationToken), cancellationToken);
}
