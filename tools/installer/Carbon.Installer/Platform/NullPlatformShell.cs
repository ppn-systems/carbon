// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Platform;

/// <summary>No-op OS integration shell for hermetic unit and workflow tests.</summary>
public sealed class NullPlatformShell : IProcessCloser, IShortcutStore, IUninstallStore, IClientLauncher
{
    /// <inheritdoc />
    public void StopRunningIn(string installDir)
    {
    }

    /// <inheritdoc />
    public Task WaitForExitAsync(int processId, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public void CreateShortcuts(
        string displayName,
        string clientExePath,
        string uninstallExePath,
        string installDir,
        string? appUserModelId,
        bool createStartMenu,
        bool createDesktop)
    {
    }

    /// <inheritdoc />
    public void RemoveShortcuts(string displayName)
    {
    }

    /// <inheritdoc />
    public void Register(
        string slug,
        string displayName,
        string publisherName,
        string version,
        string installDir,
        string clientExePath,
        string uninstallExePath,
        string repositoryUrl,
        DateTimeOffset installedAtUtc)
    {
    }

    /// <inheritdoc />
    public void Remove(string slug)
    {
    }

    /// <inheritdoc />
    public string? FindInstallLocation(string slug) => null;

    /// <inheritdoc />
    public Task LaunchAndVerifyAsync(string executablePath, bool verifyHealthyStartup, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    /// <inheritdoc />
    public void Launch(string executablePath)
    {
    }

    /// <inheritdoc />
    public void ScheduleSelfDelete(string executablePath, string? emptyDirToDelete)
    {
    }
}
