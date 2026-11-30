#requires -RunAsAdministrator
# Independent recovery: stop the TUN supervisor/xray, restore firewall and system proxy.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\killswitch-restore.ps1
param(
    [string]$Backup = (Join-Path $env:LOCALAPPDATA 'SettVPN\killswitch-backup.json'),
    [string]$ProxyBackup = (Join-Path $env:LOCALAPPDATA 'SettVPN\proxy-backup.json')
)

$ErrorActionPreference = 'Continue'
$group = 'SettVPN KillSwitch'

Write-Host 'Stopping elevated TUN supervisor and xray...' -ForegroundColor Cyan
$statePath = Join-Path $env:LOCALAPPDATA 'SettVPN\tun\state.json'
if (Test-Path -LiteralPath $statePath) {
    try {
        $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
        $supervisorId = [int]$state.SupervisorPid
        if ($supervisorId -gt 0) {
            Stop-Process -Id $supervisorId -Force -ErrorAction Stop
            Write-Host "stopped supervisor pid $supervisorId"
        }
    }
    catch { Write-Host "could not stop supervisor from state: $_" -ForegroundColor Yellow }
}

try {
    Get-CimInstance Win32_Process -Filter "Name='SettVPN.exe'" -ErrorAction Stop |
        Where-Object { $_.CommandLine -match '--supervise' } |
        ForEach-Object {
            try { Stop-Process -Id $_.ProcessId -Force -ErrorAction Stop; Write-Host "stopped supervisor pid $($_.ProcessId)" }
            catch { Write-Host "could not stop supervisor $($_.ProcessId): $_" -ForegroundColor Yellow }
        }
}
catch { Write-Host "supervisor lookup failed: $_" -ForegroundColor Yellow }

Get-Process -Name v2ray -ErrorAction SilentlyContinue | ForEach-Object {
    try { Stop-Process -Id $_.Id -Force -ErrorAction Stop; Write-Host "stopped v2ray pid $($_.Id)" }
    catch { Write-Host "could not stop v2ray $($_.Id): $_" -ForegroundColor Yellow }
}

if (Test-Path -LiteralPath $Backup) {
    try {
        $state = Get-Content -LiteralPath $Backup -Raw | ConvertFrom-Json
        foreach ($profile in @($state.Profiles)) {
            Set-NetFirewallProfile -Profile $profile.Name -DefaultOutboundAction $profile.Action -ErrorAction Stop
            Write-Host ("restored profile {0} -> {1}" -f $profile.Name, $profile.Action)
        }
    }
    catch {
        Write-Host "failed to read backup: $_" -ForegroundColor Red
    }
}
else {
    # No backup: return the three profiles to the Windows default.
    foreach ($profile in 'Domain', 'Private', 'Public') {
        Set-NetFirewallProfile -Profile $profile -DefaultOutboundAction Allow -ErrorAction SilentlyContinue
        Write-Host ("no backup; profile {0} -> Allow" -f $profile)
    }
}

try {
    Remove-NetFirewallRule -Group $group -ErrorAction Stop
    Write-Host 'rules removed'
}
catch {
    Write-Host 'no rules to remove'
}

if (Test-Path -LiteralPath $Backup) {
    Remove-Item -LiteralPath $Backup -Force -ErrorAction SilentlyContinue
}

if (Test-Path -LiteralPath $ProxyBackup) {
    try {
        $proxy = Get-Content -LiteralPath $ProxyBackup -Raw | ConvertFrom-Json
        $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings'
        Set-ItemProperty -Path $key -Name 'ProxyEnable' -Value ([int]$proxy.Enable) -ErrorAction Stop
        if ($proxy.Server) { Set-ItemProperty -Path $key -Name 'ProxyServer' -Value ([string]$proxy.Server) }
        Set-ItemProperty -Path $key -Name 'ProxyOverride' -Value ([string]$proxy.Override)

        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WinInetRefresh {
    [DllImport("wininet.dll", SetLastError = true)]
    public static extern bool InternetSetOption(IntPtr h, int option, IntPtr buffer, int length);
    public static void Refresh() {
        InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);
    }
}
'@ -ErrorAction SilentlyContinue
        [WinInetRefresh]::Refresh()
        Remove-Item -LiteralPath $ProxyBackup -Force -ErrorAction SilentlyContinue
        Write-Host 'system proxy restored'
    }
    catch {
        Write-Host "failed to restore proxy: $_" -ForegroundColor Yellow
    }
}

# TUN leftovers written by the app.
$tun = Join-Path $env:LOCALAPPDATA 'SettVPN\tun'
Remove-Item -LiteralPath (Join-Path $tun 'state.json') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $tun 'stop.txt') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $tun 'ready.txt') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $tun 'killswitch.txt') -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $tun 'xray.pid') -Force -ErrorAction SilentlyContinue

Write-Host 'firewall restore finished' -ForegroundColor Green
