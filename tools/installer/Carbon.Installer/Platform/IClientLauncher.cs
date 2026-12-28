// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Platform;

/// <summary>Launches the installed game client and schedules post-exit uninstaller self-deletion.</summary>
public interface IClientLauncher
{
    /// <summary>Launches <paramref name="executablePath"/> and optionally waits to verify healthy startup.</summary>
    Task LaunchAndVerifyAsync(string executablePath, bool verifyHealthyStartup, CancellationToken cancellationToken);

    /// <summary>Launches <paramref name="executablePath"/> without waiting.</summary>
    void Launch(string executablePath);

    /// <summary>Schedules deletion of the running uninstaller binary after it exits.</summary>
    void ScheduleSelfDelete(string executablePath, string? emptyDirToDelete);
}
