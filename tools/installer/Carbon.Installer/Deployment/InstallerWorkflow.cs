// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Localization;
using Carbon.Installer.Platform;

namespace Carbon.Installer.Deployment;

/// <summary>Orchestrates Carbon release discovery, web installation, staged updates, and clean uninstallation.</summary>
public sealed class InstallerWorkflow
{
    private readonly IReleaseSource _releaseSource;
    private readonly IArchiveDownloader _downloader;
    private readonly IArchiveExtractor _extractor;
    private readonly IProcessCloser _processes;
    private readonly IShortcutStore _shortcuts;
    private readonly IUninstallStore _uninstallStore;
    private readonly IClientLauncher _launcher;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new <see cref="InstallerWorkflow"/>.</summary>
    public InstallerWorkflow(
        IReleaseSource releaseSource,
        IArchiveDownloader downloader,
        IArchiveExtractor extractor,
        IProcessCloser processes,
        IShortcutStore shortcuts,
        IUninstallStore uninstallStore,
        IClientLauncher launcher,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(releaseSource);
        ArgumentNullException.ThrowIfNull(downloader);
        ArgumentNullException.ThrowIfNull(extractor);
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(shortcuts);
        ArgumentNullException.ThrowIfNull(uninstallStore);
        ArgumentNullException.ThrowIfNull(launcher);

        _releaseSource = releaseSource;
        _downloader = downloader;
        _extractor = extractor;
        _processes = processes;
        _shortcuts = shortcuts;
        _uninstallStore = uninstallStore;
        _launcher = launcher;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Fetches installable Carbon releases.</summary>
    public Task<IReadOnlyList<ReleaseEntry>> FetchReleasesAsync(CancellationToken cancellationToken) =>
        _releaseSource.FetchReleasesAsync(cancellationToken);

    /// <summary>Executes an interactive <see cref="InstallOptions"/> plan.</summary>
    public async Task<string> InstallAsync(
        InstallOptions options,
        bool launchAfter,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);

        string safeInstallDir = InstallPaths.ValidateTargetDirectory(
            options.InstallDir,
            InstallPaths.PlayerDataDirectory());

        string stagingDir = InstallPaths.StagingDirectory(safeInstallDir);
        _ = Directory.CreateDirectory(stagingDir);
        ReleaseArchive archive = options.Release.Archive;
        string stagedZipPath = Path.Combine(
            stagingDir,
            string.IsNullOrWhiteSpace(archive.FileName)
                ? $"carbon-desktop-v{options.Release.Version}-win-x64.zip"
                : archive.FileName);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Downloading,
            LocalizedText.Downloading(language, options.Release.Version),
            0.15));
        await _downloader.DownloadAsync(archive, stagedZipPath, language, progress, cancellationToken).ConfigureAwait(false);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Applying,
            LocalizedText.StoppingRunningApp(language),
            0.80));
        _processes.StopRunningIn(safeInstallDir);

        await this.DeployArchiveAsync(
            stagedZipPath,
            safeInstallDir,
            options.Release.Version,
            options.CreateStartMenuShortcut,
            options.CreateDesktopShortcut,
            verifyHealthyStartup: false,
            launchAfter,
            language,
            progress,
            cancellationToken).ConfigureAwait(false);

        DirectoryTransaction.DeleteDirectory(stagingDir);
        progress?.Report(new DeploymentProgress(
            DeploymentStage.Completed,
            LocalizedText.InstallCompleted(language),
            1.0));
        return options.Release.Version;
    }

    /// <summary>Resolves the release catalog and installs from CLI <see cref="CommandArguments"/>.</summary>
    public async Task<string> InstallHeadlessAsync(
        CommandArguments arguments,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Preparing,
            LocalizedText.CheckingRelease(language),
            0.05));
        IReadOnlyList<ReleaseEntry> available = await _releaseSource.FetchReleasesAsync(cancellationToken).ConfigureAwait(false);
        if (available.Count == 0)
        {
            throw new ReleaseNotFoundException($"No Windows release archive found for {ProductIdentity.DisplayName}.");
        }

        ReleaseEntry selected = available[0];
        if (!string.IsNullOrWhiteSpace(arguments.TargetVersion))
        {
            string normalizedTarget = arguments.TargetVersion.Trim().TrimStart('v', 'V');
            foreach (ReleaseEntry candidate in available)
            {
                if (string.Equals(candidate.Version, normalizedTarget, StringComparison.OrdinalIgnoreCase))
                {
                    selected = candidate;
                    break;
                }
            }
        }

        InstallOptions options = new(
            arguments.InstallDir,
            selected,
            arguments.CreateDesktopShortcut,
            arguments.CreateStartMenuShortcut);
        return await this.InstallAsync(options, arguments.LaunchAfter, language, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Applies a pre-downloaded staged update archive with automatic crash rollback.</summary>
    public async Task ApplyStagedUpdateAsync(
        CommandArguments arguments,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (string.IsNullOrWhiteSpace(arguments.StagedZipPath) || !File.Exists(arguments.StagedZipPath))
        {
            throw new FileNotFoundException("Staged update archive was not found.", arguments.StagedZipPath);
        }

        if (arguments.WaitPid > 0)
        {
            progress?.Report(new DeploymentProgress(
                DeploymentStage.Preparing,
                LocalizedText.StoppingRunningApp(language),
                0.10));
            await _processes.WaitForExitAsync(arguments.WaitPid, cancellationToken).ConfigureAwait(false);
        }

        _processes.StopRunningIn(arguments.InstallDir);
        string version = string.IsNullOrWhiteSpace(arguments.TargetVersion) ? "0.0.0" : arguments.TargetVersion;

        await this.DeployArchiveAsync(
            arguments.StagedZipPath,
            arguments.InstallDir,
            version,
            createStartMenuShortcut: false,
            createDesktopShortcut: false,
            verifyHealthyStartup: true,
            arguments.LaunchAfter,
            language,
            progress,
            cancellationToken).ConfigureAwait(false);

        DirectoryTransaction.DeleteFile(arguments.StagedZipPath);
        progress?.Report(new DeploymentProgress(
            DeploymentStage.Completed,
            LocalizedText.UpdateApplied(language),
            1.0));
    }

    /// <summary>Cleanly removes Carbon while preserving player worlds and local mods by default.</summary>
    public Task UninstallAsync(
        UninstallOptions options,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        string playerDataDir = string.IsNullOrWhiteSpace(options.PlayerDataDir)
            ? InstallPaths.PlayerDataDirectory()
            : options.PlayerDataDir;
        string fullPlayerDataDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(playerDataDir));
        string fullInstallDir = InstallPaths.ValidateTargetDirectory(options.InstallDir, fullPlayerDataDir);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Preparing,
            LocalizedText.StoppingRunningApp(language),
            0.15));
        _processes.StopRunningIn(fullInstallDir);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Registering,
            LocalizedText.RemovingShortcuts(language),
            0.40));
        _shortcuts.RemoveShortcuts(ProductIdentity.DisplayName);
        _uninstallStore.Remove(ProductIdentity.Slug);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Applying,
            LocalizedText.RemovingFiles(language, options.PurgePlayerData),
            0.70));

        string? currentPath = Environment.ProcessPath is { Length: > 0 } p ? Path.GetFullPath(p) : null;
        bool runningFromInstallDir = InstallPaths.IsPathInsideDirectory(currentPath, fullInstallDir);

        string localModsDir = Path.GetFullPath(InstallPaths.ModsDirectory(fullInstallDir));
        bool preserveMods = !options.PurgeMods && InstallPaths.HasEntries(localModsDir);

        if (runningFromInstallDir && currentPath is not null)
        {
            try
            {
                string relocatedTempExe = InstallPaths.TempUninstallerPath();
                string? tempParent = Path.GetDirectoryName(relocatedTempExe);
                if (!string.IsNullOrEmpty(tempParent))
                {
                    _ = Directory.CreateDirectory(tempParent);
                }

                File.Move(currentPath, relocatedTempExe, overwrite: true);
                currentPath = relocatedTempExe;
                runningFromInstallDir = false;
                _launcher.ScheduleSelfDelete(relocatedTempExe, emptyDirToDelete: null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        if (Directory.Exists(fullInstallDir))
        {
            if (runningFromInstallDir || preserveMods)
            {
                IoRetry.Run(() =>
                {
                    foreach (string entry in Directory.GetFileSystemEntries(fullInstallDir))
                    {
                        string fullEntry = Path.GetFullPath(entry);
                        if (runningFromInstallDir && currentPath is not null
                            && string.Equals(fullEntry, currentPath, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (preserveMods && string.Equals(fullEntry, localModsDir, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (Directory.Exists(entry))
                        {
                            Directory.Delete(entry, recursive: true);
                        }
                        else
                        {
                            File.Delete(entry);
                        }
                    }
                });

                if (runningFromInstallDir && currentPath is not null)
                {
                    _launcher.ScheduleSelfDelete(currentPath, preserveMods ? null : fullInstallDir);
                }
            }
            else
            {
                IoRetry.Run(() =>
                {
                    if (Directory.Exists(fullInstallDir))
                    {
                        Directory.Delete(fullInstallDir, recursive: true);
                    }
                });
            }
        }

        if (options.PurgePlayerData && Directory.Exists(fullPlayerDataDir))
        {
            string normalizedPlayerData = fullPlayerDataDir + Path.DirectorySeparatorChar;
            bool runningFromPlayerData = currentPath is not null
                && currentPath.StartsWith(normalizedPlayerData, StringComparison.OrdinalIgnoreCase);

            IoRetry.Run(() =>
            {
                if (!runningFromPlayerData)
                {
                    Directory.Delete(fullPlayerDataDir, recursive: true);
                    return;
                }

                foreach (string entry in Directory.GetFileSystemEntries(fullPlayerDataDir))
                {
                    string fullEntry = Path.GetFullPath(entry);
                    if (currentPath is not null && currentPath.StartsWith(fullEntry, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (Directory.Exists(entry))
                    {
                        Directory.Delete(entry, recursive: true);
                    }
                    else
                    {
                        File.Delete(entry);
                    }
                }
            });

            if (runningFromPlayerData && currentPath is not null)
            {
                _launcher.ScheduleSelfDelete(currentPath, fullPlayerDataDir);
            }
        }

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Completed,
            LocalizedText.UninstallCompleted(language),
            1.0));
        return Task.CompletedTask;
    }

    /// <summary>Launches the installed Carbon game client if present in <paramref name="installDir"/>.</summary>
    public void LaunchClient(string installDir)
    {
        string clientExePath = Path.Combine(installDir, ProductIdentity.ClientExeName);
        if (File.Exists(clientExePath))
        {
            _launcher.Launch(clientExePath);
        }
    }

    private async Task DeployArchiveAsync(
        string archivePath,
        string installDir,
        string version,
        bool createStartMenuShortcut,
        bool createDesktopShortcut,
        bool verifyHealthyStartup,
        bool launchAfter,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        string safeInstallDir = InstallPaths.ValidateTargetDirectory(installDir, InstallPaths.PlayerDataDirectory());
        string extractDir = InstallPaths.ExtractDirectory(safeInstallDir);
        string backupDir = InstallPaths.BackupDirectory(safeInstallDir);
        DirectoryTransaction.DeleteDirectory(extractDir);
        DirectoryTransaction.DeleteDirectory(backupDir);
        _ = Directory.CreateDirectory(safeInstallDir);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Applying,
            LocalizedText.ExtractingFiles(language),
            0.84));
        _extractor.Extract(archivePath, extractDir);

        progress?.Report(new DeploymentProgress(
            DeploymentStage.Applying,
            LocalizedText.BackingUp(language),
            0.90));
        _ = Directory.CreateDirectory(backupDir);
        DirectoryTransaction.BackupExisting(safeInstallDir, backupDir);

        try
        {
            DirectoryTransaction.CommitExtracted(extractDir, safeInstallDir);
            DirectoryTransaction.DeleteDirectory(extractDir);

            _ = DirectoryTransaction.CopyRunningBinary(safeInstallDir, ProductIdentity.InstallerExeName);
            string installedUninstallExe = DirectoryTransaction.CopyRunningBinary(safeInstallDir, ProductIdentity.UninstallerExeName);

            progress?.Report(new DeploymentProgress(
                DeploymentStage.Registering,
                LocalizedText.RegisteringShortcuts(language),
                0.94));

            string clientExePath = Path.Combine(safeInstallDir, ProductIdentity.ClientExeName);
            _uninstallStore.Register(
                ProductIdentity.Slug,
                ProductIdentity.DisplayName,
                ProductIdentity.Publisher,
                version,
                safeInstallDir,
                clientExePath,
                installedUninstallExe,
                ProductIdentity.RepositoryUrl,
                _timeProvider.GetUtcNow());

            if (createStartMenuShortcut || createDesktopShortcut)
            {
                _shortcuts.CreateShortcuts(
                    ProductIdentity.DisplayName,
                    clientExePath,
                    installedUninstallExe,
                    safeInstallDir,
                    ProductIdentity.AppUserModelId,
                    createStartMenuShortcut,
                    createDesktopShortcut);
            }

            if (launchAfter && File.Exists(clientExePath))
            {
                progress?.Report(new DeploymentProgress(
                    DeploymentStage.Registering,
                    LocalizedText.StartingApp(language),
                    0.97));
                await _launcher.LaunchAndVerifyAsync(clientExePath, verifyHealthyStartup, cancellationToken).ConfigureAwait(false);
            }

            DirectoryTransaction.DeleteDirectory(backupDir);
        }
        catch
        {
            DirectoryTransaction.DeleteDirectory(extractDir);
            DirectoryTransaction.Rollback(safeInstallDir, backupDir);
            if (verifyHealthyStartup)
            {
                string fallbackExe = Path.Combine(safeInstallDir, ProductIdentity.ClientExeName);
                if (launchAfter && File.Exists(fallbackExe))
                {
                    _launcher.Launch(fallbackExe);
                }
            }

            throw;
        }
    }
}
