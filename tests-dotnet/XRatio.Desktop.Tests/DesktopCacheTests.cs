using System.Runtime.Versioning;
using System.Text;
using XRatio.Desktop.Platform;

namespace XRatio.Desktop.Tests;

public sealed class DesktopCacheTests
{
    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task HostCertificate_IsReusedThenRenewedBeforeItExpires()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var clock = new AdjustableTimeProvider();
        using var store = new WindowsCertificateStore();
        using var service = new WindowsCertificateAuthorityService(directory.FullPath, store, clock);
        try
        {
            using var first = await service.GetServerCertificateAsync("tracker.test");
            using var reused = await service.GetServerCertificateAsync("tracker.test");
            clock.Offset = TimeSpan.FromDays(29.5);
            using var renewed = await service.GetServerCertificateAsync("tracker.test");

            Assert.Equal(first.Thumbprint, reused.Thumbprint);
            Assert.NotEqual(first.Thumbprint, renewed.Thumbprint);
        }
        finally
        {
            await service.RemoveTrustAsync();
        }
    }

    [Fact]
    public void TorrentNames_ReportOnlyRealChanges()
    {
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var path = Path.Combine(directory.FullPath, "demo.torrent");
        File.WriteAllBytes(path, Encoding.ASCII.GetBytes("d4:infod4:name4:demoee"));
        var catalog = new TorrentNameCatalog([directory.FullPath]);

        Assert.True(catalog.Refresh(force: true));
        Assert.False(catalog.Refresh(force: true));
        File.Delete(path);
        Assert.True(catalog.Refresh(force: true));
    }

    private sealed class AdjustableTimeProvider : TimeProvider
    {
        public TimeSpan Offset { get; set; }

        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Offset;
    }
}