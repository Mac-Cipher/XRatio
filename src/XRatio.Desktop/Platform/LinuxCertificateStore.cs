using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using XRatio.Core.Platform;

namespace XRatio.Desktop.Platform;

/// <summary>Where a distribution keeps its administrator-installed roots.</summary>
internal sealed record LinuxTrustLayout(string AnchorDirectory, string Bundle, string Updater)
{
    private static readonly LinuxTrustLayout[] Known =
    [
        // Debian, Ubuntu and derivatives.
        new("/usr/local/share/ca-certificates", "/etc/ssl/certs/ca-certificates.crt", "/usr/sbin/update-ca-certificates"),
        // Fedora and derivatives.
        new("/etc/pki/ca-trust/source/anchors", "/etc/pki/tls/certs/ca-bundle.crt", "/usr/bin/update-ca-trust")
    ];

    public static LinuxTrustLayout? Detect() =>
        Known.FirstOrDefault(layout => Directory.Exists(layout.AnchorDirectory) && File.Exists(layout.Updater));
}

/// <summary>
/// Keeps the private key in the user profile, readable by its owner only, and
/// asks the administrator to install or remove the public certificate.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxCertificateStore : ICertificateTrustStore
{
    private const UnixFileMode OwnerOnlyFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OwnerOnlyDirectory = OwnerOnlyFile | UnixFileMode.UserExecute;
    private const int DismissedExitCode = 126;
    private const int NotAuthorizedExitCode = 127;
    private const int UnexpectedAnchorExitCode = 65;
    private static readonly TimeSpan PromptTimeout = TimeSpan.FromMinutes(2);

    // Runs as root: it only touches the anchor of this installation, refuses to
    // replace or remove a different certificate, and keeps removed anchors. The
    // password prompt shows the first words, so they name the operation.
    private static readonly string ChangeScript =
        """
        # XRatio certificate
        set -eu
        if [ "$4" = install ]; then
          if [ -e "$2" ]; then cmp -s -- "$1" "$2" || exit 65; fi
          install -m 0644 -- "$1" "$2"
        else
          cmp -s -- "$1" "$2" || exit 65
          install -d -m 0700 /var/lib/xratio/removed-ca
          mv -- "$2" /var/lib/xratio/removed-ca/
        fi
        "$3"
        """.ReplaceLineEndings("\n");

    private readonly string _directory;
    private readonly LinuxTrustLayout _layout;
    private readonly Action<LinuxTrustLayout, string, string, bool> _changeTrust;

    public LinuxCertificateStore(
        string profileDirectory,
        LinuxTrustLayout layout,
        Action<LinuxTrustLayout, string, string, bool> changeTrust)
    {
        _directory = Path.Combine(Path.GetFullPath(profileDirectory), "tls");
        _layout = layout;
        _changeTrust = changeTrust;
        RejectLink(_directory);
        Directory.CreateDirectory(_directory, OwnerOnlyDirectory);
        File.SetUnixFileMode(_directory, OwnerOnlyDirectory);
    }

    public bool IsTrusted(string thumbprint)
    {
        using var trusted = FindTrusted(thumbprint);
        return trusted is not null;
    }

    /// <summary>
    /// The anchor alone is not enough: applications read the generated bundle,
    /// so the certificate must be in both.
    /// </summary>
    public X509Certificate2? FindTrusted(string thumbprint)
    {
        if (ReadAnchor(thumbprint) is not { } anchor)
            return null;

        var bundle = new X509Certificate2Collection();
        try
        {
            bundle.ImportFromPemFile(_layout.Bundle);
            if (bundle.Any(root => HasThumbprint(root, thumbprint)))
                return anchor;
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            // An unreadable bundle cannot prove that the CA is trusted.
        }
        finally
        {
            foreach (var root in bundle)
                root.Dispose();
        }

        anchor.Dispose();
        return null;
    }

    public X509Certificate2? FindPrivate(string thumbprint)
    {
        var path = PrivatePath(thumbprint);
        if (!File.Exists(path))
            return null;
        RejectLink(path);
        if ((File.GetUnixFileMode(path) & ~OwnerOnlyFile) != 0)
            throw new InvalidDataException(
                "The XRatio CA private key must be readable by its owner only (chmod 600).");
        return X509CertificateLoader.LoadPkcs12FromFile(
            path,
            password: null,
            X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
    }

    public X509Certificate2 ImportAndStorePrivate(byte[] pkcs12, string password, string friendlyName)
    {
        using var certificate = X509CertificateLoader.LoadPkcs12(
            pkcs12,
            password,
            X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
        var content = certificate.Export(X509ContentType.Pfx);
        try
        {
            using var stream = new FileStream(PrivatePath(certificate.Thumbprint), new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                UnixCreateMode = OwnerOnlyFile
            });
            stream.Write(content);
            stream.Flush(flushToDisk: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }

        return FindPrivate(certificate.Thumbprint) ??
               throw new IOException("The XRatio CA private key could not be stored.");
    }

    public void AddTrusted(X509Certificate2 certificate) =>
        _changeTrust(
            _layout,
            WritePublic(certificate, certificate.Thumbprint),
            AnchorPath(certificate.Thumbprint),
            true);

    public void RemoveTrusted(string thumbprint)
    {
        var anchorPath = AnchorPath(thumbprint);
        if (!File.Exists(anchorPath))
            return;
        using var anchor = ReadAnchor(thumbprint) ??
                           throw new InvalidDataException("Refusing to remove an unrelated system certificate.");
        _changeTrust(_layout, WritePublic(anchor, thumbprint), anchorPath, false);
    }

    public void RemovePrivate(string thumbprint)
    {
        foreach (var path in new[] { PrivatePath(thumbprint), PublicPath(thumbprint) })
        {
            RejectLink(path);
            File.Delete(path);
        }
    }

    public void Dispose()
    {
    }

    internal static void ChangeSystemTrust(
        LinuxTrustLayout layout,
        string source,
        string destination,
        bool install)
    {
        const string pkexec = "/usr/bin/pkexec";
        if (!File.Exists(pkexec))
            throw new PlatformNotSupportedException(
                "Install polkit (pkexec) to change the system certificates. Do not run XRatio with sudo.");

        var start = new ProcessStartInfo(pkexec)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "/bin/sh", "-c", ChangeScript, "xratio-ca",
                     source, destination, layout.Updater, install ? "install" : "remove"
                 })
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ??
                            throw new IOException("Could not start the administrator prompt.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(PromptTimeout))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The administrator prompt timed out. The system certificates were not changed.");
        }
        Task.WaitAll(output, error);

        if (process.ExitCode == 0)
            return;
        throw new IOException(process.ExitCode switch
        {
            DismissedExitCode or NotAuthorizedExitCode =>
                "The administrator prompt was refused or is unavailable. The system certificates were not changed.",
            UnexpectedAnchorExitCode =>
                $"A different certificate is already stored at {destination}. It was not changed.",
            _ => $"The system certificates could not be updated. {error.Result.Trim()}"
        });
    }

    private X509Certificate2? ReadAnchor(string thumbprint)
    {
        try
        {
            var anchor = X509CertificateLoader.LoadCertificateFromFile(AnchorPath(thumbprint));
            if (HasThumbprint(anchor, thumbprint))
                return anchor;
            anchor.Dispose();
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            // Missing or damaged: this installation is not trusted.
        }
        return null;
    }

    private string WritePublic(X509Certificate2 certificate, string thumbprint)
    {
        var path = PublicPath(thumbprint);
        RejectLink(path);
        File.WriteAllText(path, certificate.ExportCertificatePem());
        return path;
    }

    private string PrivatePath(string thumbprint) => Path.Combine(_directory, Validate(thumbprint) + ".pfx");

    private string PublicPath(string thumbprint) => Path.Combine(_directory, Validate(thumbprint) + ".crt");

    private string AnchorPath(string thumbprint) =>
        Path.Combine(_layout.AnchorDirectory, $"xratio-{Validate(thumbprint)}.crt");

    private static bool HasThumbprint(X509Certificate2 certificate, string thumbprint) =>
        string.Equals(certificate.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase);

    private static bool IsUnreadable(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or CryptographicException;

    private static string Validate(string thumbprint) =>
        thumbprint.Length == 40 && thumbprint.All(char.IsAsciiHexDigit)
            ? thumbprint.ToUpperInvariant()
            : throw new ArgumentException("A certificate thumbprint is required.", nameof(thumbprint));

    private static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget is not null)
            throw new InvalidDataException("Refusing to follow a symbolic link in the XRatio CA folder.");
    }
}
