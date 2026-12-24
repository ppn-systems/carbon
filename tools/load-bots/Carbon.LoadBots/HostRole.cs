// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>
/// The server side of a run: the shipped host, in its own process so that its memory is only its own, with its ticks
/// timed and its connections counted. It is configured by the <c>CARBON_*</c> variables the driver sets.
/// </summary>
internal static class HostRole
{
    public const string Verb = "host";

    public static async Task<int> RunAsync(string warmupSeconds)
    {
        TimeSpan warmup = TimeSpan.FromSeconds(int.Parse(warmupSeconds, CultureInfo.InvariantCulture));
        TrafficMeter traffic = new();
        TimedTickLoop? ticks = null;
        using CancellationTokenSource stopped = new();
        Task attached = traffic.AttachAsync(stopped.Token);

        int exitCode = await Carbon.Host.Program.RunAsync([], world => ticks = new TimedTickLoop(world, warmup, () => traffic.HasPlayers, TimeProvider.System))
            .ConfigureAwait(false);

        await stopped.CancelAsync().ConfigureAwait(false);
        try
        {
            await attached.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The host stopped before it listened.
        }

        (long sent, long received, int closed) = traffic.Total();
        await Console.Out.WriteLineAsync(new HostReport(ticks?.Measure() ?? default, sent, received, closed).Format()).ConfigureAwait(false);
        return exitCode;
    }
}
