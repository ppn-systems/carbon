// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>Entry point: <c>0</c> passed, <c>1</c> failed, <c>2</c> refused to start.</summary>
public static class Program
{
    /// <summary>Runs the load test, or the host side of it.</summary>
    public static async Task<int> Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args is [HostRole.Verb, var warmup])
        {
            return await HostRole.RunAsync(warmup).ConfigureAwait(false);
        }

        if (!LoadBotsOptions.TryParse(args, out LoadBotsOptions options, out string error))
        {
            await Console.Error.WriteLineAsync(error).ConfigureAwait(false);
            await Console.Error.WriteLineAsync(LoadBotsOptions.Usage).ConfigureAwait(false);
            return 2;
        }

        using CancellationTokenSource stop = new();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        try
        {
            RunResult result = await LoadRun.RunAsync(options, Console.Out, stop.Token).ConfigureAwait(false);
            await Console.Out.WriteLineAsync(result.Format()).ConfigureAwait(false);
            return ExitCode(result);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            await Console.Error.WriteLineAsync("Cancelled.").ConfigureAwait(false);
            return 1;
        }
        catch (InvalidOperationException ex)
        {
            await Console.Error.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 1;
        }
    }

    /// <summary>The exit code of a run that reached its end.</summary>
    internal static int ExitCode(RunResult result) => result.Failures().Count == 0 ? 0 : 1;
}
