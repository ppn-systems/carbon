// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>Starts the host and the bots, plays them for the set time and collects what happened.</summary>
internal static class LoadRun
{
    private const double FrameSeconds = 1d / 30d;

    /// <summary>
    /// Bots that start signing in per second. Well under the five a second the server allows one address, and slow enough
    /// that the password hashing of fifty registrations is not one queue.
    /// </summary>
    private const int JoinsPerSecond = 2;

    public static async Task<RunResult> RunAsync(LoadBotsOptions options, TextWriter log, CancellationToken ct)
    {
        string directory = Directory.CreateTempSubdirectory("carbon-load-").FullName;
        // Account names are unique per run, so a second run against the same server still registers.
        string run = Guid.NewGuid().ToString("N")[..6];
        string[] names = [.. Enumerable.Range(0, options.Bots).Select(i => $"bot{run}{i}")];
        // Only the tool's own world can be given accounts; a server that already runs has to take every registration.
        string[] seeded = options.TcpPort is null ? [.. names.Skip(AccountSeeder.RegisteredOverTheWire)] : [];

        HostProcess? started = null;
        if (options.TcpPort is null)
        {
            started = await HostProcess.StartAsync(directory, options.ShippedRateLimits ? null : options.Bots, options.WarmupSeconds, seeded, ct).ConfigureAwait(false);
        }

        using HostProcess? host = started;
        ushort port = options.TcpPort ?? host!.TcpPort;
        await log.WriteLineAsync($"{options.Bots} bots against {options.Host}:{port} for {options.Seconds} s. Working files: {directory}").ConfigureAwait(false);

        using CancellationTokenSource joins = CancellationTokenSource.CreateLinkedTokenSource(ct);
        BotTally tally = new();
        List<Bot> bots = new(options.Bots);
        List<MemorySample> memory = [];
        Stopwatch clock = Stopwatch.StartNew();
        double frameAt = 0d;
        double sampleAt = 0d;
        double reportAt = 30d;
        using (PeriodicTimer timer = new(TimeSpan.FromSeconds(FrameSeconds)))
        {
            while (clock.Elapsed.TotalSeconds < options.Seconds && host is not { HasExited: true } &&
                   await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                double now = clock.Elapsed.TotalSeconds;
                double dt = Math.Min(0.25d, now - frameAt);
                frameAt = now;

                while (bots.Count < options.Bots && bots.Count <= now * JoinsPerSecond)
                {
                    int index = bots.Count;
                    bool hasAccount = seeded.Length > 0 && index >= AccountSeeder.RegisteredOverTheWire;
                    Bot bot = new(index, names[index], hasAccount, options.Host, port, Path.Combine(directory, $"bot{index}"), options.ReconnectSeconds, tally);
                    bots.Add(bot);
                    bot.Join(joins.Token);
                }

                foreach (Bot bot in bots)
                {
                    bot.Frame(dt, joins.Token);
                }

                if (host is not null && now >= sampleAt)
                {
                    sampleAt = now + 1d;
                    memory.Add(new MemorySample(now, host.ResidentBytes()));
                }

                if (now >= reportAt)
                {
                    reportAt += 30d;
                    await log.WriteLineAsync(
                        $"{now,5:F0} s: entries {tally.Entries}, disconnects {tally.UnexpectedDisconnects}, host {(host?.ResidentBytes() ?? 0L) / 1048576} MiB").ConfigureAwait(false);
                }
            }
        }

        double elapsed = clock.Elapsed.TotalSeconds;
        await joins.CancelAsync().ConfigureAwait(false);
        bool hostDied = host is { HasExited: true };
        await Task.WhenAll(bots.ConvertAll(static bot => bot.DisposeAsync().AsTask())).ConfigureAwait(false);

        HostReport? report = null;
        if (host is not null)
        {
            // Gives the server a moment to see the last sign-outs before it counts them.
            await Task.Delay(TimeSpan.FromSeconds(1), ct).ConfigureAwait(false);
            report = await host.StopAsync().ConfigureAwait(false);
            if (hostDied)
            {
                await log.WriteLineAsync(host.Tail()).ConfigureAwait(false);
            }
        }

        int errors = host?.Errors ?? 0;
        host?.Dispose();
        RunResult result = new(
            options,
            elapsed,
            tally,
            MemoryGrowth.Measure(memory, options.WarmupSeconds, elapsed),
            report,
            errors,
            hostDied);

        // A failed run keeps its world and host.log to look at.
        if (result.Failures().Count == 0)
        {
            Directory.Delete(directory, recursive: true);
        }

        return result;
    }
}
