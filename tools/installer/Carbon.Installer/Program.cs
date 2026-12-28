// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;
using Carbon.Installer.Platform;
using Carbon.Installer.Ui;

namespace Carbon.Installer;

/// <summary>Composition Root for the standalone Carbon installer, updater, and uninstaller.</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string installDir = InstallPaths.InstallDirectory();
        string? processFileName = Environment.ProcessPath is { Length: > 0 } p ? Path.GetFileName(p) : null;
        CommandArguments arguments = CommandArguments.Parse(args, installDir, processFileName);
        UiLanguage language = arguments.Language ?? LocalizedText.DetectSystemLanguage();

        if (OperatingSystem.IsWindows() && arguments.Mode == CommandMode.Uninstall)
        {
            try
            {
                Environment.CurrentDirectory = Path.GetTempPath();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            if (arguments.WaitPid > 0)
            {
                new WindowsProcessCloser()
                    .WaitForExitAsync(arguments.WaitPid, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
            }
        }

        using Mutex singleInstance = new(initiallyOwned: false, InstallPaths.MutexName());
        bool acquired = false;
        try
        {
            TimeSpan wait = arguments.FromTemp || arguments.Mode == CommandMode.ApplyStaged
                ? TimeSpan.FromSeconds(5)
                : TimeSpan.Zero;
            try
            {
                acquired = singleInstance.WaitOne(wait);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
            {
                if (OperatingSystem.IsWindows() && !arguments.Silent)
                {
                    if (arguments.Mode == CommandMode.Uninstall)
                    {
                        UninstallWindow.FocusExisting();
                    }
                    else if (arguments.Mode == CommandMode.ApplyStaged)
                    {
                        UpdateWindow.FocusExisting();
                    }
                    else
                    {
                        SetupWindow.FocusExisting();
                    }
                }

                return 0;
            }

            if (OperatingSystem.IsWindows()
                && Environment.ProcessPath is { Length: > 0 } currentExePath
                && TempUninstallRelauncher.ShouldRelaunchFromTemp(arguments, currentExePath))
            {
                singleInstance.ReleaseMutex();
                acquired = false;
                if (TempUninstallRelauncher.TryRelaunch(arguments, currentExePath, Environment.ProcessId))
                {
                    return 0;
                }

                try
                {
                    acquired = singleInstance.WaitOne(TimeSpan.FromSeconds(2));
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }
            }

            using HttpClient httpClient = new() { Timeout = TimeSpan.FromMinutes(10) };
            string? githubToken = GitHubTokenProbe.Resolve(arguments.GitHubToken);
            InstallerWorkflow workflow = BuildWorkflow(httpClient, githubToken);

            if (arguments.Silent || !OperatingSystem.IsWindows())
            {
                return RunHeadlessAsync(workflow, arguments, language).GetAwaiter().GetResult();
            }

            if (arguments.Mode == CommandMode.Uninstall)
            {
                return UninstallWindow.Run(workflow, arguments, language);
            }

            if (arguments.Mode == CommandMode.Install)
            {
                return SetupWindow.Run(workflow, arguments, language);
            }

            return UpdateWindow.Run(language, (progress, ct) => ExecuteAsync(workflow, arguments, language, progress, ct));
        }
        finally
        {
            if (acquired)
            {
                singleInstance.ReleaseMutex();
            }

            if (OperatingSystem.IsWindows()
                && arguments.FromTemp
                && Environment.ProcessPath is { Length: > 0 } tempSelfPath
                && InstallPaths.IsPathInsideDirectory(tempSelfPath, Path.GetTempPath()))
            {
                new WindowsClientLauncher().ScheduleSelfDelete(tempSelfPath, emptyDirToDelete: null);
            }
        }
    }

    private static InstallerWorkflow BuildWorkflow(HttpClient httpClient, string? githubToken)
    {
        ReleaseCatalog catalog = new(
            new ChannelManifestSource(httpClient),
            new GitHubReleaseSource(httpClient, githubToken));
        ArchiveDownloader downloader = new(httpClient, githubToken);
        ZipExtractor extractor = new();
        WindowsProcessCloser processCloser = new();
        WindowsShortcutStore shortcuts = new();
        WindowsUninstallStore uninstallStore = new();
        WindowsClientLauncher launcher = new();

        return new InstallerWorkflow(
            catalog,
            downloader,
            extractor,
            processCloser,
            shortcuts,
            uninstallStore,
            launcher);
    }

    private static async Task<int> RunHeadlessAsync(
        InstallerWorkflow workflow,
        CommandArguments arguments,
        UiLanguage language)
    {
        try
        {
            await ExecuteAsync(workflow, arguments, language, progress: null, CancellationToken.None).ConfigureAwait(false);
            return 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            await Console.Error.WriteLineAsync(LocalizedText.FormatError(ex, language)).ConfigureAwait(false);
            return 1;
        }
    }

    private static async Task ExecuteAsync(
        InstallerWorkflow workflow,
        CommandArguments arguments,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken)
    {
        switch (arguments.Mode)
        {
            case CommandMode.Install:
                _ = await workflow.InstallHeadlessAsync(arguments, language, progress, cancellationToken).ConfigureAwait(false);
                break;

            case CommandMode.ApplyStaged:
                await workflow.ApplyStagedUpdateAsync(arguments, language, progress, cancellationToken).ConfigureAwait(false);
                break;

            case CommandMode.Uninstall:
                UninstallOptions options = new(
                    arguments.InstallDir,
                    arguments.PurgeMods,
                    arguments.PurgePlayerData);
                await workflow.UninstallAsync(options, language, progress, cancellationToken).ConfigureAwait(false);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(arguments));
        }
    }
}
