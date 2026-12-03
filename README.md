<div align="center">

# ⚡ SETT VPN

**Free VPN client for Windows.** Fetches public server configs, tests them end-to-end, and tunnels your traffic through the embedded Xray-core — system proxy or full TUN mode. Single-file `.exe`, no installation.

[![Platform](https://img.shields.io/badge/platform-Windows-1f6feb.svg?style=flat-square)]()
[![.NET](https://img.shields.io/badge/.NET-10-512bd4.svg?style=flat-square)]()
[![License](https://img.shields.io/badge/license-GPL--3.0-3fb950.svg?style=flat-square)](LICENSE)

</div>

---

## Quick start

1. Install the **.NET 10 Desktop Runtime** (or use the self-contained build).
2. Download `SettVPN.exe` from [Releases](../../releases) and run it.
3. On launch the app refreshes the list automatically: it downloads configs, pings them (TCP), then tests a spread sample end-to-end. The final list appears in ~1 minute with real tunnel latency.
4. Click **CONNECT**. In proxy mode the Windows proxy is enabled automatically, so your browser IP changes immediately.

> Unsigned binary: Windows may show _"Unknown publisher"_ → **More info → Run anyway**.

## Features

|                         |                                                                                   |
| :---------------------- | :-------------------------------------------------------------------------------- |
| **Auto refresh**        | list loads and is stability-tested on launch                                      |
| **Two latency columns** | real tunnel latency (HTTP 204 via SOCKS) and TCP handshake, side by side          |
| **Live list only**      | dead servers never make it to the list                                            |
| **English / Português** | switchable in Settings, remembered                                                |
| **Start options**       | minimized to tray and/or start with Windows (scheduled task)                      |
| **System proxy**        | enabled/disabled around the connection, previous settings restored                |
| **TUN mode**            | routes everything (Discord voice, games) through a Wintun adapter                 |
| **Kill switch**         | firewall blocks all outbound except the tunnel — TUN mode                         |
| **Split tunneling**     | domains and IPs/CIDRs that bypass the VPN — TUN mode                              |
| **Traffic stats**       | live upload/download counters from Xray's stats API                               |
| **Offline GeoIP**       | country labels from an embedded DB-IP database                                    |
| **Updater**             | checks GitHub Releases on boot, verifies size + SHA-256 (required), swaps the exe |

## Proxy vs TUN

|                                   | System proxy                                                 | TUN mode               |
| :-------------------------------- | :----------------------------------------------------------- | :--------------------- |
| **Covers**                        | apps that respect the Windows proxy (browsers, Discord text) | everything — TCP + UDP |
| **Discord voice**                 | ❌                                                           | ✅                     |
| **Kill switch / split tunneling** | ❌                                                           | ✅                     |
| **Ports**                         | HTTP `10809`, SOCKS5 `10808`                                 | virtual adapter        |
| **Admin**                         | no                                                           | yes (UAC per connect)  |

They are mutually exclusive. SOCKS5 stays available at `127.0.0.1:10808` for apps configured manually.

In TUN mode the supervisor assigns `10.0.0.1/16`, installs the IPv4 default route, sends DNS to `1.1.1.1`/`8.8.8.8` through the tunnel and keeps the proxy server reachable outside the TUN (host routes removed on disconnect). The elevated supervisor runs Xray from an admin-only copy in `%ProgramFiles%\SettVPN\tun-bin`. IPv6 is not routed by the app; with the kill switch on it stays blocked (no leak).

## Supported protocols

| Protocol    | Transports                     |
| :---------- | :----------------------------- |
| VLESS       | tcp, ws · none / tls / reality |
| Trojan      | tcp, ws · tls                  |
| VMess       | tcp, ws · none / tls           |
| Shadowsocks | tcp (SIP002 and legacy links)  |

`grpc` and `xhttp` transports are filtered out (unsupported/unstable). Links with port `0` or above `65535` are rejected.

## Requirements

- Windows 10/11, 64-bit
- .NET 10 Desktop Runtime for the framework-dependent build (`dist/SettVpn-fx`); the self-contained build needs nothing
- Administrator (UAC) only for TUN, kill switch and firewall restore

## Legacy PowerShell app

The original PowerShell implementation is kept in [`Legacy/`](Legacy/README.md) as a behaviour reference and parity oracle. It is not built, tested or shipped by CI. The supported app is this C#/.NET build.

## How it works

1. Downloads config links from public free-server lists (10-minute cache).
2. Parses `vless://`, `trojan://`, `vmess://`, `ss://`; deduplicates; caps at 400.
3. Pings all servers (TCP), then tests an evenly spread sample of 40: real core instance, tunnel check, TCP + UDP, HTTP request for real latency.
4. Connects with the embedded Xray-core and exposes SOCKS5 `127.0.0.1:10808` + HTTP `127.0.0.1:10809`, plus a TUN adapter when enabled.
5. TUN and kill switch run in a hidden elevated supervisor; if the UI dies, the supervisor restores the firewall and stops Xray.

Data lives in `%LOCALAPPDATA%\SettVPN` (Xray, wintun, geoip, logs, TUN state); settings in `%APPDATA%\SettVPN\settings.json`.

## Notes

- **Free servers are unreliable.** Lists change constantly; that is why the app tests before showing.
- **Use at your own risk.** Public lists may include servers from unknown operators. Do not send sensitive data through them.
- **Antivirus warnings** may appear: the single-file exe embeds Xray. The source is fully auditable in this repository.
- **Server sources:** [abc-configs](https://github.com/freeVpnMan/abc-configs-free-vpn-proxy), [Pawdroid Free-servers](https://github.com/Pawdroid/Free-servers), [peasoft NoMoreWalls](https://github.com/peasoft/NoMoreWalls), [awesome-vpn](https://github.com/awesome-vpn/awesome-vpn), [ShadowsocksAggregator](https://github.com/mahdibland/ShadowsocksAggregator), [barry-far V2ray-Config](https://github.com/barry-far/V2ray-Config).
- **GeoIP:** DB-IP Lite, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) © [DB-IP](https://db-ip.com).

## License

GPL-3.0. See [LICENSE](LICENSE).
