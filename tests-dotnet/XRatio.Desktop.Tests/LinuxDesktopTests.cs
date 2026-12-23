using System.Runtime.Versioning;
using System.Security.Cryptography.X509Certificates;
using XRatio.Desktop.Platform;

namespace XRatio.Desktop.Tests;

public sealed class LinuxDesktopTests
{
    [Theory]
    [InlineData("selawk")]
    [InlineData("selawksb")]
    [InlineData("selawkb")]
    public void InterfaceFont_IsEmbeddedWhereTheInterfaceLooksForIt(string font)
    {
        // Without it the Linux window cannot open at all.
        using var resources = typeof(App).Assembly.GetManifestResourceStream("!AvaloniaResources");
        Assert.NotNull(resources);
        using var reader = new StreamReader(resources, System.Text.Encoding.Latin1);

        Assert.Contains($"/Assets/Fonts/{font}.ttf", reader.ReadToEnd());
    }

    [Fact]
    public async Task Certificates_TrustIssueAndRemove_KeepTheKeyPrivate()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var system = new FakeSystemTrust(directory.FullPath);
        var profile = Path.Combine(directory.FullPath, "profile");
        using var service = new LinuxCertificateAuthorityService(
            profile,
            new LinuxCertificateStore(profile, system.Layout, system.Change));

        await service.RequestTrustAsync();

        Assert.True(await service.IsTrustedAsync());
        var tls = Path.Combine(profile, "tls");
        var key = Assert.Single(Directory.GetFiles(tls, "*.pfx"));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(key));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(tls));
        var anchor = Assert.Single(Directory.GetFiles(system.Layout.AnchorDirectory));
        Assert.DoesNotContain("PRIVATE", await File.ReadAllTextAsync(anchor));
        using var root = X509CertificateLoader.LoadCertificateFromFile(anchor);
        using var leaf = await service.GetServerCertificateAsync("tracker.test");
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        Assert.True(chain.Build(leaf));

        await service.RemoveTrustAsync();

        Assert.False(await service.IsTrustedAsync());
        Assert.Empty(Directory.GetFiles(system.Layout.AnchorDirectory));
        Assert.Empty(Directory.GetFiles(tls));
    }

    [Fact]
    public async Task Certificates_RefusedAdministratorPrompt_LeavesNothingBehind()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var system = new FakeSystemTrust(directory.FullPath) { Refuse = true };
        var profile = Path.Combine(directory.FullPath, "profile");
        using var service = new LinuxCertificateAuthorityService(
            profile,
            new LinuxCertificateStore(profile, system.Layout, system.Change));

        var request = service.RequestTrustAsync();
        await Assert.ThrowsAsync<IOException>(() => request);

        Assert.False(await service.IsTrustedAsync());
        Assert.Equal(1, system.Prompts);
        Assert.Empty(Directory.GetFiles(Path.Combine(profile, "tls")));
    }

    [Fact]
    public async Task Certificates_DamagedAnchorOrExposedKey_IsNeverUsed()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        var system = new FakeSystemTrust(directory.FullPath);
        var profile = Path.Combine(directory.FullPath, "profile");
        LinuxCertificateAuthorityService Create() => new(
            profile,
            new LinuxCertificateStore(profile, system.Layout, system.Change));
        using (var creator = Create())
            await creator.RequestTrustAsync();

        var key = Assert.Single(Directory.GetFiles(Path.Combine(profile, "tls"), "*.pfx"));
        File.SetUnixFileMode(key, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);
        using (var exposed = Create())
            await Assert.ThrowsAsync<InvalidDataException>(() => exposed.GetServerCertificateAsync("tracker.test"));

        await File.WriteAllTextAsync(Assert.Single(Directory.GetFiles(system.Layout.AnchorDirectory)), "damaged");
        using var damaged = Create();
        Assert.False(await damaged.IsTrustedAsync());
    }

    [Fact]
    public async Task TrayMonitor_ReportsOnlyChangesAndTreatsFailureAsNoTray()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var answers = new Queue<Func<bool>>(
            [() => true, () => true, () => throw new IOException("no session bus"), () => true]);
        var reported = new List<bool>();

        await LinuxTrayMonitor.WatchAsync(
            _ => Task.FromResult(answers.Dequeue()()),
            available =>
            {
                reported.Add(available);
                if (reported.Count == 3)
                    cancellation.Cancel();
            },
            cancellation.Token,
            TimeSpan.FromMilliseconds(1));

        Assert.Equal([true, false, true], reported);
    }

    [Fact]
    public void SecondLaunch_ActivatesTheFirstAndExits()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var directory = new DesktopReliabilityTests.TemporaryDirectory();
        using var activated = new ManualResetEventSlim();
        using (var first = LinuxSingleInstance.TryAcquire(directory.FullPath))
        {
            Assert.NotNull(first);
            first.StartListening(activated.Set);

            Assert.Null(LinuxSingleInstance.TryAcquire(directory.FullPath));
            Assert.True(activated.Wait(TimeSpan.FromSeconds(10)));
        }

        using var next = LinuxSingleInstance.TryAcquire(directory.FullPath);
        Assert.NotNull(next);
    }

    [SupportedOSPlatform("linux")]
    private sealed class FakeSystemTrust
    {
        public FakeSystemTrust(string root)
        {
            Layout = new LinuxTrustLayout(
                Path.Combine(root, "anchors"),
                Path.Combine(root, "bundle.crt"),
                "/bin/true");
            Directory.CreateDirectory(Layout.AnchorDirectory);
            File.WriteAllText(Layout.Bundle, string.Empty);
        }

        public LinuxTrustLayout Layout { get; }

        public bool Refuse { get; init; }

        public int Prompts { get; private set; }

        public void Change(LinuxTrustLayout layout, string source, string destination, bool install)
        {
            Prompts++;
            if (Refuse)
                throw new IOException("refused");
            if (install)
                File.Copy(source, destination);
            else
                File.Delete(destination);
            File.WriteAllText(
                layout.Bundle,
                string.Join('\n', Directory.GetFiles(layout.AnchorDirectory).Select(File.ReadAllText)));
        }
    }
}
