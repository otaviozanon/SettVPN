# ============================================================
# SettVPN (.NET 10) build wrapper.
# - prepares Build/deps (Xray-core, wintun, geoip.bin) with SHA-256 checks
# - publishes src/SettVpn.Ui as a single-file exe
# Usage:
#   .\build.ps1                          # framework-dependent (needs .NET 10 Desktop Runtime)
#   .\build.ps1 -Flavor self-contained   # runtime embedded (~200 MB)
#   .\build.ps1 -Version 2.0.1
# ============================================================

param(
    [string]$Version,
    [ValidateSet('fx', 'self-contained')]
    [string]$Flavor = 'fx',
    [string]$Output,
    [string]$DepsDir,
    [switch]$SkipDeps
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $DepsDir) { $DepsDir = Join-Path $root 'Build\deps' }
if (-not $Output) {
    $Output = Join-Path $root $(if ($Flavor -eq 'self-contained') { 'dist\SettVpn-sc' } else { 'dist\SettVpn-fx' })
}

function Get-Sha256Text {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Resolve-DotNet {
    $local = Join-Path $env:LOCALAPPDATA 'dotnet\dotnet.exe'
    if (Test-Path $local) { return $local }

    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    throw 'dotnet not found. Install the .NET 10 SDK.'
}

function Get-Deps {
    $xrayVersion = '26.3.27'
    $xrayZipUrl = "https://github.com/XTLS/Xray-core/releases/download/v$xrayVersion/Xray-windows-64.zip"
    $xrayZipSha256 = 'd004c39288ce9ada487c6f398c7c545f7d749e44bdfdd59dbc9f865afba4e1ad'
    $xrayExeSha256 = '15c2d007954ac53ba69b80ec91242786b3c0b71d52649165b4ca1d5cc96ef8f1'
    $xrayWintunSha256 = 'e5da8447dc2c320edc0fc52fa01885c103de8c118481f683643cacc3220dafce'
    $dbIpVersion = '2026-11'
    $dbIpUrl = "https://download.db-ip.com/free/dbip-country-lite-$dbIpVersion.csv.gz"
    $dbIpSha256 = 'e5c8459d638a272ece7f4d7cfa49dce18d91b4f403f6940ba9249bf0db3781fd'

    $xrayExe = Join-Path $DepsDir 'v2ray.exe'
    $wintunDll = Join-Path $DepsDir 'wintun.dll'
    $geoBin = Join-Path $DepsDir 'geoip.bin'
    New-Item -ItemType Directory -Path $DepsDir -Force | Out-Null

    $xrayOk = (Test-Path $xrayExe) -and (Test-Path $wintunDll) `
        -and ((Get-Sha256Text $xrayExe) -eq $xrayExeSha256) `
        -and ((Get-Sha256Text $wintunDll) -eq $xrayWintunSha256)

    if (-not $xrayOk) {
        Write-Host "Downloading Xray-core v$xrayVersion..." -ForegroundColor Cyan
        $cache = Join-Path $env:TEMP 'SettVPN-build-xray'
        if (Test-Path $cache) { Remove-Item $cache -Recurse -Force }
        New-Item -ItemType Directory -Path $cache -Force | Out-Null
        $zip = Join-Path $cache 'xray.zip'
        Invoke-WebRequest -Uri $xrayZipUrl -OutFile $zip -UseBasicParsing

        $zipHash = Get-Sha256Text $zip
        if ($zipHash -ne $xrayZipSha256) {
            throw "Xray zip SHA256 mismatch (expected $xrayZipSha256, got $zipHash)"
        }

        Expand-Archive -Path $zip -DestinationPath $cache -Force
        Remove-Item $zip -Force

        $exeFound = Get-ChildItem -Path $cache -Recurse -Filter 'xray.exe' | Select-Object -First 1
        $wintunFound = Get-ChildItem -Path $cache -Recurse -Filter 'wintun.dll' | Select-Object -First 1
        if (-not $exeFound -or -not $wintunFound) { throw 'Xray zip is missing xray.exe or wintun.dll' }

        Copy-Item -LiteralPath $exeFound.FullName -Destination $xrayExe -Force
        Copy-Item -LiteralPath $wintunFound.FullName -Destination $wintunDll -Force

        if ((Get-Sha256Text $xrayExe) -ne $xrayExeSha256) { throw 'v2ray.exe SHA256 mismatch' }
        if ((Get-Sha256Text $wintunDll) -ne $xrayWintunSha256) { throw 'wintun.dll SHA256 mismatch' }
    }

    if (-not (Test-Path $geoBin)) {
        Write-Host "Downloading GeoIP (DB-IP Lite $dbIpVersion)..." -ForegroundColor Cyan
        $geoCache = Join-Path $env:TEMP 'SettVPN-build-geoip'
        New-Item -ItemType Directory -Path $geoCache -Force | Out-Null
        $gz = Join-Path $geoCache 'dbip.csv.gz'
        Invoke-WebRequest -Uri $dbIpUrl -OutFile $gz -UseBasicParsing

        $gzHash = Get-Sha256Text $gz
        if ($gzHash -ne $dbIpSha256) {
            Remove-Item $gz -Force -ErrorAction SilentlyContinue
            throw "DB-IP SHA256 mismatch (expected $dbIpSha256, got $gzHash)"
        }

        Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;

public static class SettVpnGeoIp
{
    public static int Convert(string gzPath, string outPath)
    {
        int count = 0;
        using (FileStream fs = File.OpenRead(gzPath))
        using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
        using (StreamReader sr = new StreamReader(gz))
        using (FileStream os = File.Create(outPath))
        using (BinaryWriter bw = new BinaryWriter(os))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                string[] p = line.Split(',');
                if (p.Length < 3 || p[2].Length != 2) continue;
                IPAddress a, b;
                if (!IPAddress.TryParse(p[0], out a) || !IPAddress.TryParse(p[1], out b)) continue;
                byte[] ab = a.GetAddressBytes();
                byte[] bb = b.GetAddressBytes();
                if (ab.Length != 4 || bb.Length != 4) continue;
                bw.Write((uint)((ab[0] << 24) | (ab[1] << 16) | (ab[2] << 8) | ab[3]));
                bw.Write((uint)((bb[0] << 24) | (bb[1] << 16) | (bb[2] << 8) | bb[3]));
                byte[] cc = Encoding.ASCII.GetBytes(p[2].ToUpperInvariant());
                bw.Write(cc[0]);
                bw.Write(cc[1]);
                count++;
            }
        }
        return count;
    }
}
'@

        $records = [SettVpnGeoIp]::Convert($gz, $geoBin)
        Write-Host "geoip.bin: $records records" -ForegroundColor Green
    }

    if (-not (Test-Path $geoBin)) { throw 'geoip.bin was not generated' }
}

