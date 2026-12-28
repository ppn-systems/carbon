// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer.Deployment;

/// <summary>Uninstallation configuration specifying optional purge flags while preserving player data by default.</summary>
public sealed record UninstallOptions(
    string InstallDir,
    bool PurgeMods,
    bool PurgePlayerData,
    string? PlayerDataDir = null);
