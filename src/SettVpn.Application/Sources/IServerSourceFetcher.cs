namespace SettVpn.Application.Sources;

public interface IServerSourceFetcher
{
    Task<string?> FetchAsync(ServerSource source, CancellationToken cancellationToken);
}
