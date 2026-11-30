# Legacy PowerShell app

Reference copy of the original SettVPN implementation, kept after the move to C#/.NET 10.

**It is not built, tested or shipped by CI.** The active application lives in `src/`.

## Contents

| File | Original role |
| :--- | :--- |
| `SettVPN_Full.ps1` | Backend: sources, parsers, Xray lifecycle, proxy, firewall, TUN, updater |
| `SettVPN_Gui.ps1` | WPF UI loaded from XAML at runtime, list population, settings, tray |
| `launcher.cs` | Old `SettVPN.exe` launcher: hosts PowerShell in-process and embeds resources |
| `app.manifest` | Old launcher manifest (admin, DPI, Windows 10/11 compatibility) |
| `parse-check.ps1` | Old parser smoke test |
| `unit-tests.ps1` | Old 252-test PowerShell suite |
| `integration-tests.ps1` | Old optional integration tests |
| `parity/` | Parity fixtures generator used as the oracle during the migration |

## Why it is here

- Behaviour reference for anything the C# port needs to match.
- `parity/Generate-Expected.ps1` still generates `src/SettVpn.Tests/Fixtures/parity-expected.json` from `SettVPN_Full.ps1`.

## Running the parity generator

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Legacy\parity\Generate-Expected.ps1
```

## Rebuilding the old exe (historical)

The original build script was replaced by the .NET wrapper. To rebuild the old launcher, recover the script from a tag before the migration:

```powershell
git show v1.7.7:build.ps1 > Legacy/build-old.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Legacy\build-old.ps1
```

The generated `SettVPN.exe` is ignored by git. Do not ship it: the supported build is:

```powershell
.\build.ps1
```

## Notes

- The old app required Windows PowerShell 5.1 and ran elevated at startup.
- TUN and kill switch in the old app relied on an elevated supervisor script.
- 227 xUnit tests now cover the C# port; the old PowerShell suite is kept for reference only.
