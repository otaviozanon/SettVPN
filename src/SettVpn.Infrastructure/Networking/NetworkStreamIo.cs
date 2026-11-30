namespace SettVpn.Infrastructure.Networking;

internal static class NetworkStreamIo
{
    /// <summary>Reads up to buffer.Length bytes, bounded by the timeout (PS reads with a deadline).</summary>
    public static async Task<int> ReadAtMostAsync(
        Stream stream,
        byte[] buffer,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total), timeoutSource.Token).ConfigureAwait(false);
            if (read <= 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }
}
