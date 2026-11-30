using System.Diagnostics;

namespace SettVpn.Infrastructure.Xray;

/// <summary>
/// Port of Get-TrafficStats (process half): runs `v2ray api statsquery` and feeds the
/// output to TrafficStatsParser.
/// </summary>
public sealed class TrafficStatsClient
{
    private readonly string _executablePath;

    public TrafficStatsClient(string executablePath)
    {
        _executablePath = executablePath;
    }

    public async Task<TrafficSnapshot?> QueryAsync(
        int apiPort,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (apiPort <= 0 || string.IsNullOrEmpty(_executablePath))
        {
            return null;
        }

        try
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);

            var startInfo = new ProcessStartInfo
            {
                FileName = _executablePath,
                Arguments = $"api statsquery --server=127.0.0.1:{apiPort}",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return null;
            }

            var stdout = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeoutSource.Token);
            await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);

            return TrafficStatsParser.Parse(await stdout.ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
