// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// Ends a local host and says whether it saved the world (ADR-064, ADR-128): closing standard input asks it to stop, its
/// exit code tells how the last save went, and a host that does not end in time is killed.
/// </summary>
internal static class LocalHostShutdown
{
    /// <summary>The name of the file, in the world's folder, holding the last lines of a host that did not save.</summary>
    internal const string OutputFileName = "host-shutdown.log";

    private const int KillWaitMs = 2000;
    private const int DrainWaitMs = 1000;

    /// <summary>Waits up to <paramref name="timeout"/> for the host to end; the caller has closed its standard input.</summary>
    public static async Task<LocalWorldStop> FinishAsync(LocalHostRun run, TimeSpan timeout)
    {
        Process process = run.Process;
        if (!process.HasExited)
        {
            using CancellationTokenSource limit = new(timeout);
            try
            {
                await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        bool killed = !process.HasExited;
        if (killed)
        {
            process.Kill(entireProcessTree: true);
            using CancellationTokenSource limit = new(KillWaitMs);
            try
            {
                await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (SavedTheWorld(process, killed))
        {
            return default;
        }

        _ = await Task.WhenAny(Task.WhenAll(run.ErrorDrain, run.OutputDrain), Task.Delay(DrainWaitMs)).ConfigureAwait(false);
        return Unsaved(run, killed);
    }

    /// <summary><see cref="FinishAsync"/> for a caller that cannot await: the application closing.</summary>
    public static LocalWorldStop Finish(LocalHostRun run, TimeSpan timeout)
    {
        Process process = run.Process;
        bool killed = !process.HasExited && !process.WaitForExit(timeout);
        if (killed)
        {
            process.Kill(entireProcessTree: true);
            _ = process.WaitForExit(KillWaitMs);
        }

        if (SavedTheWorld(process, killed))
        {
            return default;
        }

        _ = Task.WaitAll([run.ErrorDrain, run.OutputDrain], DrainWaitMs);
        return Unsaved(run, killed);
    }

    // The host saved the world when it ended by itself with code 0.
    private static bool SavedTheWorld(Process process, bool killed) => !killed && process.ExitCode == 0;

    private static LocalWorldStop Unsaved(LocalHostRun run, bool killed)
    {
        LocalWorldSave save = killed ? LocalWorldSave.Killed : LocalWorldSave.NotSaved;
        string path = Path.Combine(run.WorldDirectory, OutputFileName);
        try
        {
            // For whoever reads the file, not the player: how the host ended, then what it wrote last.
            string ending = killed ? nameof(LocalWorldSave.Killed) : FormattableString.Invariant($"ExitCode={run.Process.ExitCode}");
            File.WriteAllLines(path, [ending, LocalHostReadinessProbe.FormatFailureDetail(run.StderrTail, run.StdoutTail)]);
            return new LocalWorldStop(save, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return new LocalWorldStop(save, null);
        }
    }
}
