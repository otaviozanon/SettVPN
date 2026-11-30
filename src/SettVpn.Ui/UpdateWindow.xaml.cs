using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using SettVpn.Application.Status;
using SettVpn.Infrastructure.Updates;
using SettVpn.Ui.ViewModels;

namespace SettVpn.Ui;

public partial class UpdateWindow
{
    private readonly UpdateInfo _info;
    private readonly string _currentVersion;
    private readonly MainViewModel _viewModel;
    private readonly HttpClient _http;

    private UpdateWindow(UpdateInfo info, string currentVersion, MainViewModel viewModel, HttpClient http)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
        _info = info;
        _currentVersion = currentVersion;
        _viewModel = viewModel;
        _http = http;

        lblVersion.Text = $"v{currentVersion} \u2192 v{info.Version}";
        btnLater.Click += (_, _) => Close();
        btnUpdate.Click += async (_, _) => await DownloadAndInstallAsync();
    }

    public static async Task CheckAsync(Window owner, MainViewModel viewModel, HttpClient http)
    {
        var exe = Environment.ProcessPath;
        if (exe is null || !Path.GetFileName(exe).Equals("SettVPN.exe", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var current = typeof(UpdateWindow).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        viewModel.Log("Checking for updates...");

        try
        {
            var info = await new UpdateService(http).CheckAsync(current);
            if (info is null)
            {
                viewModel.Log($"SETT VPN is up to date (v{current})", StatusLevel.Ok);
                return;
            }

            viewModel.Log($"Update available: v{info.Version} (current v{current})", StatusLevel.Warn);
            var dialog = new UpdateWindow(info, current, viewModel, http) { Owner = owner };
            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            viewModel.Log($"Update check failed: {ex.Message}", StatusLevel.Warn);
        }
    }

    private async Task DownloadAndInstallAsync()
    {
        pnlButtons.Visibility = Visibility.Collapsed;
        pnlProgress.Visibility = Visibility.Visible;
        lblStatus.Text = "Downloading...";
        pbDownload.IsIndeterminate = true;

        var directory = Path.Combine(Path.GetTempPath(), "SettVPN");
        Directory.CreateDirectory(directory);
        var newExe = Path.Combine(directory, $"SettVPN_v{_info.Version}.exe");

        var ok = false;
        string reason = string.Empty;
        for (var attempt = 1; attempt <= 3 && !ok; attempt++)
        {
            try
            {
                using (var response = await _http.GetAsync(
                    _info.DownloadUrl,
                    HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();
                    await using var source = await response.Content.ReadAsStreamAsync();
                    await using var target = File.Create(newExe);
                    await source.CopyToAsync(target);
                }

                var length = new FileInfo(newExe).Length;
                if (_info.Size > 0 && length != _info.Size)
                {
                    throw new InvalidOperationException($"incomplete download ({length} / {_info.Size} bytes)");
                }

                if (_info.Sha256.Length > 0)
                {
                    var actual = await ComputeSha256Async(newExe);
                    if (!actual.Equals(_info.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("SHA-256 mismatch");
                    }

                    _viewModel.Log("Update: SHA-256 verified", StatusLevel.Ok);
                }
                else
                {
                    _viewModel.Log(
                        "Update: release publishes no SHA-256 digest - integrity check unavailable",
                        StatusLevel.Warn);
                }

                var fileVersion = FileVersionInfo.GetVersionInfo(newExe).ProductVersion ?? string.Empty;
                var match = Regex.Match(fileVersion, @"^\d+\.\d+\.\d+");
                if (!match.Success || match.Value != _info.Version)
                {
                    throw new InvalidOperationException($"version mismatch ({fileVersion})");
                }

                ok = true;
            }
            catch (Exception ex)
            {
                reason = ex.Message;
                _viewModel.Log($"Update download failed: {reason}", StatusLevel.Warn);
                TryDelete(newExe);
                await Task.Delay(600);
            }
        }

        if (!ok)
        {
            _viewModel.Log($"Update download failed: {reason}", StatusLevel.Error);
            lblStatus.Text = $"Update failed: {reason}";
            pbDownload.IsIndeterminate = false;
            return;
        }

        lblStatus.Text = "Restarting SETT VPN...";
        try
        {
            if (!LaunchUpdater(newExe))
            {
                lblStatus.Text = "Update failed: could not start the updater";
                return;
            }

            App.ExitForUpdate();
        }
        catch (Exception ex)
        {
            _viewModel.Log($"Self-update failed: {ex.Message}", StatusLevel.Error);
            lblStatus.Text = $"Update failed: {ex.Message}";
        }
    }

    private bool LaunchUpdater(string newExe)
    {
        var currentExe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe))
        {
            return false;
        }

        var logPath = Path.Combine(Path.GetTempPath(), "SettVPN", "updater.log");
        var script = SelfUpdater(newExe, currentExe, logPath, Environment.ProcessId, _info.Sha256);
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var start = new ProcessStartInfo("powershell.exe")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encoded}",
        };

        return Process.Start(start) is not null;
    }

    private static string SelfUpdater(string newExe, string currentExe, string logPath, int pid, string hash) => @"
