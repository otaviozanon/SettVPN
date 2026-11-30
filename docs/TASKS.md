# Tarefas da migração

Estado em 2026-11-30. O app novo é C#/.NET 10; o PowerShell em `Core/` ainda existe só como referência até o teste final.

## Fases

| Fase | Escopo | Estado |
| :--- | :--- | :--- |
| 0 | Fundação: solução, projetos, docs, `.gitignore`, CI inicial | concluída |
| 1 | Núcleo puro: parsers, parâmetros, config Xray, split, formatação | concluída |
| 2 | App shell: settings, log, fontes HTTP, catálogo, i18n, extração | concluída |
| 3 | Rede: portas, ping, sampling, scan assíncrono, estabilidade | concluída |
| 4 | Windows: Xray, proxy, autostart, GeoIP, stats, TUN, kill switch | concluída e validada em 2026-11-30 |
| 5 | UI WPF: paridade visual e funcional com o app PowerShell | concluída |
| 6 | Cutover: build, CI, docs, remoção do legado, commit | em andamento |

## Fase 4 — validada

Implementado e testado:

- `XrayProcessManager` (proxy) e `TunSupervisor` (TUN elevado, oculto).
- `ConnectionService`: connect/disconnect/reconnect, proxy, TUN, estabilidade, latência real, exit IP.
- Kill switch via COM, aplicado/restaurado **pelo supervisor** (admin).
- Limpeza de órfãos no boot: xray de proxy, TUN e firewall (`XrayStateStore`, `--cleanup-tun`, `RestoreOrphan`).
- `AutoStartService`: tarefa agendada com privilégio máximo + Run key como fallback.

Resultados do teste supervisionado (`tools/supervised-test/Run-SupervisedTest.ps1`):

- TUN conecta, cria adaptador, rotas IPv4, DNS via túnel e exit IP muda.
- Kill switch aplica perfis Block e 3 regras Outbound; túnel continua funcionando; disconnect restaura Allow, remove regras e backup.
- Matar a UI restaura firewall/xray em segundos.
- Matar o supervisor e reabrir roda `--cleanup-tun` e recupera.
- Crash com proxy ativo restaura o proxy no próximo start.

Limitações conhecidas:

- Xray 26.3.27 ignora `autoSystemRoutingTable` no Windows 11 26200; o supervisor cria endereço, rotas, DNS e rota IPv6 manualmente.
- IPv6 não é roteado pelo app; com kill switch fica bloqueado (sem vazamento).
- Recuperação manual: `tools\killswitch-restore.ps1` como administrador.

## Fase 5 — concluída

- XAML original portado; lista, busca, país, sort, progresso, log colorido.
- Duplo ping: túnel (HTTP 204 via SOCKS) + TCP, com `ms` nas linhas e cabeçalho.
- Settings, Split tunneling, Update, idioma em runtime, tray, instância única.
- Acessibilidade básica (`AutomationProperties.Name`, live region no status) e layout arredondado.
- Atualização automática da lista e do teste de estabilidade ao abrir.

## Fase 6 — cutover

Concluído:

- `build.ps1` prepara dependências (Xray/wintun/geoip com SHA-256) e publica o exe single-file.
- Workflow: build + testes + publish + artefato + release.
- Ícone e versão no exe; publish framework-dependent (~38 MB) e self-contained opcional.
- `README.md`, `docs/MIGRATION.md`, `docs/ARCHITECTURE.md` atualizados.

Pendente:

- Validar o updater com uma release publicada (download, SHA-256, troca do exe).
- Legado movido para `Legacy/` (PowerShell, launcher, testes e gerador de paridade) com `Legacy/README.md`; não é compilado nem empacotado.
- `docs/`, `src/` e `tools/` entram no commit da versão C#.
- Teste manual final do usuário.
- Commit/PR.

## Dívidas

- Updater não validado com release real.
- VMess `Params` continua sempre vazio (paridade com o PS).
- `ByteSize` usa cultura invariante (PS usava a cultura atual).
- `docs/` e `src/` ainda não commitados.

## Critério de pronto

Release candidate com todas as funções do app atual, teste manual aprovado, PowerShell removido e CI verde.
