# ============================================================
# Supervised test for TUN, kill switch and orphan recovery.
# Run UNELEVATED (the app must show the UAC prompt):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\supervised-test\Run-SupervisedTest.ps1
#
# The script prompts before each phase, runs checks, kills the UI where needed,
# and writes a transcript to %LOCALAPPDATA%\SettVPN\tests.
# Recovery: tools\killswitch-restore.ps1 (as administrator).
# ============================================================
[CmdletBinding()]
param(
    [string]$Exe,
    [switch]$SkipOrphan,
    [switch]$SkipProxyCrash
)

$ErrorActionPreference = 'Continue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Exe) { $Exe = Join-Path $root 'dist\SettVpn-fx\SettVPN.exe' }
$Exe = (Resolve-Path -LiteralPath $Exe -ErrorAction Stop).Path

$dataDir = Join-Path $env:LOCALAPPDATA 'SettVPN'
$tunDir = Join-Path $dataDir 'tun'
$ksBackup = Join-Path $dataDir 'killswitch-backup.json'
$proxyBackup = Join-Path $dataDir 'proxy-backup.json'
$appLog = Join-Path $dataDir 'settvpn.log'
$supervisorLog = Join-Path $tunDir 'supervisor.log'
$testDir = Join-Path $dataDir 'tests'
New-Item -ItemType Directory -Path $testDir -Force | Out-Null
$logPath = Join-Path $testDir ("supervised-{0:yyyyMMdd-HHmmss}.log" -f (Get-Date))

$script:pass = 0
$script:fail = 0

function Write-Section {
    param([string]$Text)
    Write-Host ''
    Write-Host ('=' * 70) -ForegroundColor DarkGray
    Write-Host $Text -ForegroundColor Cyan
    Write-Host ('=' * 70) -ForegroundColor DarkGray
}

function Pause-Step {
    param([string]$Title, [string]$Instructions)
    Write-Host ''
    Write-Host "--- $Title ---" -ForegroundColor Yellow
    Write-Host $Instructions
    Read-Host 'Press Enter to run the checks' | Out-Null
}

function Check {
    param([string]$Name, [scriptblock]$Test)
    $ok = $false
    $detail = ''
    try { $ok = [bool](& $Test) }
    catch { $ok = $false; $detail = " ($($_.Exception.Message))" }
    if ($ok) {
        $script:pass++
        Write-Host "[PASS] $Name" -ForegroundColor Green
    }
    else {
        $script:fail++
        Write-Host "[FAIL] $Name$detail" -ForegroundColor Red
    }
}