$ErrorActionPreference = 'Stop'
function Write-UpdLog { param($m) try { Add-Content -Path '__LOG__' -Value ((Get-Date -Format 'HH:mm:ss') + ' ' + $m) -Encoding UTF8 } catch {} }
try { Wait-Process -Id __PID__ -Timeout 15 } catch {}
Start-Sleep -Seconds 1
if ('__HASH__') {
  try { $srcHash = (Get-FileHash -LiteralPath '__NEW__' -Algorithm SHA256 -ErrorAction Stop).Hash.ToLower() }
  catch { Write-UpdLog ('SOURCE HASH ERROR: ' + $_.Exception.Message); exit 1 }
  if ($srcHash -ne '__HASH__') { Write-UpdLog 'SOURCE HASH MISMATCH - aborting'; exit 1 }
}
$copied = $false
for ($i = 0; $i -lt 20 -and -not $copied; $i++) {
  try {
    Copy-Item -LiteralPath '__NEW__' -Destination '__CUR__' -Force -ErrorAction Stop
    $copied = $true
    Write-UpdLog 'COPY OK'
  } catch {
    Write-UpdLog (""COPY RETRY "" + ($i + 1) + ': ' + $_.Exception.Message)
    Start-Sleep -Milliseconds 500
  }
}
if (-not $copied) { Write-UpdLog 'COPY FAILED - aborting relaunch'; exit 1 }
if ('__HASH__') {
  try { $dstHash = (Get-FileHash -LiteralPath '__CUR__' -Algorithm SHA256 -ErrorAction Stop).Hash.ToLower() }
  catch { Write-UpdLog ('DEST HASH ERROR: ' + $_.Exception.Message); exit 1 }
  if ($dstHash -ne '__HASH__') { Write-UpdLog 'DEST HASH MISMATCH - aborting relaunch'; exit 1 }
}
try { Start-Process -FilePath '__CUR__'; Write-UpdLog 'RELAUNCH OK' } catch { Write-UpdLog ('RELAUNCH FAILED: ' + $_.Exception.Message) }
Remove-Item -LiteralPath '__NEW__' -Force -ErrorAction SilentlyContinue
"
        .Replace("__LOG__", Quote(logPath))
        .Replace("__PID__", pid.ToString())
        .Replace("__HASH__", hash)
        .Replace("__NEW__", Quote(newExe))
        .Replace("__CUR__", Quote(currentExe));

    private static string Quote(string path) => path.Replace("'", "''");

    private static async Task<string> ComputeSha256Async(string path)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // Leftover download is overwritten on the next attempt.
        }
    }
}
