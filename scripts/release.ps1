<#
.SYNOPSIS
Tests, packages and publishes a Windows and Linux release from this computer.

.DESCRIPTION
The release workflow waits for every hosted runner, so a missing macOS runner
can block a release. This script runs the same Windows checks locally
and uploads the exact files it tested.

Without -Publish it stops at a draft release that nobody else can see.

.EXAMPLE
./scripts/release.ps1 -NotesFile notes.md -Publish
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$NotesFile,

    [switch]$Publish
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$notes = (Resolve-Path -LiteralPath $NotesFile).Path

function Invoke-Checked {
    param([string]$Command, [string[]]$Arguments)

    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command $($Arguments[0]) failed with exit code $LASTEXITCODE."
    }
}

Push-Location $repositoryRoot
try {
    [xml]$project = Get-Content -LiteralPath 'src\XRatio.Desktop\XRatio.Desktop.csproj' -Raw
    $version = @($project.Project.PropertyGroup.Version | Where-Object { $_ })[0]
    $tag = "v$version"

    if (git status --porcelain) {
        throw 'The working tree has uncommitted changes.'
    }
    Invoke-Checked git @('fetch', '--quiet', '--tags', 'origin')
    $commit = git rev-parse HEAD
    if ($commit -ne (git rev-parse origin/master)) {
        throw 'HEAD is not the latest origin/master.'
    }
    if (git tag --list $tag) {
        throw "Tag $tag already exists. Bump the version first."
    }

    # Restore fails on packages with known vulnerabilities (NuGet audit warnings
    # are errors in this repository).
    Invoke-Checked dotnet @('test', 'XRatio.slnx', '--configuration', 'Release')

    $output = Join-Path $repositoryRoot 'artifacts\win-x64'
    $archive = Join-Path $repositoryRoot "artifacts\XRatio-dotnet-win-x64-$version.zip"
    & (Join-Path $PSScriptRoot 'package-win-x64.ps1') -OutputDirectory $output -ArchivePath $archive
    $executable = Join-Path $output 'XRatio.exe'
    $built = (Get-Item -LiteralPath $executable).VersionInfo.ProductVersion
    if ($built -ne "$version+$commit") {
        throw "The executable was built from '$built' instead of '$version+$commit'."
    }

    & (Join-Path $PSScriptRoot 'package-linux-x64.ps1')
    $linuxArchive = Join-Path $repositoryRoot "artifacts\XRatio-$version-linux-x64.tar.gz"

    $assets = @(
        $executable, "$executable.sha256", $archive, "$archive.sha256",
        $linuxArchive, "$linuxArchive.sha256")
    Invoke-Checked gh (@(
            'release', 'create', $tag, '--draft', '--target', $commit,
            '--title', "XRatio $tag", '--notes-file', $notes) + $assets)

    $uploaded = (gh release view $tag --json assets | ConvertFrom-Json).assets
    foreach ($asset in $assets) {
        $name = Split-Path -Leaf $asset
        $expected = 'sha256:' + (Get-FileHash -LiteralPath $asset -Algorithm SHA256).Hash.ToLowerInvariant()
        $actual = ($uploaded | Where-Object { $_.name -eq $name }).digest
        if ($actual -ne $expected) {
            throw "Uploaded $name does not match the tested file. The draft was left for inspection."
        }
    }

    if (-not $Publish) {
        Write-Output "Draft $tag is ready. Publish it with: gh release edit $tag --draft=false --latest"
        return
    }

    Invoke-Checked gh @('release', 'edit', $tag, '--draft=false', '--latest')

    # Publishing creates the tag, which also starts the release workflow. Stop
    # that run so it cannot replace the files that were just verified.
    foreach ($attempt in 1..10) {
        $run = gh run list --branch $tag --limit 1 --json databaseId | ConvertFrom-Json | Select-Object -First 1
        if ($run) {
            gh run cancel $run.databaseId
            break
        }
        Start-Sleep -Seconds 3
    }
    Write-Output "Published $tag from $commit."
}
finally {
    Pop-Location
}