function Wait-Check {
    param([string]$Name, [scriptblock]$Test, [int]$Seconds = 15)
    $deadline = (Get-Date).AddSeconds($Seconds)
    do {
        try { $ok = [bool](& $Test) } catch { $ok = $false }
        if ($ok) { $script:pass++; Write-Host "[PASS] $Name" -ForegroundColor Green; return }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    $script:fail++
    Write-Host "[FAIL] $Name (timeout ${Seconds}s)" -ForegroundColor Red
}

function Get-UiProcess {
    @(Get-CimInstance Win32_Process -Filter "Name='SettVPN.exe'" -ErrorAction SilentlyContinue |
        Where-Object {
            $_.ExecutablePath -and
            $_.ExecutablePath.Equals($Exe, [StringComparison]::OrdinalIgnoreCase) -and
            $_.CommandLine -notmatch '--supervise|--cleanup-tun|--restore-firewall'
        })[0]
}

function Get-SupervisorPid {
    try {
        $statePath = Join-Path $tunDir 'state.json'
        if (-not (Test-Path -LiteralPath $statePath)) { return 0 }
        $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        return [int]$state.SupervisorPid
    }
    catch { return 0 }
}

function Get-SupervisorProcess {
    $supervisorId = Get-SupervisorPid
    if ($supervisorId -le 0) { return $null }
    return @(Get-Process -Id $supervisorId -ErrorAction SilentlyContinue)[0]
}

function Get-XrayProcess {
    @(Get-Process -Name v2ray -ErrorAction SilentlyContinue)[0]
}

function Get-WintunAdapters {
    @(Get-NetAdapter -ErrorAction SilentlyContinue |
        Where-Object { $_.InterfaceDescription -match 'Wintun|Xray' -and $_.Status -eq 'Up' })
}

function Test-TunDefaultRoute {
    $aliases = @(Get-WintunAdapters | Select-Object -ExpandProperty Name)
    if ($aliases.Count -eq 0) { return $false }
    return [bool](Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
        Where-Object { $aliases -contains $_.InterfaceAlias })
}

function Get-FirewallActions {
    @(Get-NetFirewallProfile -ErrorAction SilentlyContinue |
        ForEach-Object { [pscustomobject]@{ Name = $_.Name; Action = [string]$_.DefaultOutboundAction } })
}

function Test-FirewallAction {
    param([string]$Action)
    $profiles = Get-FirewallActions
    return ($profiles.Count -eq 3 -and -not ($profiles | Where-Object { $_.Action -ne $Action }))
}

function Get-KillSwitchRuleCount {
    @(Get-NetFirewallRule -Group 'SettVPN KillSwitch' -ErrorAction SilentlyContinue).Count
}

function Get-ProxyState {
    $key = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings' -ErrorAction SilentlyContinue
    [pscustomobject]@{
        Enable = [int]$key.ProxyEnable
        Server = [string]$key.ProxyServer
    }
}

function Test-ProxyOn {
    $proxy = Get-ProxyState
    return ($proxy.Enable -eq 1 -and $proxy.Server -match '127\.0\.0\.1:10809')
}

function Test-ProxyOff {
    return ((Get-ProxyState).Enable -eq 0)
}

function Get-ExitIp {
    param([switch]$ViaProxy)
    $params = @{ Uri = 'https://api.ipify.org'; UseBasicParsing = $true; TimeoutSec = 10 }
    if ($ViaProxy) { $params.Proxy = 'http://127.0.0.1:10809' }
    return ([string](Invoke-RestMethod @params)).Trim()
}

function Test-TunnelHttp {
    try {
        $response = Invoke-WebRequest -Uri 'http://www.gstatic.com/generate_204' `
            -Proxy 'http://127.0.0.1:10809' -UseBasicParsing -TimeoutSec 8
        return ($response.StatusCode -eq 204)
    }
    catch { return $false }
}

function Show-Tails {
    Write-Host '--- settvpn.log (tail) ---' -ForegroundColor DarkGray
    Get-Content -LiteralPath $appLog -Tail 8 -ErrorAction SilentlyContinue
    Write-Host '--- supervisor.log (tail) ---' -ForegroundColor DarkGray
    Get-Content -LiteralPath $supervisorLog -Tail 8 -ErrorAction SilentlyContinue
}

function Stop-Ui {
    $ui = Get-UiProcess
    if ($ui) {
        Stop-Process -Id $ui.ProcessId -Force -ErrorAction SilentlyContinue
        Write-Host "killed UI pid $($ui.ProcessId)"
        Start-Sleep -Seconds 1
    }
}

function Start-Ui {
    if (Get-UiProcess) { return }
    Start-Process -FilePath $Exe | Out-Null
    $deadline = (Get-Date).AddSeconds(25)
    while ((Get-Date) -lt $deadline -and -not (Get-UiProcess)) { Start-Sleep -Milliseconds 500 }
    Start-Sleep -Seconds 2
}

function Show-RecoveryHint {
    Write-Host ''
    Write-Host 'If the network is blocked, run as administrator:' -ForegroundColor Yellow
    Write-Host "  powershell -NoProfile -ExecutionPolicy Bypass -File `"$root\tools\killswitch-restore.ps1`"" -ForegroundColor Yellow
}

Start-Transcript -Path $logPath -Force | Out-Null
Write-Host "SETT VPN supervised test - $(Get-Date)"
Write-Host "Exe: $Exe"
Write-Host "Log: $logPath"

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)
if ($isAdmin) {
    Write-Warning 'This script is elevated. Run it UNELEVATED so the app can show the UAC prompt.'
}

# ------------------------------------------------------------
Write-Section 'Phase 0 - Baseline'
if (-not (Test-Path -LiteralPath $Exe)) { Write-Host "Missing exe: $Exe" -ForegroundColor Red; Stop-Transcript; exit 2 }

if (Get-XrayProcess) {
    Write-Host 'v2ray is already running. Close the old app or run tools\killswitch-restore.ps1 before this test.' -ForegroundColor Red
    Show-RecoveryHint
    Stop-Transcript
    exit 2
}

$baselineActions = Get-FirewallActions
$baselineIp = ''
try { $baselineIp = Get-ExitIp } catch { Write-Host "baseline IP failed: $_" -ForegroundColor Yellow }
$baselineProxy = Get-ProxyState
$firewallText = ($baselineActions | ForEach-Object { "$($_.Name)=$($_.Action)" }) -join ', '
Write-Host "Firewall: $firewallText"
Write-Host "Proxy: enable=$($baselineProxy.Enable) server=$($baselineProxy.Server)"
Write-Host "Baseline IP: $baselineIp"

if (Test-FirewallAction 'Block') {
    Write-Host 'Firewall is already Block before the test. Restore it first.' -ForegroundColor Red
    Show-RecoveryHint
    Stop-Transcript
    exit 2
}

Check 'UI exe exists' { Test-Path -LiteralPath $Exe }
Check 'No v2ray at baseline' { -not (Get-XrayProcess) }
Check 'Firewall profiles Allow at baseline' { Test-FirewallAction 'Allow' }
Check 'No kill switch backup at baseline' { -not (Test-Path -LiteralPath $ksBackup) }
Check 'No TUN state at baseline' { -not (Test-Path -LiteralPath (Join-Path $tunDir 'state.json')) }

# ------------------------------------------------------------
Write-Section 'Phase 1 - TUN only'
Pause-Step 'Enable TUN and connect' @'
1. Open SettVPN.
2. Settings: System proxy OFF, TUN mode ON, Kill switch OFF.
3. Click CONNECT and approve the UAC prompt.
4. Wait for CONNECTED.
'@

Check 'UI process running' { [bool](Get-UiProcess) }
Check 'Elevated supervisor running' { [bool](Get-SupervisorProcess) }
Check 'v2ray running' { [bool](Get-XrayProcess) }
Check 'Wintun adapter up' { (Get-WintunAdapters).Count -gt 0 }
Check 'Default route via Wintun' { Test-TunDefaultRoute }
Check 'Tunnel answers HTTP 204' { Test-TunnelHttp }
Check 'DNS resolves through the tunnel' { (Resolve-DnsName www.wikipedia.org -Type A -ErrorAction SilentlyContinue | Where-Object IPAddress).Count -gt 0 }
Check 'System proxy is OFF under TUN' { Test-ProxyOff }
$tunIp = ''
try { $tunIp = Get-ExitIp -ViaProxy } catch { Write-Host "proxied IP failed: $_" -ForegroundColor Yellow }
Write-Host "Exit IP (tunnel proxy): $tunIp"
Check 'Exit IP changed from baseline' { $baselineIp -and $tunIp -and ($tunIp -ne $baselineIp) }
Show-Tails

# ------------------------------------------------------------
Write-Section 'Phase 2 - Disconnect TUN'
Pause-Step 'Disconnect' 'Click DISCONNECT and wait for DISCONNECTED.'

Wait-Check 'v2ray stopped' { -not (Get-XrayProcess) } 15
Wait-Check 'Supervisor stopped' { -not (Get-SupervisorProcess) } 15
Wait-Check 'No Wintun default route' { -not (Test-TunDefaultRoute) } 15
Check 'Firewall back to Allow' { Test-FirewallAction 'Allow' }
Check 'No kill switch backup' { -not (Test-Path -LiteralPath $ksBackup) }
Check 'No kill switch rules' { (Get-KillSwitchRuleCount) -eq 0 }
Check 'Proxy stays OFF' { Test-ProxyOff }
Wait-Check 'Internet reachable again' {
    try { [bool](Get-ExitIp) } catch { $false }
} 20

# ------------------------------------------------------------
Write-Section 'Phase 3 - TUN + kill switch'
Pause-Step 'Enable kill switch and connect' @'
1. Settings: TUN mode ON, Kill switch ON.
2. Click CONNECT and approve the UAC prompt.
3. Wait for CONNECTED and for the log line "Kill switch active".
'@

Check 'Supervisor running' { [bool](Get-SupervisorProcess) }
Check 'v2ray running' { [bool](Get-XrayProcess) }
Check 'Default route via Wintun' { Test-TunDefaultRoute }
Wait-Check 'Kill switch backup written' { Test-Path -LiteralPath $ksBackup } 10
Check 'Firewall profiles Block' { Test-FirewallAction 'Block' }
Check 'Kill switch rules present' { (Get-KillSwitchRuleCount) -gt 0 }
Check 'Tunnel still answers HTTP 204' { Test-TunnelHttp }
Check 'System proxy is OFF' { Test-ProxyOff }
Show-Tails

# ------------------------------------------------------------
Write-Section 'Phase 4 - Disconnect kill switch'
Pause-Step 'Disconnect' 'Click DISCONNECT and wait for DISCONNECTED.'

Wait-Check 'v2ray stopped' { -not (Get-XrayProcess) } 15
Wait-Check 'Supervisor stopped' { -not (Get-SupervisorProcess) } 15
Wait-Check 'Kill switch backup removed' { -not (Test-Path -LiteralPath $ksBackup) } 15
Check 'Firewall profiles Allow again' { Test-FirewallAction 'Allow' }
Check 'Kill switch rules removed' { (Get-KillSwitchRuleCount) -eq 0 }
Wait-Check 'Internet reachable' { try { [bool](Get-ExitIp) } catch { $false } } 20

# ------------------------------------------------------------
Write-Section 'Phase 5 - Crash the UI with TUN + kill switch'
Pause-Step 'Connect with kill switch again' @'
1. Settings: TUN mode ON, Kill switch ON.
2. Click CONNECT and approve UAC.
3. Wait for CONNECTED.
The script will kill the UI process next.
'@

Check 'Kill switch active before crash' { (Test-Path -LiteralPath $ksBackup) -and (Test-FirewallAction 'Block') }
Write-Host 'Killing the UI...' -ForegroundColor Yellow
Stop-Ui
Wait-Check 'Supervisor exited after UI death' { -not (Get-SupervisorProcess) } 15
Wait-Check 'v2ray stopped after UI death' { -not (Get-XrayProcess) } 15
Wait-Check 'Firewall restored after UI death' { Test-FirewallAction 'Allow' } 15
Check 'Kill switch backup removed' { -not (Test-Path -LiteralPath $ksBackup) }
Wait-Check 'Internet reachable after crash' { try { [bool](Get-ExitIp) } catch { $false } } 20
Show-Tails

# ------------------------------------------------------------
if (-not $SkipOrphan) {
    Write-Section 'Phase 6 - Orphan supervisor recovery'
    Start-Ui
    Pause-Step 'Connect with kill switch' @'
1. In the reopened app: Settings: TUN mode ON, Kill switch ON.
2. Click CONNECT and approve UAC.
3. Wait for CONNECTED.
The script will kill the elevated supervisor (leaving firewall/xray orphaned), then restart the app.
'@

    Check 'Kill switch active before orphan test' { (Test-Path -LiteralPath $ksBackup) -and (Test-FirewallAction 'Block') }
    Write-Host 'Killing the elevated supervisor via UAC...' -ForegroundColor Yellow
    Start-Process powershell -Verb runas -Wait -ArgumentList @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass',
        '-File', (Join-Path $PSScriptRoot 'Kill-Supervisor.ps1')
    )
    Start-Sleep -Seconds 1
    Check 'Supervisor is gone' { -not (Get-SupervisorProcess) }
    Write-Host 'Orphan state expected: firewall still blocked and/or xray still alive.' -ForegroundColor Yellow
    Show-Tails

    Stop-Ui
    Write-Host 'Restarting the app; approve the cleanup UAC prompt if it appears...' -ForegroundColor Yellow
    Start-Ui
    Wait-Check 'Orphan cleanup removed the backup' { -not (Test-Path -LiteralPath $ksBackup) } 30
    Wait-Check 'Orphan xray stopped' { -not (Get-XrayProcess) } 30
    Wait-Check 'Firewall restored after orphan cleanup' { Test-FirewallAction 'Allow' } 30
    Check 'UI is running after cleanup' { [bool](Get-UiProcess) }
    Show-Tails
}

