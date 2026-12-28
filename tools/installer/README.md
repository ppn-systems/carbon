# Carbon Windows Installer & Uninstaller

Native AOT Windows setup wizard (`tools/installer/Carbon.Installer/Carbon.Installer.csproj`), dedicated uninstaller, and WiX v5 bootstrapper MSI (`tools/installer/msi/Package.wxs`). See [ADR-207](../../docs/adr/ADR-207-windows-bootstrapper-installer-and-eula.md).

## Layout

- `tools/installer/Carbon.Installer/Carbon.Installer.csproj` — Standalone `WinExe` emitting `Installer.exe` (`PE` subsystem 2, Windows GUI). When copied or renamed to `Uninstall.exe`, launching it automatically opens the Uninstall Wizard.
- `tools/installer/Carbon.Installer/Catalog/` — Semantic version parsing, manifest/GitHub release documents, SHA-256 & ECDSA validation (`ManifestValidator`), and `ReleaseCatalog`.
- `tools/installer/Carbon.Installer/Deployment/` — HTTP `Range` resumable download (`ArchiveDownloader`), Zip-Slip-safe `ZipExtractor`, atomic `DirectoryTransaction`, and `InstallerWorkflow`.
- `tools/installer/Carbon.Installer/Platform/` — OS boundary interfaces and Windows implementations (`TempUninstallRelauncher`, `WindowsProcessCloser`, `WindowsShortcutStore`, `WindowsUninstallStore`, `WindowsClientLauncher`, `NullPlatformShell`).
- `tools/installer/Carbon.Installer/Localization/` — Bilingual Vietnamese/English strings (`UiLanguage`, `LocalizedText`).
- `tools/installer/Carbon.Installer/Ui/` — Adaptive Light/Dark & DWM Accent `SystemTheme`, `WizardPainter`, and custom-rendered High-DPI Fluent Win32 windows (`SetupWindow`, `UninstallWindow`, `UpdateWindow`).
- `tools/installer/msi/Package.wxs` & `tools/installer/msi/Eula.rtf` — Per-user WiX v5 bootstrapper MSI (`Welcome` → `License Agreement` → `Verify` → `Exit & Launch`) that presents the bilingual Carbon EULA & Privacy Policy and installs `Installer.exe` into `%LocalAppData%\Programs\Carbon`.
- `tools/installer/msi/Build-Msi.ps1` — Publishes Native AOT `Installer.exe` and builds the `.msi` package.

## Building locally (Windows)

Install WiX v5 and its UI extension once:

```powershell
dotnet tool install --global wix --version 5.0.2
wix extension add --global WixToolset.UI.wixext/5.0.2
```

Build the Native AOT installer and `.msi` package:

```powershell
pwsh -NoProfile -File tools/installer/msi/Build-Msi.ps1 -Version 0.2.0 -OutputMsi artifacts/Carbon-Installer-0.2.0-win-x64.msi
```

## Command-line flags

- `--install` (default for `Installer.exe`) — Open the 4-step Setup Wizard or run silently with `--silent`.
- `--from-msi` — Passed by the MSI bootstrapper on Finish.
- `--version <semver>` — Select a specific release version.
- `--github-token <token>` — Optional GitHub token for discovering and downloading Draft releases (falls back to `CARBON_GITHUB_TOKEN`, `GITHUB_TOKEN`, `GH_TOKEN`, or `gh auth token`).
- `--apply-staged --staged-zip <path> [--wait-pid <pid>]` — Apply a pre-downloaded update archive atomically while preserving `<install-dir>\mods`.
- `--uninstall` (default when launched as `Uninstall.exe`) — Open the 3-step Uninstall Wizard (clones to `%TEMP%` via `--from-temp` so the install folder is removed synchronously, cleans up the hidden per-user MSI bootstrapper, and supports `--silent`, `--purge-mods`, `--purge-user-data`).
