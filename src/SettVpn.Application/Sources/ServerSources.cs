namespace SettVpn.Application.Sources;

/// <summary>Built-in free-server sources, same URLs/cache names as Get-AllConfigs.</summary>
public static class ServerSources
{
    public static IReadOnlyList<ServerSource> Create(string cacheDirectory) =>
    [
        new(
            "https://raw.githubusercontent.com/freeVpnMan/abc-configs-free-vpn-proxy/main/README.md",
            Path.Combine(cacheDirectory, "abc-configs-README.md"),
            "abc-configs",
            ServerSourceKind.ReadmeTable),
        new(
            "https://raw.githubusercontent.com/Pawdroid/Free-servers/main/sub",
            Path.Combine(cacheDirectory, "pawdroid-sub.txt"),
            "Pawdroid",
            ServerSourceKind.LinkList),
        new(
            "https://raw.githubusercontent.com/peasoft/NoMoreWalls/master/list.txt",
            Path.Combine(cacheDirectory, "peasoft-sub.txt"),
            "peasoft",
            ServerSourceKind.LinkList),
        new(
            "https://raw.githubusercontent.com/awesome-vpn/awesome-vpn/master/all",
            Path.Combine(cacheDirectory, "awesome-vpn-sub.txt"),
            "awesome-vpn",
            ServerSourceKind.LinkList),
        new(
            "https://raw.githubusercontent.com/mahdibland/ShadowsocksAggregator/master/Eternity.txt",
            Path.Combine(cacheDirectory, "eternity-sub.txt"),
            "Eternity",
            ServerSourceKind.LinkList),
        new(
            "https://raw.githubusercontent.com/barry-far/V2ray-Config/main/Sub1.txt",
            Path.Combine(cacheDirectory, "barry-sub1.txt"),
            "barry-far",
            ServerSourceKind.LinkList),
    ];
}
