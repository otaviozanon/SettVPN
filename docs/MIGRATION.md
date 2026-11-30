# Migração SettVPN: PowerShell → C#/.NET 10

Mapa de paridade. O código antigo em `Core/` é referência de comportamento, não de estrutura.

## Estrutura

| Projeto | Responsabilidade |
| :--- | :--- |
| `SettVpn.Domain` | Modelos puros: `ServerConfig` e variantes, `ConfigKey`, formatação |
| `SettVpn.Protocols` | Parsers de links, parâmetros de transporte, política de suporte, helpers de texto |
| `SettVpn.Xray` | Geração do JSON do Xray (inbounds, outbounds, TUN, split, API) |
| `SettVpn.Application` | Casos de uso: catálogo, ping, sampling, scan, país, tradução, status |
| `SettVpn.Infrastructure` | I/O: HTTP, Xray, proxy, firewall, autostart, settings, log, update |
| `SettVpn.Ui` | WPF: MainWindow, Settings, Split, Update, tray, ViewModel |
| `SettVpn.App` | CLI auxiliar (`--catalog`, `--version`) |
| `SettVpn.Tests` | xUnit + fixtures de paridade |

## Paridade por função

| PowerShell | C# |
| :--- | :--- |
| `ConvertTo-Config` / parsers | `Protocols/Links/*LinkParser`, `ServerLinkParser` |
| `Get-ConfigKey` | `ServerConfig.ConfigKey` |
| `Get-ShortName` | `ServerDisplayName.Shorten` |
| `Format-Bytes` | `ByteSize.Format` |
| `Get-AllConfigs` / fontes | `ServerCatalogLoader`, `ServerSources` |
| `Get-ConfigsWithPing` | `PingCoordinator`, `TcpPinger` |
| `Get-FairSample` / `Get-SpreadSample` | `Sampling` |
| `Scan-StableServers` | `ServerScanService`, `ServerStabilityTester` |
| `Get-ServerPingMs` | `ServerCandidate.EffectivePingMs` (túnel > TCP) |
| `Get-CountryLabel` | `CountryResolver`, `CountryNames`, `GeoIpDatabase` |
| `Generate-V2RayConfig` | `XrayConfigBuilder`, `StreamSettingsBuilder`, `SplitRoutingRules` |
| `Start-V2Ray` / `Stop-V2Ray` | `XrayProcessManager` (proxy), `TunSupervisor` (TUN) |
| `New-SupervisorScript` | `TunSupervisor.Run` (`--supervise`) |
| `Enable-SystemProxy` / `Disable-SystemProxy` | `SystemProxy` |
| `Enable-SettVpnKillSwitch` / `Restore-SettVpnFirewall` | `KillSwitchService` + supervisor |
| `Set-AutoStart` / `Test-AutoStart` | `AutoStartService`, `ScheduledTaskService` |
| `Get-TrafficStats` | `TrafficStatsClient`, `TrafficStatsParser` |
| `Test-V2RayTunnel` / `Test-V2RayTun` | `TunnelProbe`, `TunnelUdpProbe`, `TunnelLatencyProbe`, `TunReadinessProbe` |
| `Add-GuiLog` | `MainViewModel.Log`, `StatusReporter`, `AppLog` |
| `Populate-ServerList` | `MainWindow.PopulateServerList` |
| `Update-CountryFilter` | `MainWindow.UpdateCountryFilter` |
| `Update-GuiStatus` | `MainWindow.UpdateGuiStatus` |
| `Start-GuiStats` | `MainViewModel.RefreshTrafficAsync` (DispatcherTimer) |
| `Show-SplitDialog` | `SplitWindow` |
| `New-UpdateWindow` / `Invoke-CheckForUpdates` | `UpdateWindow`, `UpdateService` |
| `Apply-Language` / `Translate-UiTree` | `Translator`, `UiTranslator` |

## Testes

- Fixtures: `src/SettVpn.Tests/Fixtures/parity-expected.json`.
- Gerador de referência: `Legacy/parity/Generate-Expected.ps1` (usa `Legacy/SettVPN_Full.ps1`).
- 227 testes xUnit cobrem parsers, config Xray, split, scan, país, settings, proxy, autostart, update, TUN e supervisor.
- Teste supervisionado de TUN/kill switch: `tools/supervised-test/Run-SupervisedTest.ps1`.

## Diferenças intencionais

- UI é WPF/C#, não PowerShell + XAML carregado em runtime.
- TUN roda em processo supervisor elevado separado; a UI fica sem privilégio.
- O supervisor cria endereço, rotas, DNS e rota IPv6 manualmente (Xray 26.3.27 ignora `autoSystemRoutingTable` no Windows 11 26200).
- Kill switch só é aplicado pelo supervisor (o PS também elevava um supervisor).
- Atualização é verificada no boot, mas o download/troca é C# + script PowerShell elevado apenas na troca.
- Refresh e teste de estabilidade rodam automaticamente ao abrir.
