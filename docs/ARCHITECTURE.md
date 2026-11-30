# Arquitetura

## Princípios

- Uma responsabilidade por arquivo; dependências apontam para dentro.
- `Domain` e `Xray` sem I/O; `Infrastructure` concentra sistema operacional e rede.
- UI não fala com Xray/firewall diretamente: usa `Application`/`Infrastructure`.

```
Ui ──► Application ──► Domain
│         │
└────► Infrastructure ──► Xray / Protocols / Domain
```

`SettVpn.App` é uma CLI auxiliar; `SettVpn.Tests` referencia todos.

## Fluxos

### Refresh / scan

1. `ServerCatalogLoader` baixa as 6 fontes (cache de 10 min, fallback stale).
2. Parsers geram `ServerConfig`; dedupe por `ConfigKey`; cap de 400.
3. `PingCoordinator` faz TCP em lotes e ordena por latência.
4. `CountryResolver`: nome → Cloudflare → GeoIP offline → ip-api.
5. `ServerScanService` amostra 40 servidores e testa cada um com uma instância Xray isolada: TCP + UDP + latência HTTP 204 via SOCKS.
6. Lista final contém só estáveis; `RealPingMs` alimenta lista, cor e ordenação.

### Conexão proxy

`ConnectionService` → `XrayProcessManager`:

1. Pré-checagem de portas e limpeza de xray órfão (`XrayStateStore`).
2. Gera `config.json` (SOCKS 10808, HTTP 10809, API 10085).
3. Sobe `v2ray run -c`, espera tunnel e estabilidade.
4. Mede latência real e exit IP.
5. Liga o proxy do Windows (`SystemProxy`, backup/restore).
6. Disconnect restaura o proxy e mata o processo; a PID fica em `xray-state.json` para o próximo start.

### Conexão TUN + kill switch

UI → `TunSupervisor` → `SettVPN.exe --supervise <request>` (UAC, oculto):

1. Supervisor sobe o Xray com `config.json` TUN.
2. Supervisor espera o adaptador (`Xray Tunnel`), atribui `10.0.0.1/16`, cria rota default, DNS `1.1.1.1/8.8.8.8`, endereço IPv6 `fc00::1` e rota `::/0`.
3. Para evitar loop, adiciona rota host do servidor proxy pelo gateway/interface física.
4. UI confirma adaptador + rota default e escreve `ready.txt`.
5. Supervisor aplica o kill switch (firewall COM, regras Outbound) e escreve `killswitch.txt`.
6. UI segue com estabilidade/latência/exit IP.
7. Stop: `stop.txt`; supervisor mata Xray e restaura o firewall.
8. Se a UI morrer, o supervisor detecta o PID pai e restaura sozinho.
9. Próximo boot: `--cleanup-tun` elevado remove xray/firewall órfãos.

Arquivos: `%LOCALAPPDATA%\SettVPN\tun\` (`state.json`, `supervisor.log`, `xray-console.log`, `xray.log`).

### Atualização

`UpdateService` consulta a última release do GitHub; `UpdateWindow` confirma, baixa com tamanho + SHA-256, valida a versão do arquivo e dispara um script PowerShell elevado que espera o app fechar, troca o exe e reabre.

## Caminhos

| Dado | Local |
| :--- | :--- |
| Settings | `%APPDATA%\SettVPN\settings.json` |
| Xray, wintun, geoip, split, log | `%LOCALAPPDATA%\SettVPN\` |
| Cache das fontes | `%LOCALAPPDATA%\SettVPN\sources\` |
| Estado do TUN | `%LOCALAPPDATA%\SettVPN\tun\` |
| Estado do xray proxy | `%LOCALAPPDATA%\SettVPN\xray-state.json` |
| Backup do proxy | `%LOCALAPPDATA%\SettVPN\proxy-backup.json` |
| Backup do firewall | `%LOCALAPPDATA%\SettVPN\killswitch-backup.json` |

## Segurança

- Kill switch exige admin e só roda no supervisor; regras Outbound para xray, loopback e interface TUN.
- Backup do firewall é escrito antes de bloquear e restaurado de forma idempotente.
- `tools/killswitch-restore.ps1` recupera firewall, proxy e processos órfãos manualmente.
- Recursos embutidos (Xray/wintun/geoip) são extraídos com verificação SHA-256 em `EmbeddedResourceExtractor`.
- Update só substitui o exe com tamanho, SHA-256 e versão conferidos.

## Build e CI

- `build.ps1`: baixa/verifica dependências em `Build/deps` e publica `dist\SettVpn-fx` (framework-dependent) ou `dist\SettVpn-sc`.
- CI: build + 227 testes; em tag `v*` publica release com `SettVPN.exe` e `SettVPN.zip`.
- Requisito de execução: Windows 10/11 x64 + .NET 10 Desktop Runtime (ou build self-contained).