# ------------------------------------------------------------
if (-not $SkipProxyCrash) {
    Write-Section 'Phase 7 - Proxy crash recovery'
    Start-Ui
    Pause-Step 'Connect in proxy mode' @'
1. Settings: TUN mode OFF, Kill switch OFF, System proxy ON is automatic.
2. Click CONNECT.
3. Wait for CONNECTED.
The script will kill the UI and reopen the app.
'@

    Check 'System proxy enabled' { Test-ProxyOn } 
    Check 'Proxy backup exists' { Test-Path -LiteralPath $proxyBackup }
    $proxyIp = ''
    try { $proxyIp = Get-ExitIp -ViaProxy } catch { Write-Host "proxy IP failed: $_" -ForegroundColor Yellow }
    Check 'Proxy exit IP changed from baseline' { $baselineIp -and $proxyIp -and ($proxyIp -ne $baselineIp) }

    Write-Host 'Killing the UI with the proxy enabled...' -ForegroundColor Yellow
    Stop-Ui
    Check 'Proxy backup survives the crash (expected)' { Test-Path -LiteralPath $proxyBackup }

    Start-Ui
    Wait-Check 'Orphan proxy restored on next start' { Test-ProxyOff } 25
    Wait-Check 'Proxy backup removed' { -not (Test-Path -LiteralPath $proxyBackup) } 25
    Check 'UI is running after proxy recovery' { [bool](Get-UiProcess) }
}

# ------------------------------------------------------------
Write-Section 'Summary'
Write-Host "PASS: $($script:pass)  FAIL: $($script:fail)" -ForegroundColor $(if ($script:fail -eq 0) { 'Green' } else { 'Red' })
Write-Host "Transcript: $logPath"
if ($script:fail -gt 0) {
    Write-Host 'Send the transcript file to the developer.' -ForegroundColor Yellow
    Show-RecoveryHint
}
Stop-Transcript | Out-Null
exit $(if ($script:fail -eq 0) { 0 } else { 1 })

