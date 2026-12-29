// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Platform;

/// <summary>Gracefully closes <c>Carbon.exe</c> / <c>Carbon.Host.exe</c>, then uses Windows Restart Manager for locked binaries.</summary>
public sealed partial class WindowsProcessCloser : IProcessCloser
{
    private const int RmForceShutdown = 0x1;
    private const int ErrorMoreData = 234;
    private const int BatchSize = 64;

    /// <inheritdoc />
    public void StopRunningIn(string installDir)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
        {
            return;
        }

        string? selfPath = Environment.ProcessPath is { Length: > 0 } p ? Path.GetFullPath(p) : null;
        string normalizedDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDir)) + Path.DirectorySeparatorChar;

        TryGracefulShutdown(normalizedDir, selfPath);

        List<string> binaries = [];
        foreach (string file in Directory.EnumerateFiles(installDir, "*.*", SearchOption.AllDirectories))
        {
            if (!file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                && !file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string full = Path.GetFullPath(file);
            if (selfPath is not null && string.Equals(full, selfPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            binaries.Add(full);
        }

        if (binaries.Count == 0)
        {
            return;
        }

        string sessionKey = Guid.NewGuid().ToString("N");
        if (RmStartSession(out uint sessionHandle, 0, sessionKey) != 0)
        {
            return;
        }

        try
        {
            for (int offset = 0; offset < binaries.Count; offset += BatchSize)
            {
                int count = Math.Min(BatchSize, binaries.Count - offset);
                string[] batch = [.. binaries.GetRange(offset, count)];
                _ = RmRegisterResources(sessionHandle, (uint)batch.Length, batch, 0, null, 0, null);
            }

            uint procInfoCount = 0;
            int listResult = RmGetList(sessionHandle, out uint procInfoNeeded, ref procInfoCount, null, out uint _);
            if ((listResult == ErrorMoreData || listResult == 0) && procInfoNeeded > 0)
            {
                _ = RmShutdown(sessionHandle, RmForceShutdown, 0);
            }
        }
        finally
        {
            _ = RmEndSession(sessionHandle);
        }
    }

    /// <inheritdoc />
    public async Task WaitForExitAsync(int processId, CancellationToken cancellationToken)
    {
        if (processId <= 0)
        {
            return;
        }

        try
        {
            using Process process = Process.GetProcessById(processId);
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static void TryGracefulShutdown(string normalizedInstallDir, string? selfPath)
    {
        int selfPid = Environment.ProcessId;
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == selfPid)
                {
                    continue;
                }

                string? exePath = null;
                try
                {
                    exePath = process.MainModule?.FileName;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(exePath))
                {
                    continue;
                }

                string fullExe = Path.GetFullPath(exePath);
                if (selfPath is not null && string.Equals(fullExe, selfPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!fullExe.StartsWith(normalizedInstallDir, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    if (process.MainWindowHandle != 0 && process.CloseMainWindow())
                    {
                        _ = process.WaitForExit(2000);
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                }
            }
        }
    }

    [LibraryImport("rstrtmgr.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

    [LibraryImport("rstrtmgr.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RmRegisterResources(
        uint dwSessionHandle,
        uint nFiles,
        string[] rgsFilenames,
        uint nApplications,
        nint[]? rgApplications,
        uint nServices,
        string[]? rgsServiceNames);

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmGetList(
        uint dwSessionHandle,
        out uint pnProcInfoNeeded,
        ref uint pnProcInfo,
        nint[]? rgAffectedApps,
        out uint lpdwRebootReasons);

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmShutdown(uint dwSessionHandle, uint lActionFlags, nint fnStatus);

    [LibraryImport("rstrtmgr.dll")]
    private static partial int RmEndSession(uint dwSessionHandle);
}
