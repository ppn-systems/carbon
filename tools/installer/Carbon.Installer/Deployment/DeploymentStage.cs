// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Installer.Deployment;

/// <summary>Logical stages reported during installation, update, and uninstallation.</summary>
public enum DeploymentStage
{
    /// <summary>Checking release catalog or preparing environment.</summary>
    Preparing = 0,

    /// <summary>Downloading and verifying archive checksums.</summary>
    Downloading = 1,

    /// <summary>Stopping running processes, extracting, and swapping directories.</summary>
    Applying = 2,

    /// <summary>Registering Windows Uninstall metadata and shortcuts.</summary>
    Registering = 3,

    /// <summary>Operation completed.</summary>
    Completed = 4,
}
