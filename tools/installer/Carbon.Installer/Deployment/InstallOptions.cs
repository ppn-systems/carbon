// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Installer.Catalog;

namespace Carbon.Installer.Deployment;

/// <summary>Installation configuration chosen by the user for the canonical Carbon directory.</summary>
public sealed record InstallOptions(
    string InstallDir,
    ReleaseEntry Release,
    bool CreateDesktopShortcut,
    bool CreateStartMenuShortcut);
