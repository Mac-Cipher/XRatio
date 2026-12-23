<#
.SYNOPSIS
Builds the self-contained Linux x64 archive and its checksum, from any system.
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\artifacts')
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$project = Join-Path $repositoryRoot 'src/XRatio.Desktop/XRatio.Desktop.csproj'
$version = @(([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ })[0]
$name = "XRatio-$version-linux-x64"
$publishDirectory = Join-Path $OutputDirectory 'linux-x64'
$archive = Join-Path $OutputDirectory "$name.tar.gz"

dotnet publish $project `
    --configuration Release `
    --runtime linux-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    --output $publishDirectory
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$executable = Join-Path $publishDirectory 'XRatio'
$ascii = [Text.Encoding]::ASCII
$hash = (Get-FileHash -LiteralPath $executable -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$executable.sha256", "$hash  XRatio`n", $ascii)

# Windows has no executable bit, so the archive is described entry by entry.
$files = [ordered]@{
    'XRatio'                 = $executable
    'XRatio.sha256'          = "$executable.sha256"
    'LINUX.md'               = Join-Path $repositoryRoot 'LINUX.md'
    'license.txt'            = Join-Path $repositoryRoot 'license.txt'
    'THIRD_PARTY_NOTICES.md' = Join-Path $repositoryRoot 'THIRD_PARTY_NOTICES.md'
    'Selawik-LICENSE.txt'    = Join-Path $repositoryRoot 'assets/fonts/Selawik-LICENSE.txt'
}
$manifest = @('#mtree', "$name type=dir mode=0755 uid=0 gid=0 time=$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())")
foreach ($entry in $files.GetEnumerator()) {
    $mode = if ($entry.Key -eq 'XRatio') { '0755' } else { '0644' }
    $time = [DateTimeOffset]::new((Get-Item -LiteralPath $entry.Value).LastWriteTimeUtc).ToUnixTimeSeconds()
    $source = $entry.Value.Replace('\', '/').Replace(' ', '\040')
    $manifest += "$name/$($entry.Key) type=file mode=$mode uid=0 gid=0 time=$time contents=$source"
}
$manifestPath = Join-Path $publishDirectory 'archive.mtree'
[IO.File]::WriteAllText($manifestPath, ($manifest -join "`n") + "`n", $ascii)

# bsdtar (the tar of Windows and macOS) reads this manifest format.
tar --format=ustar -czf $archive "@$manifestPath"
if ($LASTEXITCODE -ne 0) {
    throw "tar failed with exit code $LASTEXITCODE."
}
$listing = @(tar -tvzf $archive)
if (-not ($listing -match "^-rwxr-xr-x.* $name/XRatio$") -or $listing.Count -ne $files.Count + 1) {
    throw "The archive is incomplete: $($listing -join '; ')"
}

$archiveHash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$archive.sha256", "$archiveHash  $name.tar.gz`n", $ascii)
Write-Output "Archive: $archive"
Write-Output "SHA256: $archiveHash"
