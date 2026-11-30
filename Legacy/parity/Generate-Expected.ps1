# ============================================================
# Parity fixture generator
#
# Runs the LEGACY PowerShell implementation against Legacy/parity/cases.json
# and writes the expected results consumed by the C# tests.
#
# The PowerShell code is the oracle of the migration; it now lives in Legacy/.
#
# Run: powershell -NoProfile -ExecutionPolicy Bypass -File Legacy\parity\Generate-Expected.ps1
# ============================================================

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$fullPs1 = Join-Path $root 'Legacy\SettVPN_Full.ps1'
$casesPath = Join-Path $PSScriptRoot 'cases.json'
$outPath = Join-Path $root 'src\SettVpn.Tests\Fixtures\parity-expected.json'

# --- Load only the function definitions, never the entry point / GUI ---
$tokens = $null
$errs = $null
$ast = [System.Management.Automation.Language.Parser]::ParseFile($fullPs1, [ref]$tokens, [ref]$errs)
if ($errs -and $errs.Count -gt 0) {
    $errs | ForEach-Object { Write-Host $_.Message -ForegroundColor Red }
    exit 1
}

$funcs = $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true)
Invoke-Expression (($funcs | ForEach-Object { $_.Extent.Text }) -join "`n`n")

# Silent logging + translator stubs: the fixture only cares about return values.
function Write-Status { param([string]$Message, [string]$Type = 'INFO') }
function T { param([string]$Key) return $Key }

$Script:TempDir = Join-Path $env:TEMP ('SettVPN-parity-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $Script:TempDir -Force | Out-Null

$Script:SocksPort = 10808
$Script:HttpPort = 10809
$Script:ApiPort = 10085
$Script:ConfigJson = Join-Path $Script:TempDir 'config.json'
$Script:XrayLog = Join-Path $Script:TempDir 'xray.log'
$Script:SplitFile = Join-Path $Script:TempDir 'split-direct.txt'

function ConvertTo-Hashtable {
    param($Object)

    $table = @{}
    foreach ($property in $Object.PSObject.Properties) {
        $table[$property.Name] = $property.Value
    }
    return $table
}

$cases = Get-Content -LiteralPath $casesPath -Raw | ConvertFrom-Json

$parseResults = @()
foreach ($case in $cases.parse) {
    $parsed = ConvertTo-Config -Uri $case.uri
    $parseResults += [ordered]@{
        id       = $case.id
        uri      = $case.uri
        expected = $parsed
    }
}

$streamResults = @()
foreach ($case in $cases.stream) {
    $params = ConvertTo-Hashtable $case.params
    $streamResults += [ordered]@{
        id       = $case.id
        params   = $params
        expected = (New-StreamSettings -P $params)
    }
}

$splitResults = @()
foreach ($case in $cases.split) {
    $noLocal = [bool]$case.noLocal
    $rules = @(New-SplitRoutingRules -Lines @($case.lines) -NoLocal:$noLocal)
    $splitResults += [ordered]@{
        id       = $case.id
        lines    = @($case.lines)
        noLocal  = $noLocal
        expected = $rules
    }
}

$generateResults = @()
foreach ($case in $cases.generate) {
    $config = ConvertTo-Hashtable $case.config
    $options = $case.options
    $splitLines = @()
    if ($options.splitLines) { $splitLines = @($options.splitLines) }

    Set-Content -LiteralPath $Script:SplitFile -Value $splitLines -Encoding UTF8

    $path = Join-Path $Script:TempDir ('gen-' + $case.id + '.json')
    $ok = Generate-V2RayConfig `
        -Config $config `
        -Tun ([bool]$options.tun) `
        -SocksPort ([int]$options.socksPort) `
        -HttpPort ([int]$options.httpPort) `
        -ApiPort ([int]$options.apiPort) `
        -ConfigPath $path `
        -LogPath 'xray.log'

    $document = $null
    if ($ok) {
        $document = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    }

    $generateResults += [ordered]@{
        id       = $case.id
        config   = $config
        options  = $options
        expected = [ordered]@{
            ok     = [bool]$ok
            config = $document
        }
    }
}

$result = [ordered]@{
    parse    = $parseResults
    stream   = $streamResults
    split    = $splitResults
    generate = $generateResults
}

New-Item -ItemType Directory -Path (Split-Path -Parent $outPath) -Force | Out-Null
$result | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $outPath -Encoding UTF8

Remove-Item -LiteralPath $Script:TempDir -Recurse -Force -ErrorAction SilentlyContinue

Write-Host ("Parity fixtures written: " + $outPath) -ForegroundColor Green