$dotnet = Resolve-DotNet

if (-not $SkipDeps) {
    Get-Deps
}
elseif (-not (Test-Path (Join-Path $DepsDir 'v2ray.exe'))) {
    throw "-SkipDeps set but $DepsDir has no v2ray.exe"
}

if (-not $Version) { $Version = $env:SETTVPN_VERSION }
if (-not $Version) {
    try { $Version = (& git -C $root describe --tags --abbrev=0 2>$null) } catch { }
}
if ($Version) {
    $Version = ([string]$Version).Trim() -replace '^v', ''
}
if ($Version -and $Version -notmatch '^\d+\.\d+\.\d+') {
    throw "Invalid version '$Version' (expected X.Y.Z)"
}

$selfContained = $Flavor -eq 'self-contained'
$args = @(
    'publish', (Join-Path $root 'src\SettVpn.Ui\SettVpn.Ui.csproj'),
    '-c', 'Release',
    '-r', 'win-x64',
    "--self-contained", $selfContained.ToString().ToLowerInvariant(),
    '-p:PublishSingleFile=true',
    "-p:SettVpnDepsDir=$DepsDir",
    '-o', $Output,
    '-v', 'minimal',
    '--nologo'
)
if ($Version) { $args += "-p:Version=$Version" }

$displayVersion = if ($Version) { $Version } else { 'project default' }
Write-Host "Publishing $Flavor (version $displayVersion)..." -ForegroundColor Cyan
& $dotnet @args
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit $LASTEXITCODE)" }

$exe = Join-Path $Output 'SettVPN.exe'
if (-not (Test-Path $exe)) { throw "Publish finished but $exe is missing" }

$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "OK: $exe ($sizeMb MB)" -ForegroundColor Green
