// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Platform;

/// <summary>Launches Carbon and schedules post-exit self-deletion for the running uninstaller binary.</summary>
public sealed partial class WindowsClientLauncher : IClientLauncher
{
    private const int HealthyStartupWindowMs = 4000;
    private const uint MoveFileDelayUntilReboot = 0x00000004;

    /// <inheritdoc />
    public async Task LaunchAndVerifyAsync(string executablePath, bool verifyHealthyStartup, CancellationToken cancellationToken)
    {
        if (!File.Exists(executablePath))
        {
            return;
        }

        using Process? launched = StartProcess(executablePath);
        if (verifyHealthyStartup && launched is not null)
        {
            await Task.Delay(HealthyStartupWindowMs, cancellationToken).ConfigureAwait(false);
            if (launched.HasExited && launched.ExitCode != 0)
            {
                throw new InvalidOperationException($"Updated application exited immediately with code {launched.ExitCode}.");
            }
        }
    }

    /// <inheritdoc />
    public void Launch(string executablePath)
    {
        if (!File.Exists(executablePath))
        {
            return;
        }

        using Process? launched = StartProcess(executablePath);
    }

    /// <inheritdoc />
    public void ScheduleSelfDelete(string executablePath, string? emptyDirToDelete)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(executablePath))
        {
            return;
        }

        _ = MoveFileExW(executablePath, null, MoveFileDelayUntilReboot);
        if (!string.IsNullOrWhiteSpace(emptyDirToDelete))
        {
            _ = MoveFileExW(emptyDirToDelete, null, MoveFileDelayUntilReboot);
        }

        try
        {
            string quotedExe = executablePath.Replace("\"", string.Empty, StringComparison.Ordinal);
            string rmdirCmd = string.IsNullOrWhiteSpace(emptyDirToDelete)
                ? string.Empty
                : $" & rmdir \"{emptyDirToDelete.Replace("\"", string.Empty, StringComparison.Ordinal)}\" >nul 2>&1";
            string cmdArgs = $"/c ping 127.0.0.1 -n 3 >nul & del /f /q \"{quotedExe}\" >nul 2>&1{rmdirCmd}";

            using Process? cleanup = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"),
                Arguments = cmdArgs,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
        }
    }

    private static Process? StartProcess(string executablePath) =>
        Process.Start(new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty,
            UseShellExecute = true,
        });

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MoveFileExW(string lpExistingFileName, string? lpNewFileName, uint dwFlags);
}
