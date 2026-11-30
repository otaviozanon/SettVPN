#requires -RunAsAdministrator
# For the orphan test only: kill the elevated supervisor WITHOUT restoring anything.
# The next app start must run --cleanup-tun and recover.
$statePath = Join-Path $env:LOCALAPPDATA 'SettVPN\tun\state.json'
if (-not (Test-Path -LiteralPath $statePath)) {
    Write-Host 'no TUN state file - supervisor not found' -ForegroundColor Yellow
    exit 1
}

try {
    $state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
    $supervisorId = [int]$state.SupervisorPid

    if ($supervisorId -le 0) {
        Write-Host 'state has no supervisor pid' -ForegroundColor Yellow
        exit 1
    }

    Stop-Process -Id $supervisorId -Force -ErrorAction Stop
    Write-Host "killed supervisor pid $supervisorId (firewall left as-is on purpose)"
    exit 0
}
catch {
    Write-Host "failed to kill supervisor: $_" -ForegroundColor Red
    exit 1
}
